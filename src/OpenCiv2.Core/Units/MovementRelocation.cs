using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>U02 presentation inputs. SavedHumans is the real autoplay membership captured by its owner;
/// Shift changes animation only. Undefined original viewer/treaty memory is not a production input.</summary>
public sealed record MovementViewerInputs(bool ShiftDown, int Unanimated = 0,
    CivilizationSet? SavedHumans = null);
public sealed record MovementLandingNotice(int Recipient, int MoverCivilization, CityTarget City, string CityName);
public sealed record MovementSlide(UnitTarget Unit, MapPoint Origin, MapPoint Destination, int Direction);
public sealed record MovementRelocationResult(bool HasHut, bool LocalSeen, bool LocalAnimated,
    int Unanimated, IReadOnlyList<Exception> PresentationFailures)
{
    internal Func<MovementRelocationResult?>? Continue { get; init; }
}
public interface INetworkMovement
{
    void DrawArea(MapPoint point, int civilization = 0);
    void Expulsion(ExpulsionNotice notice);
    void LossSound(MovementLossSound sound);
    void DrawSquare(MapPoint point);
    void AnnounceDrop(int viewer, ParadropAnnouncement announcement);
    void SlideDrop(int viewer, UnitSlot actor, MapPoint target, int direction);
    void ShowMove(int viewer, UnitSlot slot, MovementStep step, bool animate);
    void CombatFocus(int viewer, PreparedCombat combat);
    void CombatRedraw(int viewer, MapPoint origin, MapPoint target);
    void CombatExplosion(int viewer, MapPoint position, int kind);
    void CombatAudio(int viewer, CombatSound sound, int argument);
    void CombatSlide(int viewer, PreparedCombat combat, int direction, CombatSoundCue? sound);
    void Casualty(int viewer, UnitSlot loser, UnitSlot opponent, int year, MapPoint battle);
    void SynchronizeMovement();
    void SynchronizeDeletion(MapPoint position, CitySlot? home);
    bool? Lock(int civilization, MapPoint from, MapPoint to);
    bool Cleanup(int civilization, MapPoint origin);
    void Synchronize();
    void RequestStack(UnitSlot unit, MovementStep step, Action present);
    bool WaitingForStack { get; }
    void ChangeFeatures(TileChange.Features change);
    void ChangeOwner(MapPoint point, int owner);
    void ChangeClaimant(MapPoint point, int owner);
    void ChangeTerrain(MapPoint point, TerrainResult result);
    void Remember(MapPoint point, int observer, MapFeatures features, bool immediate = false);
    void Explore(MapPoint point, int observer);
}

public interface IMovementRelocationEffects
{
    void MoveCursor(MapPoint point);
    void EnsureOriginVisible(MapPoint point);
    void EnsureMovementVisible(MovementSlide movement, int owner) => EnsureOriginVisible(movement.Origin);
    void Landing(MovementLandingNotice notice);
    void Publish();
    void Redraw(MapPoint point);
    /// <summary>Optional MOVPIECE sound and animation; failure never cancels actual relocation.</summary>
    void Slide(MovementSlide movement);
}

