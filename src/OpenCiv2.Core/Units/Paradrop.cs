using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public enum ParadropRejection { AlreadyMoved, RequiresCityOrAirbase, Ocean, ForeignUnit, Range }
public sealed record ParadropAnnouncement(UnitSlot Unit, string Adjective, string UnitName, string? CityName, MapPoint Target);
public interface IParadropEffects
{
    void Rejected(UnitSlot unit, ParadropRejection reason, int range);
    void EnterTargeting(UnitSlot unit);
    void EnsureVisible(MapPoint target, int actor);
    void Announce(ParadropAnnouncement announcement);
    void Redraw(MapPoint origin);
    void Animate(UnitSlot unit, MapPoint approach, MapPoint target, int direction);
    void MoveCursor(MapPoint target);
    void CityUnitChanged(UnitSlot unit, MapPoint origin);
    void RedrawStatus();
}
public abstract record ParadropDecision
{
    public sealed record Attack(AttackWarning Warning) : ParadropDecision;
    public sealed record Capture(CityCaptureDecision Decision) : ParadropDecision;
    public sealed record Contact(DiplomaticContactDecision Decision) : ParadropDecision;
}

/// <summary>U05 local paradrop with actual V04 permission, U01 cargo/placement, C09 capture and W03
/// revelation. P01/P05 own command availability and map-click acceptance. See U05's X01 repairs
/// for unwritten presentation locals, absent nearest cities and absent animation approaches.</summary>
public sealed partial class Paradrop(GameState world, RuleState ruleState, StackOperations stacks, UnitCargo cargo,
    UnitRevelation revelation, CityCapture capture, AttackConfirmation confirmation, GameplayRandom random, IParadropEffects effects)
{
    private RuleTables rules => ruleState.Definitions;
    private GameState World => world;
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    private bool Human(int owner) => world.Globals.HumanPlayers.Contains(owner);
    public bool Enter()
    {
        MapKnowledge.RequireLocal(world);
        var actor = world.Globals.ActiveUnit ?? throw new InvalidOperationException("Paradrop requires an active actor");
        if (!PlayerEntryAllowed(actor))
        { return false; }
        effects.EnterTargeting(actor);
        return true;
    }
    private bool PlayerEntryAllowed(UnitSlot actor)
    {
        if (Unit(actor).MovesUsed != 0 || Unit(actor).Flags.Paradropped)
        { effects.Rejected(actor, ParadropRejection.AlreadyMoved, rules.Cosmic.ParadropRange); return false; }
        if ((world.Map.TileAt(Unit(actor).Position).Features & MapFeatures.CitySite) == 0)
        { effects.Rejected(actor, ParadropRejection.RequiresCityOrAirbase, rules.Cosmic.ParadropRange); return false; }
        return true;
    }
    public Operation Begin(UnitSlot actor, MapPoint target, string call) => new(this, actor, target, call);
    /// <summary>Accepted-coordinate player command: apply player entry checks, then the actual
    /// target operation. Cursor targeting belongs to the host; AI Begin retains its direct entry.</summary>
    public Operation BeginPlayer(UnitSlot actor, MapPoint target, string call) => new(this, actor, target, call, true);
    private MapPoint Neighbor(MapPoint target, int index) => index == MapLimits.Directions ? target
        : MapNeighborhoods.Offset(world.Map.Geometry, target, MapNeighborhoods.Directions[index], world.Globals.Rules.FlatWorld);

    private (bool[] Seen, bool[] Animate) Viewers(int owner, int targetOwner, CitySlot? city, MapPoint target)
    {
        // X01 repair: presentation-only unwritten entries start false; no original stack inputs.
        bool[] seen = new bool[EntityLimits.Civilizations], animate = new bool[EntityLimits.Civilizations];
        for (int viewer = 1; viewer < EntityLimits.Civilizations; ++viewer)
        {
            if (world.NetworkMovement == null && world.Multiplayer.LocalHuman != viewer ||
                !world.Globals.CivsAlive.Contains(viewer) || !Human(viewer))
            { continue; }
            seen[viewer] = owner == viewer || world.Globals.RevealMap != 0;
            if (city is not null && targetOwner != owner && world.Map.TileAt(target).RevealedTo.Contains(viewer)
                && (world.Civilizations[viewer].Treaties[owner].Embassy || world.Civilizations[viewer].Treaties[targetOwner].Embassy))
            { seen[viewer] = true; }
            for (int i = 0; i <= MapLimits.Directions; ++i)
            {
                var point = Neighbor(target, i);
                if (world.Map.Geometry.InBounds(point) && world.Map.CityOrUnitOwner(point) == viewer)
                { seen[viewer] = true; }
            }
            animate[viewer] = seen[viewer] && (viewer == owner || world.Globals.GameOptions.EnemyMoves || city is not null);
        }
        return (seen, animate);
    }
    private bool Local(bool[] viewers) => world.Multiplayer.LocalHuman is > 0 and < EntityLimits.Civilizations && viewers[world.Multiplayer.LocalHuman];

    private static Relationship ProtectedRelations => new() { Ceasefire = true, Peace = true, Alliance = true };
    private ParadropEntry? Admit(UnitSlot actor, MapPoint target, bool player)
    {
        if (player && !PlayerEntryAllowed(actor))
        { return null; }
        int owner = Unit(actor).Owner.Value;
        var origin = Unit(actor).Position;
        int range = rules.Cosmic.ParadropRange;
        ParadropRejection? rejection = world.Map.TileAt(target).Ocean ? ParadropRejection.Ocean
            : world.Map.UnitOwner(target) is { } unitOwner && unitOwner != owner ? ParadropRejection.ForeignUnit
            : world.Map.Geometry.StepDistance(Unit(actor).Position, target, world.Globals.Rules.FlatWorld) > range ? ParadropRejection.Range : null;
        if (rejection is { } reason)
        { if (Human(owner)) { effects.Rejected(actor, reason, range); } return null; }
        return new(owner, origin, range, world.Map.Owner(target), CityQueries.At(world, target));
    }
    private bool Permit(UnitSlot actor, ParadropEntry entry, out AttackConfirmation.Operation? attack)
    {
        attack = null;
        if (entry.City is not null && entry.TargetOwner != entry.Owner && DiplomaticRelations.Intersects(world.Civilizations[entry.Owner].Treaties[entry.TargetOwner ?? -1], ProtectedRelations))
        {
            if (!Human(entry.Owner))
            { UnitMovement.Exhaust(world, rules, ref Unit(actor)); return false; }
            attack = confirmation.Begin(entry.Owner, entry.TargetOwner ?? -1, ProtectedRelations);
        }
        return true;
    }
    private IEnumerator<bool> Land(UnitSlot actor, MapPoint target, ParadropEntry entry, string call)
    {
        int owner = entry.Owner, targetOwner = entry.TargetOwner ?? -1;
        var origin = entry.Origin;
        var city = entry.City;
        var (seen, animate) = Viewers(owner, targetOwner, city, target);
        var nearest = CityQueries.Nearest(world, target).Slot;
        var announcement = new ParadropAnnouncement(actor, CivilizationText.Adjective(world, ruleState, owner),
            rules.Units[Unit(actor).Type.Value].Identity.Name, nearest is { } nearby ? world.Entities.Cities.At(nearby).Name : null, target);
        if (Local(seen))
        {
            effects.EnsureVisible(target, owner);
            if (!Human(owner) && !world.Multiplayer.Saved.AutoplayActive)
            { effects.Announce(announcement); }
        }
        if (world.NetworkMovement is { } network)
        {
            for (int v = 1; v < EntityLimits.Civilizations; v++)
            {
                if (v != world.Multiplayer.LocalHuman && world.Globals.CivsAlive.Contains(v) && Human(v) &&
                    seen[v] && !Human(owner) && !world.Multiplayer.Saved.AutoplayActive)
                { network.AnnounceDrop(v, announcement); }
            }
        }
        int best = 0;
        int? direction = null;
        MapPoint? approach = null;
        for (int i = 0; i < MapLimits.Directions; ++i)
        {
            var point = Neighbor(target, i);
            if (!world.Map.Geometry.InBounds(point))
            { continue; }
            int score = random.PrimaryModulo(new ChoiceKey("U05.paradrop-approach", call, i), 6);
            var offset = MapNeighborhoods.Directions[i];
            if (offset.X != 0 && offset.Y != 0)
            { score += 3; }
            if (world.Map.CityOrUnitOwner(point) is null)
            { score += 200; }
            if (score > best)
            { best = score; direction = i ^ 4; approach = point; }
        }
        Unit(actor).Orders = UnitOrder.None;
        var client = world.RemoteEntities;
        if (client == null)
        { cargo.Lift(actor.Value, false); }
        else
        {
            world.NetworkMovement?.SynchronizeMovement();
            while (!client.Lift(actor))
            { yield return false; }
        }
        int observer = world.Multiplayer.LocalHuman;
        if (observer == owner || world.Globals.RevealMap != 0 || Unit(actor).Visibility.Contains(observer)
            || Unit(actor).Owner.Value == unchecked((byte)observer))
        { effects.Redraw(origin); }
        // No winning approach suppresses only animation. Gameplay relocation continues.
        if (Local(animate) && approach is { } from && direction is { } heading)
        { effects.Animate(actor, from, target, heading); }
        stacks.ClearVisibility(actor.Value);
        if (world.Globals.ActiveUnit == actor && world.Multiplayer.LocalHuman == owner)
        { effects.MoveCursor(target); }
        if (client == null)
        { stacks.RelocateStack(actor.Value, target, false); }
        else
        {
            world.NetworkMovement?.SynchronizeMovement();
            for (int member = stacks.First(actor.Value); member >= 0;)
            {
                int next = stacks.Next(member);
                while (!client.Relocate(new(checked((ushort)member)), target))
                { yield return false; }
                member = next;
            }
        }
        if (world.NetworkMovement is { } relay)
        {
            relay.Synchronize();
            for (int v = 1; v < EntityLimits.Civilizations; v++)
            {
                if (v == world.Multiplayer.LocalHuman || !world.Globals.CivsAlive.Contains(v) || !Human(v))
                { continue; }
                if (world.Globals.RevealMap != 0 || Unit(actor).Visibility.Contains(v) || Unit(actor).Owner.Value == v)
                { world.NetworkDecisions?.DrawSquare(v, target); }
                if (animate[v] && direction is { } slide)
                { relay.SlideDrop(v, actor, target, slide); }
            }
        }
        Unit(actor).Flags.Paradropped = true;
    }
    private CityCapture.Operation BeginCapture(UnitSlot actor, ParadropEntry entry, string call)
    {
        if (!Human(entry.Owner))
        { UnitMovement.Exhaust(world, rules, ref Unit(actor)); }
        Unit(actor).Damage = 0;
        world.Globals.MovingUnit = actor;
        return capture.Begin(entry.City!.Value, entry.Owner, 0, entry.Range, call + "/capture");
    }
    private UnitSlot ContinuingActor() => world.Globals.MovingUnit ?? throw new InvalidOperationException("Capture did not retain a continuing paradrop actor");
    private void Finish(UnitSlot actor, MapPoint origin)
    {
        effects.CityUnitChanged(actor, origin);
        Unit(actor).Flags.Garrison = false;
        effects.RedrawStatus();
    }
    private AttackConfirmation Confirmation => confirmation;
    private CityCapture CaptureCities => capture;
    private UnitRevelation Revelation => revelation;
}
