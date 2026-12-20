using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns : INetworkDecisions
{
    void INetworkDecisions.GovernmentChanged(int viewer, GovernmentChangeNotice notice, GovernmentAnnouncement names)
    {
        if (notice.Overthrown)
        { SendText(viewer, 44, notice.OldGovernment, 0, [names.Adjective]); }
        else
        { SendText(viewer, 43, notice.NewGovernment, 0, [names.Adjective, names.Government, names.Leader, names.Title]); }
    }

    private void ReceiveGovernmentNotice(ArgumentMessage message)
    {
        bool overthrown = message.Arguments[0] == 44;
        if (!ReadText(message, overthrown ? 1 : 4, false, out var names, out _))
        { return; }
        string text = overthrown ? $"The {names[0]} government has been overthrown."
            : $"The {names[0]} civilization under {names[3]} {names[2]} is changing its government to {names[1]}.";
        QueuePopup(() => new EventText(new(Local, new([text])), recipient));
    }

    void INetworkDecisions.AllyNotice(DiplomaticWarNotice notice) =>
        SendText(notice.Participant!.Value, notice.Kind == DiplomaticWarNoticeKind.AllyActivated ? 56 : 57,
            0, 0, [notice.First.Plural, notice.Third!.Plural, notice.Second.Plural, ""]);

    // Keep treaty changes behind earlier ordinary turn deltas, ahead of the notice.
    void INetworkDecisions.PublishDiplomacy() => Synchronize();

    void INetworkDecisions.MercenaryWar(int viewer, DiplomaticParty partner, DiplomaticParty target) =>
        SendText(viewer, 98, 0, 0, [partner.Plural, target.Plural]);

    void INetworkDecisions.WarEnded(int viewer, int first, int second) =>
        SendText(viewer, 80, 0, 0, [CivilizationText.Plural(World, runtime.Process.Rules, first), CivilizationText.Plural(World, runtime.Process.Rules, second)]);

    private void ReceiveWarNotice(ArgumentMessage message)
    {
        int kind = message.Arguments[0];
        if (!ReadText(message, kind is 80 or 98 ? 2 : 4, false, out var names, out _))
        { return; }
        QueuePopup(() =>
        {
            var context = Current();
            if (kind == 98)
            {
                string declaration = SinglePlayerDiplomacyPresentation.Declaration(context, names[0], names[1]);
                return new EventText(new(Local, new([declaration])), recipient);
            }
            string text = kind == 80
                ? context.TurnNoticeText?.Invoke(OpenCiv2.Formats.Content.TurnNoticeTextKind.WarEnded,
                    new(First: names[0], Second: names[1])) ?? $"The war between the {names[0]} and the {names[1]} has ended."
                : SinglePlayerDiplomacyPresentation.AllyText(context, kind == 56
                    ? DiplomaticWarNoticeKind.AllyActivated : DiplomaticWarNoticeKind.AllyHelps, names[0], names[1], names[2]);
            return new EventText(new(Local, new([text])), recipient);
        });
    }

    private readonly Queue<Func<IContinuation>> decisions = new();
    private readonly HashSet<int> pendingAudiences = [];
    private bool PendingDecision => decisions.Count != 0;
    bool INetworkDecisions.Meet(int first, int second) => Parley.Meet(first, second);
    bool INetworkDecisions.Invite(int target) => Parley.Invite(target);
    void INetworkDecisions.Attitude(int actor, int target, int value) =>
        inbox.Send(255, Messages.EncodeArguments(152, [actor, target, value, 0, 0, 0], [], 0));
    void INetworkDecisions.Audience(int human, int ai, MapPoint focus) =>
        SendDecision(human, 153, [human, ai, focus.X, focus.Y, 0, 0]);
    void INetworkDecisions.Pretext(int actor, int victim)
    {
        Synchronize();
        SendDecision(victim, 164, [actor, victim, 0, 0, 0, 0]);
    }
    IEnumerator<bool> INetworkDecisions.PublishRelations()
    {
        Synchronize();
        return ((INetworkDecisions)this).FlushPending();
    }

    void INetworkDecisions.Politics(int ai, int human, bool seekAlly) =>
        SendDecision(human, seekAlly ? 161u : 160u, [ai, human, 0, 0, 0, 0]);

    private IEnumerable<IContinuation?> Political(int ai, int human, bool seekAlly)
    {
        yield return new DiplomacyTurnOperation(Civilization.Political(ai, human, seekAlly, Call + "/politics"), recipient, presentation.Intelligence);
        Synchronize();
    }

    void INetworkDecisions.Advance(int owner, int advance, int source, bool skipPedia) =>
        SendDecision(owner, 155, [owner, advance, source, skipPedia ? 1 : 0, 0, 0]);
    void INetworkDecisions.Rates(int owner, bool check) => SendDecision(owner, check ? 158u : 157u, null);
    void INetworkDecisions.Government(int owner, bool all) => SendDecision(owner, 159, [all ? 1 : 0, 0, 0, 0, 0, 0]);

    private void SendDecision(int human, uint kind, int[]? arguments)
    {
        int slot = lobby.Mappings[human];
        if (slot >= 0 && slot < lobby.Players.Count && lobby.Players[slot] is { Active: 1 } player && player.Civilization == human)
        {
            ushort destination = checked((ushort)player.Connection);
            if (arguments == null)
            { inbox.Header(destination, kind); }
            else
            { inbox.Send(destination, Messages.EncodeArguments(kind, arguments, [], 0)); }
        }
    }

    private void ReceiveDecision(ushort sender, Message message)
    {
        if (!lobby.Players.Any(p => p.Active == 1 && p.Connection == sender && p.Civilization > 0))
        { return; }
        if (message.Header.Kind is 157 or 158)
        {
            decisions.Enqueue(() => new RateCheck(this, message.Header.Kind == 158));
            runtime.Publish();
            return;
        }
        var args = Messages.DecodeArguments(Messages.Encode(message)).Arguments;
        int a = args[0], b = args[1];
        if (message.Header.Kind == 159)
        {
            decisions.Enqueue(() => new GovernmentSelectionOperation(Local, recipient(Local), editorPreferences, editorRateChoices, a != 0));
            runtime.Publish();
            return;
        }
        if (message.Header.Kind == 155)
        {
            if (a == Local && b >= 0)
            {
                decisions.Enqueue(() => new ResearchGrantOperation(Gameplay.Research.Grants.Begin(a, b, args[2], args[3] != 0, Call + "/remote-grant"), recipient, presentation.Intelligence));
                runtime.Publish();
            }
            return;
        }
        if (a is < 1 or > 7 || b is < 1 or > 7 || a == b)
        { return; }
        switch (message.Header.Kind)
        {
            case 152:
                World.Civilizations[a].Attitude[b] = unchecked((byte)args[2]);
                runtime.Publish();
                break;
            case 153 when sender == 0 && a == Local && !World.Globals.HumanPlayers.Contains(b):
                if (!pendingAudiences.Add(b))
                { return; }
                var focus = new MapPoint(args[2], args[3]);
                decisions.Enqueue(() =>
                {
                    pendingAudiences.Remove(b);
                    return new DiplomaticContactOperation(Gameplay.Diplomacy.Contact.Begin(a, b, focus, Call + "/ai-contact"), recipient, presentation.Intelligence);
                });
                runtime.Publish();
                break;
            case 160 or 161 when sender == 0 && b == Local && !World.Globals.HumanPlayers.Contains(a):
                DispatchOperations(Political(a, b, message.Header.Kind == 161));
                break;
            case 164 when b == Local:
                decisions.Enqueue(() => new Pretext(Gameplay.Lifecycle.Incidents.Pretext(a, b), recipient(b)));
                runtime.Publish();
                break;
        }
    }

    private sealed class RateCheck(NetworkTurns owner, bool check) : IContinuation
    {
        private readonly int cap = CivilizationRates.Maximum(owner.World, owner.Local);
        private int step;
        private CivilizationRateDecision? rates;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            while (rates != null || step < (check ? 3 : 1))
            {
                if (rates == null)
                {
                    ref var civ = ref context.World.Civilizations[owner.Local];
                    int rate = step++ switch { 0 => civ.TaxRate, 1 => 10 - civ.ScienceRate - civ.TaxRate, _ => civ.ScienceRate };
                    if (check && rate <= cap)
                    { continue; }
                    rates = new(owner.editorPreferences, owner.editorRateChoices, civilization: owner.Local, recipient: owner.recipient(owner.Local));
                }
                var result = rates.Resume(context, input);
                if (!result.Status.Terminal() || result.Status == CommandStatus.Failed)
                { return result; }
                rates.Dispose();
                rates = null;
                input = new();
            }
            return new();
        }
        public void Dispose() => rates?.Dispose();
    }

    private sealed class Pretext(EspionagePretext question, ParticipantId victim) : IContinuation
    {
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (EspionageInteraction.Reply(input) is not { } reply)
            { return new(CommandStatus.AwaitingInteraction, Interaction: EspionageInteraction.Prompt(context, question, victim)); }
            EspionageIncidents.ApplyPretext(context.World, question, reply);
            context.Publish();
            return new();
        }
        public void Dispose() { }
    }
}
