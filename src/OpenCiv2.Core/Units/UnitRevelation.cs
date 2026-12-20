using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>Real meeting and pre-meeting disclosure boundaries. Callers publish the final world separately.</summary>
public interface IUnitRevelationEffects
{
    void RevealOrigin(MapPoint position);

    void Meet(int actingCivilization, int otherCivilization, MapPoint position);
}

/// <summary>W03 §§3–5 local surroundings: terrain, adjacent interactions, then extended observers.
/// Presentation chooses its own repaint regions; network tile synchronization is a separate adapter.</summary>
public sealed partial class UnitRevelation
{
    private readonly GameState world;
    private readonly RuleTables rules;
    private readonly StackOperations stacks;
    private readonly SharedGoals goals;
    private readonly IUnitRevelationEffects effects;
    private readonly DiplomaticContact? contact;

    public UnitRevelation(GameState world, RuleTables rules, StackOperations stacks, IUnitRevelationEffects effects)
    {
        this.world = world;
        this.rules = rules;
        this.stacks = stacks;
        this.effects = effects ?? throw new ArgumentNullException(nameof(effects));
        goals = new(world, rules, new MovementGoalQueries(world, rules));
    }

    public UnitRevelation(GameState world, RuleTables rules, StackOperations stacks,
        DiplomaticContact contact, IUnitRevelationEffects effects) : this(world, rules, stacks, effects)
    { this.contact = contact; }

    public Operation Begin(int slot, bool allowContact, string call) => new(this, slot, allowContact, call);

    /// <summary>Explicit W03 scan cursor. Entry values and the current neighbor survive contact;
    /// later neighbors and post-contact rule/treaty reads remain live.</summary>
    public sealed partial class Operation : IDisposable
    {
        private enum Stage { Start, Adjacent, CityContact, UnitContact, Extended, Complete }
        private readonly UnitRevelation parent;
        private readonly int slot;
        private readonly bool allowContact;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private DiplomaticContact.Operation? child;
        private Stage stage;
        private MapPoint origin, point;
        private int owner, next, other, otherOwner, otherType;
        private RuleDomain domain;
        private bool extended, hidden, originOcean, fullMap, originPublished;
        private bool faulted, disposed, advancing;
        public bool Completed => stage == Stage.Complete;
        public DiplomaticContactDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(UnitRevelation parent, int slot, bool allowContact, string call, UnitRevelationState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.slot = slot;
            this.allowContact = allowContact;
            this.call = call;
            if (saved is not null)
            { RestoreSaved(saved); }
        }
        public DiplomaticContactDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed revelation cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(parent.world);
                if (Pending is not null && answer is null)
                { return Pending; }
                if (Pending is null)
                { answer = null; }
                Pending = null;
                advancing = true;
                while (!Completed)
                {
                    switch (stage)
                    {
                        case Stage.Start:
                            RevealTerrain();
                            stage = Stage.Adjacent;
                            break;
                        case Stage.Adjacent:
                            if (next == MapLimits.Directions)
                            { stage = Stage.Extended; break; }
                            VisitAdjacent();
                            if (stage == Stage.Adjacent)
                            { ++next; }
                            break;
                        case Stage.CityContact:
                        case Stage.UnitContact:
                            if (child is not null)
                            {
                                Pending = child.Resume(answer);
                                answer = null;
                                if (!child.Completed)
                                { return Pending; }
                                failures.AddRange(child.PresentationFailures);
                                child.Dispose();
                                child = null;
                            }
                            if (stage == Stage.UnitContact)
                            { FinishAdjacent(); }
                            ++next;
                            stage = Stage.Adjacent;
                            break;
                        case Stage.Extended:
                            RevealExtended();
                            // W03 §6, N02 §8. A host flushes even an empty turn-zero batch.
                            parent.world.HostTileSynchronization?.Invoke();
                            stage = Stage.Complete;
                            break;
                    }
                }
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { disposed = true; child?.Dispose(); }

