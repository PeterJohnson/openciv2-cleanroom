using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public static class EspionageCosts
{
    /// <summary>V06 shared capital distance: capped W01 step distance to every actual Palace.</summary>
    public static int DistanceToCapital(GameState world, int owner, MapPoint position)
    {
        int result = 16;
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref var city = ref world.Entities.Cities.Storage[i];
            if (city.Token.Occupied && city.Owner.Value == owner && BuildingQueries.HasBuilding(world, new((ushort)i), BuildingIds.Palace))
            {
                int distance = world.Map.Geometry.StepDistance(city.Position, position, world.Globals.Rules.FlatWorld);
                if (distance < result)
                { result = distance; }
            }
        }
        return result;
    }
}

public enum UnitEspionageSound { Spy, SmallExplosion }
public sealed record UnitMissionSubject(UnitTarget Unit, UnitType Type, int Owner, string Adjective, string Name);
public sealed record UnitBribeOffer(UnitMissionSubject Target, int Actor, int Price, bool Affordable);
public abstract record UnitMissionDecision
{
    public sealed record Menu(UnitMissionSubject Actor, UnitMissionSubject Target) : UnitMissionDecision;
    public sealed record Bribe(UnitBribeOffer Offer) : UnitMissionDecision;
    public sealed record Lifecycle(LifecycleDecision Decision) : UnitMissionDecision;
}

/// <summary>Semantic V06 presentation/publication. These callbacks do not choose outcomes or implement transfer/damage.</summary>
public interface IUnitEspionageEffects
{
    void Incorruptible(UnitMissionSubject target, int actor);
    void Sound(UnitEspionageSound sound);
    void Publish();
    void RefreshStatus(int civilization);
    void EnsureVisible(MapPoint position);
    void Recruited(UnitMissionSubject unit, int gold) { }
    void Deserted(UnitMissionSubject target, string newOwnerPlural);
    void Redraw(MapPoint position);
    void Delay(int ticks);
    void Sabotaged(UnitMissionSubject actor, UnitMissionSubject target);
    void Explosion(MapPoint position);
}