/// <summary>U02 Movement publication and viewers, Landing alert and local Authority and relocation.
/// Admission/charge precede this service; ordinary arrival and common finish follow it.</summary>
public sealed class MovementRelocation(GameState world, RuleTables rules, StackOperations stacks,
    UnitCargo cargo, IMovementRelocationEffects effects)
{
    public static MapPoint Destination(GameState world, MapPoint from, int direction) =>
        MapNeighborhoods.Offset(world.Map.Geometry, from, MapNeighborhoods.Directions[direction], world.Globals.Rules.FlatWorld);

    public MovementRelocationResult Apply(UnitSlot slot, MovementStep step, bool originOcean, int cost, MovementViewerInputs inputs)
    {
        MapKnowledge.RequireLocal(world);
        var failures = new List<Exception>();
        void Present(Action action)
        { try { action(); } catch (Exception error) { failures.Add(error); } }
        ref var unit = ref world.Entities.Units.At(slot);
        int observer = world.Multiplayer.LocalHuman;
        if (observer < -1 || observer >= EntityLimits.Civilizations)
        { throw new InvalidOperationException("U02 local movement observer must be absent or a civilization slot"); }
        if (observer > 0 && step.Owner == 0 && step.DestinationTerrain != Terrain.Ocean && world.Map.TileAt(step.From).RevealedTo.Contains(observer)
            && !unit.Visibility.Contains(observer) && unchecked((sbyte)unit.Owner.Value) != observer)
        {
            var nearest = CityQueries.Nearest(world, step.From).Slot;
            if (nearest is { } city && world.Entities.Cities.At(city).Owner.Value == observer)
            { unit.Visibility = unit.Visibility.Union(world.Map.TileAt(step.From).RevealedTo); }
        }
        if (observer > 0 && step.City is not null && step.DestinationOwner is { } destinationOwner && destinationOwner != step.Owner
            && world.Map.TileAt(step.To).RevealedTo.Contains(observer))
        {
            if (world.Civilizations[observer].Treaties[step.Owner].Embassy
                || world.Civilizations[observer].Treaties[destinationOwner].Embassy || observer == destinationOwner)
            { MapKnowledge.MarkUnitSeen(world, slot, observer); }
        }
        // U02 viewer flags are decided before lifting or sending RealtimeStacker.
        bool SeenBy(int viewer)
        {
            ref var mover = ref world.Entities.Units.At(slot);
            if (mover.Visibility.Contains(viewer) || mover.Owner.Value == viewer || step.Owner == viewer || world.Globals.RevealMap != 0)
            { return true; }
            for (int i = 0; i < MapLimits.Directions; i++)
            {
                var point = Destination(world, step.To, i);
                if (world.Map.Geometry.InBounds(point) && world.Map.CityOrUnitOwner(point) == viewer)
                { return true; }
            }
            return false;
        }
        int remoteSeen = 0, remoteAnimated = 0;
        if (world.NetworkMovement != null)
        {
            for (int viewer = 1; viewer <= 7; viewer++)
            {
                if (viewer == observer || !world.Globals.CivsAlive.Contains(viewer) ||
                    !(world.Globals.HumanPlayers.Contains(viewer) || world.Multiplayer.Saved.AutoplayActive &&
                    inputs.SavedHumans is { } saved && saved.Contains(viewer)))
                { continue; }
                if (!SeenBy(viewer))
                { continue; }
                remoteSeen |= 1 << viewer;
                if (!((cost == 0 || step.Owner == viewer && rules.Units[unit.Type.Value].Domain == RuleDomain.Air) &&
                    (step.Owner != viewer || unit.Orders == UnitOrder.GoTo)))
                { remoteAnimated |= 1 << viewer; }
            }
        }
        bool seen = false, animate = false;
        int unanimated = inputs.Unanimated;
        // U02's supported repair: no normal observer means no viewer or animation.
        if (observer > 0 && world.Globals.CivsAlive.Contains(observer)
            && (world.Globals.HumanPlayers.Contains(observer) || world.Multiplayer.Saved.AutoplayActive
                && (inputs.SavedHumans ?? throw new InvalidOperationException("U02 autoplay viewers require saved human membership")).Contains(observer)))
        {
            seen = SeenBy(observer);
            if (seen && (observer == step.Owner || world.Globals.GameOptions.EnemyMoves || step.City is not null))
            {
                animate = !inputs.ShiftDown;
                if ((cost == 0 || inputs.ShiftDown || observer == step.Owner && step.Domain == RuleDomain.Air)
                    && (observer != step.Owner || unit.Orders == UnitOrder.GoTo))
                {
                    animate = false;
                    unanimated = observer == step.Owner ? 2 : 1;
                    if (observer == step.Owner)
                    { Present(() => effects.MoveCursor(step.To)); }
                }
            }
        }
        if (seen)
        {
            Present(() => effects.EnsureMovementVisible(new(new(slot, world.Entities.Units.At(slot).Token), step.From, step.To, step.Direction), step.Owner));
            if (originOcean && step.DestinationTerrain != Terrain.Ocean && observer != step.Owner && step.Owner != 0
                && rules.Units[unit.Type.Value].Domain == RuleDomain.Land)
            {
                ref var count = ref world.Civilizations[step.Owner].ContinentMilitary[world.Map.TileAt(step.To).Region];
                if (count == 0)
                { ++count; }
                // An unowned destination has no treaty partner. Preserve the early count,
                // and apply treaty suppression only to an actual captured owner.
                bool protectedByTreaty = step.DestinationOwner is { } owner
                    && (world.Civilizations[step.Owner].Treaties[owner].Ceasefire || world.Civilizations[step.Owner].Treaties[owner].Peace);
                if (!protectedByTreaty)
                {
                    var nearest = CityQueries.Nearest(world, step.From).Slot;
                    if (nearest is { Value: > 0 } city && world.Entities.Cities.At(city).Owner.Value == observer && !world.Multiplayer.Saved.AutoplayActive)
                    {
                        var record = world.Entities.Cities.At(city);
                        effects.Landing(new(observer, step.Owner, new(city, record.Token), record.Name));
                    }
                }
            }
        }
        effects.Publish();
        var network = world.NetworkMovement;
        network?.SynchronizeMovement();
        bool remote = network != null && !world.Multiplayer.NetworkHost && world.Globals.HumanPlayers.Contains(step.Owner);
        bool hut = remote && world.Map.Hut(step.To);
        void SendViewers()
        {
            if (network == null)
            { return; }
            for (int viewer = 1; viewer <= 7; viewer++)
            {
                if (viewer != world.Multiplayer.LocalHuman && (remote || (remoteSeen & (1 << viewer)) != 0))
                { network.ShowMove(viewer, slot, step, (remoteAnimated & (1 << viewer)) != 0); }
            }
        }
        void Animate()
        {
            if (animate)
            { Present(() => effects.Slide(new(new(slot, world.Entities.Units.At(slot).Token), step.From, step.To, step.Direction))); }
            else if (seen)
            { Present(() => effects.Redraw(step.From)); }
        }
        if (remote)
        {
            network!.RequestStack(slot, step, () =>
            {
                Animate();
                SendViewers();
            });
            return new(hut, seen, animate, unanimated, failures.AsReadOnly());
        }
        if (world.RemoteEntities is { } entities)
        {
            // U02 client AI uses the ordinary movement sequence. Each U01
            // primitive still goes to the host, even with child sync disabled.
            bool lifted = false;
            int current = -1, next = -1;
            MovementRelocationResult? Resume()
            {
                if (!lifted)
                {
                    if (!entities.Lift(slot))
                    { return null; }
                    lifted = true;
                    PublishLift();
                    current = stacks.First(slot.Value);
                    if (current >= 0)
                    { next = stacks.Next(current); }
                }
                while (current >= 0)
                {
                    if (!entities.Relocate(new(checked((ushort)current)), step.To))
                    { return null; }
                    current = next;
                    if (current >= 0)
                    { next = stacks.Next(current); }
                }
                return Complete();
            }
            return new(false, seen, animate, unanimated, failures.AsReadOnly()) { Continue = Resume };
        }
        cargo.Lift(slot.Value, false);
        PublishLift();
        stacks.RelocateStack(slot.Value, step.To, false);
        return Complete();

        void PublishLift()
        {
            network?.SynchronizeMovement();
            SendViewers();
            Animate();
            stacks.ClearVisibility(slot.Value);
            if (step.DestinationTerrain != Terrain.Ocean)
            { stacks.MarkSeen(slot.Value, step.DestinationOwner ?? -1); }
            hut = world.Map.Hut(step.To);
        }
        MovementRelocationResult Complete()
        {
            network?.SynchronizeMovement();
            effects.Publish();
            return new(hut, seen, animate, unanimated, failures.AsReadOnly());
        }
    }
}