        private void RevealTerrain()
        {
            origin = parent.Unit(slot).Position;
            owner = unchecked((sbyte)parent.Unit(slot).Owner.Value);
            var entryRule = parent.Rule(slot);
            extended = entryRule.Abilities.SeeTwo;
            hidden = entryRule.Abilities.Submarine;
            domain = entryRule.Domain;
            originOcean = parent.world.Map.TileAt(origin).Ocean;
            fullMap = parent.world.Globals.RevealMap != 0;
            if (owner == 0)
            {
                parent.Unit(slot).Visibility = parent.Unit(slot).Visibility.Union(parent.world.Map.TileAt(origin).RevealedTo);
            }

            for (int i = 0; i < 25; ++i)
            {
                var point = parent.Offset(origin, i);
                if (!parent.world.Map.Geometry.InBounds(point)
                    || !(i < MapLimits.Directions || i == 20 || extended && SeesMedium(domain, parent.world.Map.TileAt(point).Ocean)))
                {
                    continue;
                }
                MapKnowledge.Remember(parent.world, owner, point);
                MapKnowledge.Explore(parent.world, owner, point);
            }
        }

        private void VisitAdjacent()
        {
            point = parent.Offset(origin, next);
            if (!parent.world.Map.Geometry.InBounds(point))
            { return; }
            var city = CityQueries.At(parent.world, point);
            if (city is { } citySlot)
            {
                int cityOwner = unchecked((sbyte)parent.world.Entities.Cities.At(citySlot).Owner.Value);
                if (cityOwner != owner)
                {
                    MapKnowledge.RevealCity(parent.world, owner, citySlot);
                    if (!hidden)
                    { parent.stacks.MarkSeen(slot, cityOwner); }
                    if (domain == RuleDomain.Land && !parent.Relation(cityOwner, owner).Peace)
                    {
                        parent.Goal(cityOwner, point, RuleRole.Attack, 4);
                        parent.Goal(cityOwner, point, RuleRole.Defend, 2);
                    }
                }
            }
            bool neighborOcean = parent.world.Map.TileAt(point).Ocean;
            if (hidden && !neighborOcean)
            { return; }
            other = parent.stacks.FirstAt(point);
            if (other < 0)
            {
                if (!parent.world.Map.TileAt(origin).Ocean && parent.world.Map.CityOwner(point) is { } cityOwner
                    && cityOwner != owner && !parent.Relation(owner, cityOwner).Contact)
                {
                    PublishOrigin();
                    if (allowContact)
                    { stage = Stage.CityContact; BeginContact(cityOwner); }
                }
                return;
            }
            otherOwner = unchecked((sbyte)parent.Unit(other).Owner.Value);
            otherType = parent.Unit(other).Type.Value;
            if (otherOwner == owner)
            { return; }
            if (!hidden || parent.rules.Units[otherType].Abilities.DetectSubmarines)
            {
                if (parent.world.Map.CityOwner(origin) is null)
                { parent.stacks.MarkSeen(slot, otherOwner); }
                if (!parent.Relation(owner, otherOwner).Alliance)
                { UnitOrders.WakeSentries(parent.world, parent.rules, parent.stacks, other); }
                if (parent.world.Globals.HumanPlayers.Contains(otherOwner)
                    ? neighborOcean == originOcean : neighborOcean || !originOcean)
                { UnitOrders.InterruptGoto(ref parent.Unit(other), parent.rules); }
            }
            if (!parent.rules.Units[otherType].Abilities.Submarine || parent.stacks.Count(other) > 1 || parent.Rule(slot).Abilities.DetectSubmarines)
            {
                if (city is null)
                { parent.stacks.MarkSeen(other, owner); }
                if (domain == RuleDomain.Air || (parent.world.Globals.HumanPlayers.Contains(owner)
                    ? neighborOcean == originOcean : originOcean || !neighborOcean))
                { UnitOrders.InterruptGoto(ref parent.Unit(slot), parent.rules); }
                if (neighborOcean && otherOwner != 0 && !parent.Relation(owner, otherOwner).Peace)
                { parent.Goal(owner, point, RuleRole.NavalSuperiority, parent.rules.Units[otherType].Abilities.Submarine ? 3 : 2); }
            }
            if (parent.Rule(slot).Domain == RuleDomain.Land && !originOcean && !neighborOcean
                && (parent.rules.Units[otherType].Domain != RuleDomain.Air || city is not null))
            {
                if (!fullMap)
                { PublishOrigin(); }
                if (allowContact && parent.Unit(slot).Type.Value != UnitTypeIds.Partisans)
                { stage = Stage.UnitContact; BeginContact(otherOwner); return; }
                FinishAdjacent();
            }
        }

