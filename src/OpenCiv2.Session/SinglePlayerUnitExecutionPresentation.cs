using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>W04/C01/W06/F04 informational and view effects for local unit execution.
/// The host owns input focus and the open city view. Required naming, ransom and city
/// visits remain retained decisions; input flushing never discards admitted commands.</summary>
public sealed class SinglePlayerUnitExecutionPresentation(Func<OperationContext> current, Func<int> viewer,
    Func<CitySlot?> selectedCity, Action focusInput, Action<CitySlot> closeCity) :
    ITerrainWorkEffects, ICityFoundingEffects, IBarbarianOrderEffects, IBarbarianRansomEffects,
    ISettlerPopulationEffects, IHumanMovementPhaseEffects, IUnitPlayerOrderEffects, IDisbandEffects, IPlayerAirliftEffects
{
    private OperationContext Current => current();
    public SinglePlayerUnitExecutionEffects Effects => new(this, this, this, this, this, this, Publish, ShowGuide);
    private void ShowGuide(UnitHint hint)
    {
        var (heading, message) = hint.Kind switch
        {
            UnitHintKind.BuildCity => ("Choosing a site", "This area has good prospects for a city. Check the surrounding food and production, then use Build City to settle here."),
            UnitHintKind.Expansion => ("Growing your empire", "Consider founding another city. Look for food, production and room to expand."),
            UnitHintKind.Mining => ("Mining", $"Build a mine on these hills to improve production when {hint.City} works this tile."),
            UnitHintKind.Irrigation => ("Irrigation", $"There’s water nearby. Irrigate this land to raise the food supply for {hint.City}."),
            UnitHintKind.Road => ("Roads", $"Roads speed up movement near {hint.City}. Choose Build Road to begin work."),
            UnitHintKind.Damage => ("Recovering strength", "This unit is damaged. Rest it for a turn to recover hit points. A friendly city can help it recover faster."),
            _ => throw new ArgumentOutOfRangeException(nameof(hint))
        };
        new TutorialGuide(heading, new(EncyclopediaSubjectKind.Unit, hint.Type.Value),
            hint.Kind is UnitHintKind.Damage or UnitHintKind.Expansion ? null : hint.Point).Publish(Current, hint.Owner, message);
    }
    public CitySlot? CityToRefresh => selectedCity();
    public CitySlot? DisplayedCity => selectedCity();
    public void RefreshHome(CitySlot? city) => Publish();
    public void RedrawArea(MapPoint point, int observer) => Publish();
    public void RedrawMaps(int observer) => Publish();
    public void Publish() => Current.Publish();
    public void Redraw(MapPoint point) => Publish();
    public void Redraw(MapPoint point, int radius) => Publish();
    void ICityFoundingEffects.Redraw(MapPoint point, int observer) => Publish();
    public void RedrawStatus() => Publish();
    public void RefreshStatus() => Publish();
    public void UnitChanged(UnitSlot unit) => Publish();
    public void CityUnitChanged(UnitSlot unit) => Publish();
    public void CityChanged(CitySlot city) => Publish();
    public void RefreshCity(CitySlot city) => Publish();
    public void StopBlinking() => Publish();
    public void BuildSound() { }
    public void FocusInput() => focusInput();
    public void EndOfTurn(bool moveUnits) => Publish();
    public void CloseCity(CitySlot city) => closeCity(city);
    public void FlushInput() { }
    private void Focus(MapPoint point, int observer) => new SinglePlayerEmissaryPresentation(current).EnsureVisible(point, observer);
    // Founding and barbarian landing pass the unit owner, not the viewing player.
    void ICityFoundingEffects.EnsureVisible(MapPoint point, int owner) => Focus(point, viewer());
    void IBarbarianOrderEffects.EnsureVisible(MapPoint point, int owner) => Focus(point, viewer());
    // A ransom addresses its human victim even when another participant initiated the command.
    void IBarbarianRansomEffects.EnsureVisible(MapPoint point, int observer) => Focus(point, observer);
    private void Tell(int recipient, string text)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        (Current.Notify ?? throw new InvalidOperationException("Unit execution requires a scoped notice publisher"))(
            new((byte)recipient), text);
    }
    private string UnitName(int type) => RuleText.Display(Current.Process.Rules.Definitions.Units[type].Identity.Name);
    public void Notice(AirliftNotice notice) => Tell(Current.World.Entities.Units.At(notice.Unit).Owner.Value, notice.Kind switch
    {
        AirliftNoticeKind.Ship => UnitActionText.Read(Current, UnitActionTextKind.AirliftShip, "Ships cannot be airlifted."),
        AirliftNoticeKind.Aircraft => UnitActionText.Read(Current, UnitActionTextKind.AirliftAircraft, "Aircraft cannot be airlifted."),
        AirliftNoticeKind.NoAirport => UnitActionText.Read(Current, UnitActionTextKind.AirliftNoAirport, "This unit must be in a city with an airport to airlift."),
        AirliftNoticeKind.AlreadyUsed => UnitActionText.Read(Current, UnitActionTextKind.AirliftAlreadyUsed, $"The airport at {notice.Name} has already been used this turn.", new(Name: notice.Name)),
        AirliftNoticeKind.NoDestinations => UnitActionText.Read(Current, UnitActionTextKind.AirliftNoDestinations, "No other owned city has an airport."),
        AirliftNoticeKind.ShotDown => UnitActionText.Read(Current, UnitActionTextKind.AirliftShotDown, $"{notice.Name} fighters shot down the airlift.", new(Name: notice.Name)),
        AirliftNoticeKind.Arrived => UnitActionText.Read(Current, UnitActionTextKind.AirliftArrived, $"The airlift from {notice.Name} arrived at {notice.Destination}.", new(Name: notice.Name, Destination: notice.Destination)),
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    });
    public void Notice(UnitSlot unit, UnitOrder job, RuleRejection problem)
    {
        ref var actor = ref Current.World.Entities.Units.At(unit);
        string reason = RuleRejectionPresentation.Describe(problem, Current.Process.Rules.Definitions, Current.UnitActionText);
        string action = job switch
        {
            UnitOrder.Fortress => UnitActionText.Read(Current, UnitActionTextKind.WorkActionFortress, "build a fortress"),
            UnitOrder.Road => UnitActionText.Read(Current, UnitActionTextKind.WorkActionRoad, "build a road or railroad"),
            UnitOrder.Irrigate => UnitActionText.Read(Current, UnitActionTextKind.WorkActionIrrigate, "irrigate"),
            UnitOrder.Mine => UnitActionText.Read(Current, UnitActionTextKind.WorkActionMine, "mine"),
            UnitOrder.Transform => UnitActionText.Read(Current, UnitActionTextKind.WorkActionTransform, "transform terrain"),
            UnitOrder.Clean => UnitActionText.Read(Current, UnitActionTextKind.WorkActionClean, "clean pollution"),
            UnitOrder.Airbase => UnitActionText.Read(Current, UnitActionTextKind.WorkActionAirbase, "build an airbase"),
            _ => UnitActionText.Read(Current, UnitActionTextKind.WorkActionOther, "perform this terrain work")
        };
        Tell(actor.Owner.Value, UnitActionText.Read(Current, UnitActionTextKind.WorkRejected, $"{UnitName(actor.Type.Value)} cannot {action}. {reason}", new(Unit: UnitName(actor.Type.Value), Action: action, Reason: reason)));
    }
    public void Rejected(FoundingProblem problem) => Tell(problem.Owner, problem.Reason switch
    {
        FoundingRejection.RequiresSettler => UnitActionText.Read(Current, UnitActionTextKind.FoundingRequiresSettler, "Only settler-role units can found or join a city."),
        FoundingRejection.Ocean => UnitActionText.Read(Current, UnitActionTextKind.FoundingOcean, "A city cannot be founded on the ocean."),
        FoundingRejection.AdjacentCity => UnitActionText.Read(Current, UnitActionTextKind.FoundingAdjacentCity, "A city cannot be founded next to another city."),
        FoundingRejection.PopulationLimit => UnitActionText.Read(Current, UnitActionTextKind.FoundingPopulationLimit, $"This city has reached the population limit of {problem.Limit} for joining settlers.", new(Number: UnitActionText.Number(problem.Limit))),
        _ => throw new ArgumentOutOfRangeException(nameof(problem))
    });
    public void Founded(FoundedCity city) => Tell(city.Owner, UnitActionText.Read(Current, UnitActionTextKind.Founded, $"Founded {city.Name} in year {city.Year}.", new(City: city.Name, Year: UnitActionText.Number(city.Year))));
    public void FirstProduction(int owner, CitySlot city) =>
        new TutorialGuide("City production", new(EncyclopediaSubjectKind.Improvement, BuildingIds.Granary)).Publish(Current, owner,
        UnitActionText.Read(Current, UnitActionTextKind.FirstProduction, $"Choose what to produce in {Current.World.Entities.Cities.At(city).Name} using the city window.", new(City: Current.World.Entities.Cities.At(city).Name)));
    public void Landing(BarbarianLandingNotice notice) => SiteNoticeLink.Publish(Current, notice.Observer, notice.Position,
        UnitActionText.Read(Current, UnitActionTextKind.BarbarianLanding, $"Barbarians are landing near {notice.CityName} at ({notice.Position.X}, {notice.Position.Y}).", new(City: notice.CityName, X: UnitActionText.Number(notice.Position.X), Y: UnitActionText.Number(notice.Position.Y))));
}
