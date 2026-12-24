using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private readonly NetworkEvents.Bindings eventBindings = new();
    private int eventPass;
    private sealed class CalendarPass(int turn)
    {
        public int Turn => turn;
        public HashSet<Event> Announced { get; } = [];
    }
    private CalendarPass? pendingCalendar;

    // N03 §§3,5. The original may publish only the effects of a round,
    // omitting the changed section 23. An actor or production announcement
    // after a one-turn delta proves the host finished its event passes.
    // A load, resync or announcement alone proves no such thing.
    private void CompleteHostCalendar()
    {
        var pass = pendingCalendar;
        pendingCalendar = null;
        if (pass == null || !World.Events.Loaded || pass.Turn != World.Globals.Turn)
        { return; }
        for (int i = 0; i < World.Events.Collection.Count; i++)
        {
            var item = World.Events.Collection.At(i);
            ref var entry = ref item.Values;
            if (entry.Actions.JustOnce && (ScenarioTriggers.MatchesCalendar(entry.Trigger, entry.Turn, pass.Turn)
                || entry.Trigger == EventTrigger.RandomTurn && (entry.Denominator == 1 || pass.Announced.Contains(item))))
            { entry.Actions.Consumed = true; }
        }
        NetworkEvents.Capture(World.Events, events);
    }

    private bool pendingEventChanges;
    private readonly Dictionary<ushort, (LobbyPlayer Seat, byte[] Pool)> pendingPools = [];

    void INetworkDecisions.ScenarioStateChanged()
    {
        // The four round-start passes publish together in AdvanceEvents.
        // Reactive actions also run during ordinary host and guest commands.
        if (eventPass == 0)
        { pendingEventChanges = true; }
    }

    private void PublishReactiveEvents()
    {
        if (!pendingEventChanges)
        { return; }
        NetworkEvents.Capture(World.Events, events);
        if (!PublishImage(poolOnly: true))
        { RequestStop(); }
        pendingEventChanges = false;
    }

    // A guest can finish a reactive S02 action during its own turn. Stage
    // only a standalone event section until the matching relink arrives.
    private void ReceiveGuestEvents(ushort sender, Message packet)
    {
        pendingPools.Remove(sender, out var pending);
        if (!World.Events.Loaded || Host && !AuthorizedSender(sender))
        { return; }
        var seat = lobby.Players.FirstOrDefault(p => p.Active == 1 && p.Connection == sender && p.Civilization > 0);
        if (seat == null)
        { return; }
        var message = Messages.DecodeArguments(Messages.Encode(packet));
        if (packet.Header.Kind == 7)
        {
            if (NetworkEvents.ReadPool(message) is { } pool)
            { pendingPools[sender] = (seat, pool); }
            return;
        }
        if (ReferenceEquals(pending.Seat, seat) && message.Arguments[0] == 1 &&
            message.Arguments[1] == World.Events.Collection.Count)
        { NetworkEvents.TryMergeReactive(World.Events, pending.Pool, eventBindings); }
    }

    void INetworkDecisions.ScenarioLines(IReadOnlyList<string> lines)
    {
        var bytes = new List<byte>();
        foreach (string line in lines)
        {
            var encoded = ClassicText.EncodeField(line);
            if (encoded.Length >= 260)
            { throw new InvalidDataException("Scenario line exceeds network text capacity."); }
            bytes.AddRange(encoded);
            bytes.Add(0);
        }
        inbox.Send(255, Messages.EncodeArguments(106, [79, lines.Count, 0, 0, 0, 0], bytes.ToArray(), 0));
    }

    // N02 popup 79 carries the raw S02 lines, without an event index.
    // Only a unique match can identify a random result. Keep that evidence
    // until the host announces completion, never replay the actions or roll.
    private void ObserveScenarioText(CalendarPass pass, string[] lines)
    {
        Event? match = null;
        for (int i = 0; i < World.Events.Collection.Count; i++)
        {
            var item = World.Events.Collection.At(i);
            if (!item.Values.Actions.Text || !Matches(item))
            { continue; }
            if (match != null)
            { return; }
            match = item;
        }
        if (match != null && match.Values.Trigger == EventTrigger.RandomTurn && match.Values.Denominator > 1)
        { pass.Announced.Add(match); }

        bool Matches(Event item)
        {
            int index = 0;
            foreach (var line in item.Strings[Event.TextBegin..Event.OtherBegin])
            {
                if (line.Present && (index == lines.Length || line.Value != lines[index++]))
                { return false; }
            }
            return index == lines.Length;
        }
    }

    private void ReceiveLines(ushort sender, ArgumentMessage popup)
    {
        int count = popup.Arguments[1];
        if (count is < 0 or > 20 || popup.Arguments[2] != 0)
        { return; }
        var text = popup.Payload.ToArray().AsSpan();
        var lines = new string[count];
        for (int i = 0; i < count; i++)
        {
            int length = text.IndexOf((byte)0);
            if (length is < 0 or >= 260)
            { return; }
            lines[i] = ClassicText.DecodeField(text[..length]);
            text = text[(length + 1)..];
        }
        if (!Host && sender == 0 && pendingCalendar is { } pass && count > 0 && text.IsEmpty)
        { ObserveScenarioText(pass, lines); }
        QueuePopup(() => new EventText(new(Local, new(lines)), recipient));
    }

    private sealed class EventText(ScenarioText text, Func<int, ParticipantId> recipient,
        RuleIllustration? illustration = null, CaptureDisplay? capture = null) : IContinuation
    {
        private InteractionSpec? window;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (LifecycleInteraction.ResearchReply(text, input) != null)
            { return new(); }
            var prompt = LifecycleInteraction.Prompt(context, text, recipient, ref window);
            if (illustration != null)
            { prompt = prompt with { Options = new([prompt.Options[0] with { Illustration = illustration }]) }; }
            capture?.Attach(prompt);
            return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
        }
        public void Dispose() { }
    }

    // N03 §§3,5. Select once before the first pass. A trigger can change
    // the world or suspend for a private decision before the following pass.
    private IContinuation? AdvanceEvents()
    {
        if (eventPass == 0)
        {
            if (!World.Events.Loaded || resume != 0 && World.Multiplayer.ResumeEvent == 0)
            { return null; }
        }
        var triggers = Gameplay.Lifecycle.Triggers;
        var child = eventPass++ switch
        {
            0 => triggers.BeginTurn(World.Globals.Turn, Call + "/events/turn"),
            1 => triggers.BeginInterval(World.Globals.Turn, Call + "/events/interval"),
            2 => triggers.BeginRandom(Call + "/events/random"),
            3 => triggers.BeginTechnology(Call + "/events/technology"),
            _ => null
        };
        if (child != null)
        { return new ScenarioTriggerOperation(child, recipient, presentation.Intelligence); }
        eventPass = 0;
        eventBindings.Remember(World.Events);
        NetworkEvents.Capture(World.Events, events);
        // Section 23 has no difference mirror. Publish consumed actions before
        // another machine can save the world or take over as host.
        if (!events.AsSpan().SequenceEqual(image.Data[23].Backing))
        {
            image.Capture(runtime, events);
            if (!PublishImage())
            {
                RequestStop();
            }
        }
        return null;
    }

    private bool SendEvents(ushort destination) => inbox.Send(destination, Messages.EncodeArguments(37,
        [World.Events.Loaded ? 1 : 0, World.Events.Collection.Count, 0, 0, 0, 0], [], 0));
}