/// <summary>V06 §9 bribery and the full unit-mission dispatcher. Owning movement/event callers admit
/// participants and targets; the human Spy menu is not a universal helper eligibility rule.</summary>
public sealed partial class UnitEspionage(GameState world, RuleState ruleState, StackOperations stacks,
    CivilizationElimination lifecycle, EspionageIncidents incidents, IUnitEspionageEffects effects)
{
    private RuleTables rules => ruleState.Definitions;
    public Operation Mission(int actorUnit, int targetUnit, int actor, string call) => new(this, actorUnit, targetUnit, actor, call);
    public Operation Bribe(int targetUnit, int actor, string call) => new(this, null, targetUnit, actor, call);
    public UnitMissionDecision.Bribe BribePrompt(int slot, int actor, int price, bool affordable) =>
        new(new(Subject(slot), actor, price, affordable));
    private string Plural(int owner) => CivilizationText.Plural(world, ruleState, owner);
    private GameState World => world;
    private RuleTables Rules => rules;
    private StackOperations Stacks => stacks;
    private CivilizationElimination Lifecycle => lifecycle;
    private EspionageIncidents Incidents => incidents;
    private IUnitEspionageEffects Effects => effects;
    private bool Human(int c) => world.Globals.HumanPlayers.Contains(c);
    private UnitMissionSubject Subject(int slot, int? owner = null)
    {
        ref var unit = ref world.Entities.Units.Storage[slot];
        int c = owner ?? unchecked((sbyte)unit.Owner.Value);
        return new(new(new((ushort)slot), unit.Token), unit.Type, c, CivilizationText.Adjective(world, ruleState, c), rules.Units[unit.Type.Value].Identity.Name);
    }

    /// <summary>V06 §9 and N02 kind 99 share one ownership mutation. No pricing or presentation here.</summary>
    public void ApplyBribe(int target, int actor, int victim, int price)
    {
        var w = World;
        ref var unit = ref w.Entities.Units.Storage[target];
        w.Civilizations[actor].Gold = unchecked(w.Civilizations[actor].Gold - price);
        int type = unit.Type.Value;
        w.Civilizations[victim].UnitsActive[type] = unchecked((byte)(w.Civilizations[victim].UnitsActive[type] - 1));
        w.Civilizations[actor].UnitsActive[type] = unchecked((byte)(w.Civilizations[actor].UnitsActive[type] + 1));
        w.Civilizations[actor].SubversionCount = unchecked((short)(w.Civilizations[actor].SubversionCount + 1));
        unit.Owner = new((byte)actor);
        unit.Home = null;
        unit.MovesUsed = 0;
        unit.Orders = UnitOrder.None;
        var city = CityQueries.Nearest(w, unit.Position).Slot;
        if (city is { } home && w.Entities.Cities.At(home).Owner.Value == actor)
        { unit.Home = home; }
        unit.Visibility = unit.Visibility.With(victim);
        MapKnowledge.ChangeOwner(w, unit.Position, actor);
    }

    public sealed partial class Operation : IDisposable
    {
        private readonly List<Exception> presentationFailures = [];
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        private enum Phase { Start, Menu, BribeStart, BribeReply, RemoteReply, Transfer, Escape, Done }
        private readonly UnitEspionage parent;
        private readonly int? actorUnit;
        private readonly int target, actor;
        private readonly string call;
        private Phase phase;
        private UnitMissionDecision? pending;
        private CivilizationElimination.Operation? escape;
        private int victim, price;
        private Func<bool>? confirmed;
        private Func<int?>? answer;
        private bool faulted, disposed, advancing;
        public int? Result { get; private set; }
        public UnitMissionDecision? Pending => pending;
        internal Operation(UnitEspionage parent, int? actorUnit, int target, int actor, string call)
        { this.parent = parent; this.actorUnit = actorUnit; this.target = target; this.actor = actor; this.call = call; }

        /// <summary>Result is V06's movement stop flag: sabotage returns 1 regardless of spy fate; bribery returns 0.
        /// Null decision with null Result means a nested lifecycle search yielded its session slice.</summary>
        public UnitMissionDecision? Resume(int? reply = null) => ResumeDecision(reply is { } value ? new(value) : null);
        public UnitMissionDecision? ResumeDecision(ResearchReply? fullReply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing unit mission cannot resume"); }
            if (Result is not null)
            { return null; }
            advancing = true;
            try
            { MapKnowledge.RequireLocal(parent.World); return Advance(fullReply); }
            catch { faulted = true; escape?.Dispose(); throw; }
            finally { advancing = false; }
        }

        private UnitMissionDecision? Advance(ResearchReply? fullReply)
        {
            int? reply = fullReply?.Selected;
            var w = parent.World;
            while (true)
            {
                switch (phase)
                {
                    case Phase.Start:
                        ArgumentException.ThrowIfNullOrEmpty(call);
                        if (actorUnit is { } unit)
                        {
                            if (parent.Stacks.Count(target) >= 2)
                            { return Finish(0); }
                            if (parent.Human(actor) && w.Entities.Units.Storage[unit].Type.Value == UnitTypeIds.Spy && w.Globals.Rules.NormalCombat)
                            {
                                phase = Phase.Menu;
                                return pending = new UnitMissionDecision.Menu(parent.Subject(unit, actor), parent.Subject(target));
                            }
                        }
                        phase = Phase.BribeStart;
                        break;
                    case Phase.Menu:
                        if (reply is null)
                        { return pending; }
                        int choice = reply.Value;
                        reply = null;
                        fullReply = null;
                        pending = null;
                        if (choice < 0)
                        { return Finish(0); }
                        if (choice == 0)
                        { phase = Phase.BribeStart; break; }
                        Sabotage();
                        escape = parent.Lifecycle.BeginEscape(actorUnit!.Value, 0, -1, call + "/escape", parent.Incidents);
                        phase = Phase.Escape;
                        break;
                    case Phase.BribeStart:
                        if (parent.Stacks.Count(target) > 1)
                        { return Finish(0); }
                        victim = unchecked((sbyte)w.Entities.Units.Storage[target].Owner.Value);
                        if (w.Civilizations[victim].Government == Government.Democracy)
                        {
                            if (!w.Multiplayer.Saved.AutoplayActive && parent.Human(actor))
                            {
                                if (actor != w.Multiplayer.LocalHuman && w.NetworkDecisions is { } networkDecisions)
                                { networkDecisions.Incorruptible(actor); }
                                else
                                { parent.Effects.Incorruptible(parent.Subject(target, victim), actor); }
                            }
                            return Finish(0);
                        }
                        if (!parent.Human(actor) && !CivilizationKnowledge.KnowsAdvance(w.Civilizations, actor,
                            (int)parent.Rules.Units[UnitTypeIds.Diplomat].Prerequisite))
                        { return Finish(0); }
                        int distance = EspionageCosts.DistanceToCapital(w, victim, w.Entities.Units.Storage[target].Position);
                        if (w.Civilizations[actor].Government == Government.Communism && distance > 9)
                        { distance = 10; }
                        var rule = parent.Rules.Units[w.Entities.Units.Storage[target].Type.Value];
                        price = unchecked((sbyte)rule.CostRows * ((w.Civilizations[victim].Gold + 750) / (distance + 2)));
                        if (price < 0)
                        { price = 30000; }
                        if (rule.Role != RuleRole.Settle)
                        { price /= 2; }
                        if (!parent.Human(actor) && rule.Role == RuleRole.Trade)
                        { return Finish(0); }
                        if (parent.Human(actor) && !w.Multiplayer.Saved.AutoplayActive)
                        {
                            if (actor == w.Multiplayer.LocalHuman)
                            {
                                phase = Phase.BribeReply;
                                return pending = parent.BribePrompt(target, actor, price, price <= w.Civilizations[actor].Gold);
                            }
                            if (w.NetworkDecisions != null)
                            {
                                answer = w.NetworkDecisions.AskBribe(actor, target, price, price <= w.Civilizations[actor].Gold);
                                phase = Phase.RemoteReply;
                                break;
                            }
                        }
                        else if (w.Civilizations[actor].Gold / 2 < price)
                        { return Finish(0); }
                        phase = Phase.Transfer;
                        break;
                    case Phase.RemoteReply:
                        reply = answer!();
                        goto case Phase.BribeReply;
                    case Phase.BribeReply:
                        if (reply is null)
                        { return pending; }
                        if (reply != 1)
                        { return Finish(0); }
                        pending = null;
                        phase = Phase.Transfer;
                        break;
                    case Phase.Transfer:
                        if (w.NetworkDecisions is { } network && !w.Multiplayer.NetworkHost)
                        {
                            confirmed ??= network.RequestBribe(target, actor, price);
                            if (!confirmed())
                            { return null; }
                        }
                        // A promoted requester can already have the previous
                        // host's ownership acknowledgement in its world.
                        else if (confirmed == null || w.Entities.Units.Storage[target].Owner.Value != actor)
                        {
                            parent.ApplyBribe(target, actor, victim, price);
                            w.NetworkDecisions?.PublishBribe();
                        }
                        Notices();
                        return Finish(0);
                    case Phase.Escape:
                        var pretext = escape!.ResumeDecision(pending is UnitMissionDecision.Lifecycle ? fullReply : null);
                        if (pretext is not null)
                        { return pending = new UnitMissionDecision.Lifecycle(pretext); }
                        pending = null;
                        if (escape.Result is null)
                        { return null; }
                        presentationFailures.AddRange(escape.PresentationFailures);
                        return Finish(1);
                    default:
                        return null;
                }
            }
        }

        private void Notices()
        {
            var w = parent.World;
            ref var unit = ref w.Entities.Units.Storage[target];
            parent.Effects.Publish();
            if (w.Multiplayer.LocalHuman == actor || w.Multiplayer.LocalHuman == victim)
            { parent.Effects.Sound(UnitEspionageSound.Spy); }
            if (parent.Human(actor) && w.Multiplayer.LocalHuman == actor)
            {
                parent.Effects.RefreshStatus(actor);
                if (!w.Multiplayer.Saved.AutoplayActive)
                {
                    parent.Effects.Recruited(parent.Subject(target), price);
                }
            }
            if (!w.Multiplayer.Saved.AutoplayActive && parent.Human(victim) && w.Multiplayer.LocalHuman == victim)
            {
                parent.Effects.EnsureVisible(unit.Position);
                parent.Effects.Deserted(parent.Subject(target), parent.Plural(actor));
            }
            w.NetworkDecisions?.BribeNotices(target, actor, victim);
            parent.Effects.Redraw(unit.Position);
            if (parent.Human(victim) && w.Multiplayer.LocalHuman == victim)
            { parent.Effects.Delay(30); }
        }

        private void Sabotage()
        {
            var w = parent.World;
            if (w.Multiplayer.LocalHuman == unchecked((sbyte)w.Entities.Units.Storage[target].Owner.Value) || w.Multiplayer.LocalHuman == actor)
            { parent.Effects.Sound(UnitEspionageSound.SmallExplosion); }
            parent.Effects.Sabotaged(parent.Subject(actorUnit!.Value, actor), parent.Subject(target));
            w.NetworkDecisions?.UnitSabotage(parent.Subject(actorUnit.Value, actor), parent.Subject(target));
            var position = w.Entities.Units.Storage[target].Position;
            parent.Effects.Explosion(position);
            w.NetworkDecisions?.SpyExplosion(position);
            ref var unit = ref w.Entities.Units.Storage[target];
            int remaining = UnitMovement.RemainingHitPoints(w, parent.Rules, ref unit);
            unit.Damage = unchecked((byte)(unit.Damage + remaining / 2));
            parent.Effects.Redraw(position);
            w.NetworkDecisions?.SabotageRedraw(position);
        }

        private UnitMissionDecision? Finish(int result) { Result = result; phase = Phase.Done; pending = null; escape?.Dispose(); escape = null; return null; }
        public void Dispose() { disposed = true; escape?.Dispose(); }
    }
}
