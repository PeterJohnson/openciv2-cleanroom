using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private int bribeAnswer;
    private readonly Dictionary<int, (UnitBribeOffer Quote, int Tick)> acceptedBribes = new();

    void INetworkDecisions.PlantedDevice(PlantedNuclearNotice notice) =>
        SendText(notice.Victim, notice.Identified ? 93 : 92, 0, 0,
            [notice.CityName, notice.ActorAdjective, notice.ActorPlural]);

    private void ReceiveDevice(ArgumentMessage packet)
    {
        if (!ReadText(packet, 3, false, out var names, out _))
        { return; }
        string text = SinglePlayerMissionPresentation.DeviceText(names[0], names[2], packet.Arguments[0] == 93);
        QueuePopup(() => new EventText(new(Local, new([text])), recipient,
            ResearchIllustrations.For(runtime.Process.Rules.Definitions, ResearchTopic.Improvement, 39 + WonderIds.Manhattan)));
    }

    void INetworkDecisions.SpyRelocated(MapPoint origin, MapPoint destination)
    {
        Synchronize();
        inbox.Send(255, Messages.EncodeArguments(115, [origin.X, origin.Y, destination.X, destination.Y, 0, 0], [], 0));
    }

    void INetworkDecisions.SpyNotice(SpyNotice notice)
    {
        int kind = notice.Fate switch
        {
            SpyFate.Survived => 38,
            SpyFate.VeteranSurvived => 39,
            SpyFate.Died => 40,
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };
        SendText(notice.Owner, kind, notice.Type.Value, 0, notice.Destination == null ? [] : [notice.Destination]);
    }

    void INetworkDecisions.UnitSabotage(UnitMissionSubject actor, UnitMissionSubject target)
    {
        if (World.Globals.HumanPlayers.Contains(target.Owner))
        { SendText(target.Owner, 37, actor.Unit.Slot.Value, 0, [target.Adjective, target.Name, actor.Adjective, actor.Name]); }
    }

    void INetworkDecisions.SpyExplosion(MapPoint position) =>
        inbox.Send(255, Messages.EncodeArguments(124, [position.X, position.Y, 0, 0, 0, 0], [], 0));

    void INetworkDecisions.SabotageRedraw(MapPoint position)
    {
        Synchronize(true);
        inbox.Send(255, Messages.EncodeArguments(114, [position.X, position.Y, 0, 0, 0, 0], [], 0));
    }

    private void SpyReport(ArgumentMessage packet)
    {
        var a = packet.Arguments;
        string line;
        if (a[0] == 37)
        {
            if (!ReadText(packet, 4, false, out var names, out _))
            { return; }
            line = $"A {names[2]} {names[3]} sabotaged your {names[1]}.";
        }
        else
        {
            if (a[1] is < 0 or > 1 || !ReadText(packet, a[1], false, out var values, out _))
            { return; }
            line = a[0] switch
            {
                38 => "Your spy escaped and will become a veteran.",
                39 => "Your veteran spy escaped.",
                _ => "Your spy died during the escape attempt."
            };
            if (values.Length == 1)
            { line += $" Destination: {values[0]}."; }
        }
        QueuePopup(() => new EventText(new(Local, new([line])), recipient));
    }

    void INetworkDecisions.ChatSpySound() => SpySound?.Invoke();

    void INetworkDecisions.Incorruptible(int actor) => SendText(actor, 33, 0, 0, []);

    private void ReceiveIncorruptible()
    {
        const int democracy = (int)Government.Democracy;
        string government = RuleText.Display(runtime.Process.Rules.Definitions.Governments[democracy].Identity.Name);
        QueuePopup(() => new EventText(new(Local, new([$"Units under {government} cannot be bribed."])), recipient,
            new(RuleIllustrationKind.Government, democracy)));
    }

    Func<int?> INetworkDecisions.AskBribe(int actor, int target, int price, bool affordable)
    {
        SendText(actor, affordable ? 36 : 35, Local, target, [], price);
        bribeAnswer = -1;
        int start = GameTicks;
        return () => bribeAnswer == -1 && unchecked(GameTicks - start) < lobby.TimeoutSeconds * 60
            ? null : bribeAnswer;
    }

    private void ReceiveBribeQuestion(ushort sender, ArgumentMessage message)
    {
        var args = message.Arguments;
        int requester = args[3], target = args[4];
        if (!Owns(sender, requester) || !ReadText(message, 0, true, out _, out int price) ||
            (uint)target >= World.Entities.Units.End || !World.Entities.Units.Scanned[target].Token.Occupied)
        { return; }
        QueuePopup(() => new BribeQuestion(this, requester,
            Gameplay.Missions.Units.BribePrompt(target, Local, price, args[0] == 36)));
    }

    private sealed class BribeQuestion(NetworkTurns session, int requester, UnitMissionDecision.Bribe offer) : IContinuation
    {
        private InteractionSpec? display;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (UnitMissionInteraction.Reply(offer, input) is not { } reply)
            {
                var prompt = UnitMissionInteraction.Prompt(context, offer, session.recipient, ref display);
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            session.acceptedBribes.Remove(requester);
            if (session.SendDecision(requester, 123, [reply.Selected, 0, 0, 0, 0, 0]) &&
                session.Host && reply.Selected == 1)
            { session.acceptedBribes[requester] = (offer.Offer, session.GameTicks); }
            return new();
        }
        public void Dispose() { }
    }

    // Ownership in the priority diff is the acknowledgement. Do not retry
    // with a recalculated price or charge the requesting player locally.
    Func<bool> INetworkDecisions.RequestBribe(int target, int actor, int price)
    {
        inbox.Send(0, Messages.EncodeArguments(99, [target, actor, price, 0, 0, 0], [], 0));
        int start = GameTicks;
        Func<bool>? timeout = null;
        return () =>
        {
            if (timeout != null)
            { return timeout(); }
            if (World.Entities.Units.Storage[target].Owner.Value == actor)
            { return true; }
            if (unchecked(GameTicks - start) < 3600)
            { return false; }
            timeout = BeginServerTimeout();
            return timeout();
        };
    }

    void INetworkDecisions.PublishBribe() => Synchronize(true);

    private void Bribe(ushort sender, ArgumentMessage request)
    {
        var fields = request.Arguments;
        int slot = fields[0], actor = fields[1];
        var units = World.Entities.Units;
        if ((uint)slot >= units.End || !units.Scanned[slot].Token.Occupied)
        { return; }
        int victim = units.Scanned[slot].Owner.Value;
        if (victim == actor || victim > 7)
        { return; }
        if (actor == Local)
        {
            // After promotion the payer may be host while the peer that
            // quoted the price still owns the retained V06 operation.
            int requester = lobby.Players.FirstOrDefault(p => p.Active == 1 && p.Connection == sender)?.Civilization ?? -1;
            if (!acceptedBribes.TryGetValue(requester, out var accepted) ||
                unchecked(GameTicks - accepted.Tick) >= 3600 || accepted.Quote.Actor != actor ||
                accepted.Quote.Price != fields[2] || accepted.Quote.Target.Owner != victim ||
                accepted.Quote.Target.Unit != new UnitTarget(new((ushort)slot), units.Scanned[slot].Token))
            { return; }
            acceptedBribes.Remove(requester);
        }
        else if (!AuthorizedSender(sender) || !Owns(sender, actor))
        { return; }
        Gameplay.Missions.Units.ApplyBribe(slot, actor, victim, fields[2]);
        Synchronize(true);
    }

    void INetworkDecisions.BribeNotices(int target, int actor, int victim)
    {
        var point = World.Entities.Units.Storage[target].Position;
        if (actor == Local || victim == Local)
        { SpySound?.Invoke(); }
        if (actor != Local && World.Globals.HumanPlayers.Contains(actor))
        {
            Synchronize();
            CombatPacket(actor, 122, [68, 0, 0, 0, 0, 0]);
            SendDecision(actor, 120, null);
        }
        if (victim != Local && World.Globals.HumanPlayers.Contains(victim) && !World.Multiplayer.Saved.AutoplayActive)
        {
            Synchronize();
            CombatPacket(victim, 113, [point.X, point.Y, victim, 0, 0, 0]);
            SendText(victim, 34, target, 0, [CivilizationText.Plural(World, runtime.Process.Rules, actor)]);
        }
        Synchronize();
        inbox.Send(255, Messages.EncodeArguments(114, [point.X, point.Y, 0, 0, 0, 0], [], 0));
    }

    private void Deserted(ArgumentMessage message)
    {
        int slot = message.Arguments[3];
        if ((uint)slot >= World.Entities.Units.End || message.Arguments[1] != 1 || message.Arguments[2] != 0)
        { return; }
        var unit = World.Entities.Units.Scanned[slot];
        if (!unit.Token.Occupied || !ReadText(message, 1, false, out var text, out _))
        { return; }
        string name = runtime.Process.Rules.Definitions.Units[unit.Type.Value].Identity.Name;
        string owner = text[0];
        QueuePopup(() => new EventText(new(Local, new([$"Your {name} deserted to the {owner}."])), recipient));
    }
}
