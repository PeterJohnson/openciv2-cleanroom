using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>U02/U04/U05/C07/W06 local movement information and selection focus.
/// Core owns activation, relocation, visibility and every retained decision. Cosmetic
/// movement timing is optional; native input flushing must not discard admitted commands.</summary>
public sealed partial class SinglePlayerMovementPresentation(Func<OperationContext> current, Func<int> viewer) :
    IMovementDispatcherEffects, ILandEntryEffects, ICaravanTradeEffects, IUnitExpulsionEffects,
    IForeignUnitEffects, ITransportMovementEffects, IForeignCityEffects, IMovementRelocationEffects,
    IMovementCompletionEffects, ISpecialMovementEffects, IHutEffects, IUnitSelectionEffects
{
    private OperationContext Current => current();
    public SinglePlayerMovementEffects Effects => new(this, this, this, this, this, this, this, this, this, this, this, TooManyCities);
    private void Tell(int recipient, string text)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        (Current.Notify ?? throw new InvalidOperationException("Movement presentation requires a scoped notice publisher"))(
            new((byte)recipient), text);
    }
    public void Publish() => Current.Publish();
    public void Redraw(MapPoint point) => Publish();
    public void RedrawNeighbors(MapPoint point) => Publish();
    public void RedrawMaps() => Publish();
    public void RefreshStatus() => Publish();
    public void CityUnitsChanged(UnitTarget unit, MapPoint oldPosition) => Publish();
    private void Focus(MapPoint point) => new SinglePlayerEmissaryPresentation(current).EnsureVisible(point, viewer());
    public void Focus(UnitTarget unit, MapPoint position, int owner) => Focus(position);
    public void FocusSelectedUnit(UnitSlot unit, MapPoint position) => Focus(position);
    public void MoveCursor(MapPoint point) => Focus(point);
    public void EnsureOriginVisible(MapPoint point) => Focus(point);
    public Action<MovementSlide, int>? Follow { get; init; }
    public void EnsureMovementVisible(MovementSlide movement, int owner)
    {
        EnsureOriginVisible(movement.Origin);
        Follow?.Invoke(movement, owner);
    }
    public void StopBlinking() => Publish();
    public void FlushInput() { }
    public Action<int>? EnemyPause { get; init; }
    public Action<MovementSlide>? Movement { get; init; }
    public void PauseEnemyMovement(int ticks) => EnemyPause?.Invoke(ticks);
    public Action<int, string>? Interruption { get; init; }
    private void Blocked(UnitSlot mover, MapPoint target, string reason)
    {
        if (Interruption is null)
        {
            return;
        }

        var world = Current.World;
        ref var actor = ref world.Entities.Units.At(mover);
        if (actor.Owner.Value != viewer() || actor.Owner.Value != world.Multiplayer.LocalHuman)
        {
            return;
        }

        string name = OpenCiv2.Core.Rules.RuleText.Display(Current.Process.Rules.Definitions.Units[actor.Type.Value].Identity.Name);
        Interruption(actor.Owner.Value, $"{name} · Tile {target.X}, {target.Y} · {reason}");
    }
    public void ZoneBlocked(UnitSlot mover, MapPoint destination) => Blocked(mover, destination, "Enemy zone of control blocks this move.");
    public void CannotBoard(UnitSlot mover, MapPoint target) => Blocked(mover, target, "No friendly transport with room to board.");
    public void Exhausted(UnitSlot mover, MapPoint target) => Blocked(mover, target, "Not enough movement left this turn.");
    public void Sound(LandEntrySound sound) { }
    public void Sound(CaravanSound sound) =>
        Current.World.NetworkDecisions?.TradeSound(sound);
    public void Sound(MovementLossSound sound) => Current.World.NetworkMovement?.LossSound(sound);
    public void PrepareEntry(LandEntryAnimation animation) => Publish();
    public void AnimateEntry(LandEntryAnimation animation) => Publish();
    public void Slide(MovementSlide movement)
    {
        Publish();
        Movement?.Invoke(movement);
    }
    public void Enter(ExpulsionEntry entry)
    {
        if (Current.World.NetworkMovement != null && entry.Actor == viewer())
        { Slide(new(entry.Mover, entry.Origin, entry.Destination, entry.Direction)); }
        else
        { Publish(); }
    }

    public void NotOnMap(int recipient, UnitTarget unit) => Tell(recipient, MovementText.Read(Current, MovementTextKind.NotOnMap, "This unit is not currently on the map."));
    public void TooManyCities() => Tell(viewer(), MovementText.Read(Current, MovementTextKind.TooManyCities, "No free city capacity remains. The new city could not be created."));
    public void ZoneTutorial(int recipient) => Tell(recipient, TutorialText.Read(Current, TutorialTextKind.ZoneOfControl,
        "An enemy zone of control blocks this move. Choose another route."));
    public void AlliedRepair(AlliedRepairNotice notice) => Tell(notice.Recipient,
        MovementText.Read(Current, MovementTextKind.AlliedRepair, $"Your {notice.UnitName} stopped for allied repairs with the {notice.CivilizationName}.", new(Unit: notice.UnitName, Name: notice.CivilizationName)));
    public void NoLandfall(UnitSlot ship, string name) => Tell(Current.World.Entities.Units.At(ship).Owner.Value,
        MovementText.Read(Current, MovementTextKind.NoLandfall, $"The troops aboard {name} have insufficient movement left to make landfall.", new(Unit: name)));
    public void CannotOccupy(OccupationDenied notice) => Tell(notice.Recipient, MovementText.Read(Current, MovementTextKind.CannotOccupy, $"Your {notice.UnitName} cannot occupy this foreign city.", new(Unit: notice.UnitName)));
    public void Landing(MovementLandingNotice notice) => Tell(notice.Recipient,
        MovementText.Read(Current, MovementTextKind.Landing, $"Troops from the {OutcomeText.Plural(Current, notice.MoverCivilization)} are landing near {notice.CityName}.", new(Name: OutcomeText.Plural(Current, notice.MoverCivilization), City: notice.CityName)));
    public void Lost(MovementLossNotice notice) => Tell(notice.Viewer, notice.Sinking
        ? MovementText.Read(Current, MovementTextKind.Sinking, $"Your {notice.Name} was lost at sea.", new(Name: notice.Name)) : MovementText.Read(Current, MovementTextKind.FuelLoss, $"Your {notice.Name} ran out of fuel and was lost.", new(Name: notice.Name)));
    public void Notice(ForeignUnitNotice notice) => Tell(notice.Recipient, notice.Kind switch
    {
        ForeignUnitNoticeKind.RequiresAmphibious => MovementText.Read(Current, MovementTextKind.ForeignRequiresAmphibious, $"Your {notice.UnitName} needs amphibious attack capability to attack from the sea.", new(Unit: notice.UnitName)),
        ForeignUnitNoticeKind.NoncombatUnit => MovementText.Read(Current, MovementTextKind.ForeignNoncombatUnit, $"Your {notice.UnitName} cannot attack another unit.", new(Unit: notice.UnitName)),
        ForeignUnitNoticeKind.RequiresFighter => MovementText.Read(Current, MovementTextKind.ForeignRequiresFighter, $"Your {notice.UnitName} cannot make this attack. A fighter is required.", new(Unit: notice.UnitName)),
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    });
    public void Notice(ExpulsionNotice notice) => Tell(notice.Recipient, ExpulsionText(Current, notice.Kind,
        notice.Offer.VictimAdjective, notice.Offer.TargetName, notice.Offer.ActorPlural, notice.CityName));

    internal static string ExpulsionText(OperationContext context, ExpulsionNoticeKind kind, string adjective,
        string unit, string actor, string city)
    {
        string place = string.IsNullOrWhiteSpace(city) ? "an undisclosed location" : city;
        return kind switch
        {
            ExpulsionNoticeKind.CannotExpel => MovementText.Read(context, MovementTextKind.ExpulsionCannotExpel, $"The {adjective} {unit} cannot be expelled.", new(Adjective: adjective, Unit: unit)),
            ExpulsionNoticeKind.VictimReturned => MovementText.Read(context, MovementTextKind.ExpulsionVictimReturned, $"The {actor} expelled the {adjective} {unit} to {place}.", new(Name: actor, Adjective: adjective, Unit: unit, City: place)),
            ExpulsionNoticeKind.AlliedReturn => MovementText.Read(context, MovementTextKind.ExpulsionAlliedReturn, $"The allied {adjective} {unit} returned to {place}.", new(Adjective: adjective, Unit: unit, City: place)),
            ExpulsionNoticeKind.Expelled => MovementText.Read(context, MovementTextKind.ExpulsionExpelled, $"The {adjective} {unit} was expelled to {place}.", new(Adjective: adjective, Unit: unit, City: place)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
}
