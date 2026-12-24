using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private readonly NetworkEvents.Bindings eventBindings = new();
    private int eventPass;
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
        if (!image.SendEventPool(inbox, events) || !SendEvents(255))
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

    private void ReceiveLines(ArgumentMessage popup)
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
            if (!PublishEventImage())
            {
                RequestStop();
            }
        }
        return null;
    }

    private bool PublishEventImage()
    {
        // A running join receives its first full image in AdvanceJoin, after
        // the roster and options. An earlier image can strand an original
        // client in the lobby even after it receives ReadyToStart.
        var players = lobby.Players;
        if (!players.Any(p => p.Active == 1 && p.Civilization < 0))
        { return image.SendFull(inbox, 255) && SendEvents(255); }
        foreach (var player in players)
        {
            if (player.Active != 1 || player.Civilization <= 0 || player.Connection == 0)
            { continue; }
            ushort destination = checked((ushort)player.Connection);
            if (!image.SendFull(inbox, destination) || !SendEvents(destination))
            { return false; }
        }
        return true;
    }

    private bool SendEvents(ushort destination) => inbox.Send(destination, Messages.EncodeArguments(37,
        [World.Events.Loaded ? 1 : 0, World.Events.Collection.Count, 0, 0, 0, 0], [], 0));
}