        private void FinishAdjacent()
        {
            if (unchecked((sbyte)parent.Rule(slot).Role) < 6)
            { parent.Goal(otherOwner, point, RuleRole.Defend, owner == 0 ? 1 : 2); }
            if (!parent.Relation(owner, otherOwner).Peace)
            {
                int priority = otherOwner != 0 && parent.rules.Units[otherType].Role != RuleRole.Diplomacy
                    && !(parent.Unit(other).Orders == UnitOrder.Fortified && parent.rules.Units[otherType].Role == RuleRole.Defend) ? 3 : 1;
                parent.Goal(owner, point, RuleRole.Attack, priority);
            }
        }

        private void RevealExtended()
        {
            for (int i = MapLimits.Directions; i < 25; ++i)
            {
                if (i == 20)
                {
                    continue;
                }
                var point = parent.Offset(origin, i);
                if (!parent.world.Map.Geometry.InBounds(point))
                {
                    continue;
                }
                int other = parent.stacks.FirstAt(point);
                int otherOwner = parent.world.Map.CityOrUnitOwner(point) is { } tileOwner ? tileOwner : -1;
                var city = CityQueries.At(parent.world, point);
                if (otherOwner == owner)
                {
                    continue;
                }
                if (extended && SeesMedium(domain, parent.world.Map.TileAt(point).Ocean))
                {
                    if (city is { } citySlot)
                    {
                        MapKnowledge.RevealCity(parent.world, owner, citySlot);
                    }
                    if (other >= 0 && !parent.Rule(other).Abilities.Submarine)
                    {
                        if (city is null)
                        {
                            parent.stacks.MarkSeen(other, owner);
                        }
                        if (parent.world.Map.TileAt(point).Ocean && otherOwner != 0 && !parent.Relation(owner, otherOwner).Peace)
                        {
                            parent.Goal(owner, point, RuleRole.NavalSuperiority, 2);
                        }
                    }
                }
                if (other >= 0 && !hidden && parent.Rule(other).Abilities.SeeTwo
                    && SeesMedium(parent.Rule(other).Domain, parent.world.Map.TileAt(origin).Ocean))
                {
                    UnitOrders.InterruptGoto(ref parent.Unit(other), parent.rules);
                    UnitOrders.WakeSentries(parent.world, parent.rules, parent.stacks, other);
                    if (parent.world.Map.CityOwner(origin) is null)
                    {
                        parent.stacks.MarkSeen(slot, otherOwner);
                    }
                    if (!parent.world.Map.TileAt(point).Ocean && otherOwner != 0 && !parent.Relation(otherOwner, owner).Peace)
                    {
                        parent.Goal(otherOwner, origin, RuleRole.NavalSuperiority, 2);
                    }
                }
                if (city is not null && parent.world.Map.TileAt(origin).RevealedTo.Contains(otherOwner)
                    && parent.Rule(slot).Attack != 0 && !hidden)
                {
                    parent.stacks.MarkSeen(slot, otherOwner);
                }
            }
        }

        private void PublishOrigin()
        {
            if (!originPublished)
            {
                parent.effects.RevealOrigin(origin);
                originPublished = true;
            }
        }

        private void BeginContact(int civilization)
        {
            string childCall = call + "/adjacent-" + next;
            if (parent.contact is null)
            { parent.effects.Meet(owner, civilization, point); }
            else
            { child = parent.contact.Begin(owner, civilization, point, childCall); }
        }
    }

    private ref Unit Unit(int slot) => ref world.Entities.Units.Storage[slot];

    private UnitRule Rule(int slot) => rules.Units[Unit(slot).Type.Value];

    private ref Relationship Relation(int from, int to) => ref world.Civilizations[from].Treaties[to];

    private void Goal(int owner, MapPoint position, RuleRole role, int priority) =>
        goals.AddCurrent(owner, position, (int)role, priority);

    private MapPoint Offset(MapPoint origin, int index) =>
        MapNeighborhoods.Offset(world.Map.Geometry, origin, MapNeighborhoods.Radius[index], world.Globals.Rules.FlatWorld);

    private static bool SeesMedium(RuleDomain domain, bool ocean) =>
        domain == RuleDomain.Air || ocean == (domain == RuleDomain.Sea);

    public void Reveal(int slot, bool allowContact)
    {
        if (allowContact && contact is not null)
        { throw new InvalidOperationException("Contact-capable revelation requires Begin/Resume"); }
        using var operation = Begin(slot, allowContact, "revelation");
        while (!operation.Completed)
        { operation.Resume(); }
    }

}
