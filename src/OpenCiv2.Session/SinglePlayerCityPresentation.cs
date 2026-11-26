using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>C04–C06/C08/W05/V07 city-turn information through private Session notices.
/// Ordinary city information belongs to the owner; explicit wonder/space announcements
/// belong to the local viewer. Core owns preferences and all gameplay decisions.
/// The supplied view callbacks must not perform gameplay or replace retained choices.</summary>
public sealed class SinglePlayerCityPresentation(Func<OperationContext> current, Func<int> viewer,
    SinglePlayerResearchPresentation research, Func<bool> windowShown,
    Action<CityTarget, bool> cityCompleted, Action<int> showShip, Action<int> wonderMovie) :
    ICityFoodEffects, ICityUnitProductionEffects, ICityProductionEffects,
    ISpaceshipConstructionEffects, ICityRetirementEffects, ICityMoodEffects, ICityPollutionEffects
{
    private OperationContext Current => current();
    private GameState World => Current.World;
    public bool WindowShown => windowShown();
    public SinglePlayerCityTurnEffects Effects => new(this, this, this, this, this, this, this,
        InHock, research, research, WorkerOverflow, Completed);
    public void Publish() => Current.Publish();
    public void RedrawCity(CitySlot city) => Publish();
    public void Redraw(MapPoint point) => Publish();
    public void RedrawMaps() => Publish();
    public void DrawProduction(CitySlot city) => Publish();
    public void DrawImprovements(CitySlot city) => Publish();
    public void CompletionSound(CitySlot city, int improvement) { }
    public void AnimateNuclear(MapPoint point) { }
    private void Tell(int recipient, string text)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        (Current.Notify ?? throw new InvalidOperationException("City presentation requires a scoped notice publisher"))(
            new((byte)recipient), text);
    }
    private void CityNotice(CitySlot city, string text)
    {
        ref readonly var value = ref World.Entities.Cities.At(city);
        CityNotice(value.Owner.Value, value.Name, text);
    }
    private void CityNotice(int owner, string name, string text)
    {
        if (!World.Multiplayer.Saved.AutoplayActive)
        { Tell(owner, $"{name}: {text}"); }
    }
    private string UnitName(UnitType type) => RuleText.Display(Current.Process.Rules.Definitions.Units[type.Value].Identity.Name);
    private string Improvement(int item) => RuleText.Display(Current.Process.Rules.Definitions.Improvements[item].Identity.Name);
    private void Focus(MapPoint point) => new SinglePlayerEmissaryPresentation(current).EnsureVisible(point, viewer());
    public void CenterPrimary(MapPoint point) => Focus(point);
    // W05 supplies the city owner; it already gates this focus against the local viewer's revelation.
    public void EnsureVisible(MapPoint point, int owner) => Focus(point);

    public void Famine(CitySlot city, FamineCause cause, string? detail) => CityNotice(city, cause switch
    {
        FamineCause.SettlerSupport => $"Food shortages threaten support for {detail}.",
        FamineCause.Population => "Food shortages threaten the population.",
        FamineCause.FoodRoute => $"Food shortages affect the food route to {detail}.",
        _ => throw new ArgumentOutOfRangeException(nameof(cause))
    });
    public void GrowthHalted(CitySlot city, int facility) => CityNotice(city, $"Growth requires {Improvement(facility)}.");
    public void FoodShortage(CitySlot city) => CityNotice(city, "Food consumption exceeds production.");
    public void Upgraded(CitySlot city, UnitType oldType, UnitType newType) =>
        CityNotice(city, $"Production has changed from {UnitName(oldType)} to {UnitName(newType)}.");
    // The producing city may already have disappeared when a final settler is announced.
    public void Built(UnitCompletionNotice notice) => CityNotice(notice.Owner, notice.CityName, $"Completed {UnitName(notice.Type)}.");
    public void InvalidBuild(CitySlot city, int improvement, string name) => CityNotice(city, $"Cannot build {RuleText.Display(name)}: it has already been built.");
    public void BadSpace(CitySlot city, int improvement, string name) => CityNotice(city, $"Cannot add {RuleText.Display(name)} to the spaceship.");
    public void Manhattan(CitySlot city, int recipient) => Tell(recipient,
        $"{Improvement(BuildingIds.Capitalization + 1 + WonderIds.Manhattan)} is complete. Nuclear weapons can now be built.");
    public void Built(ImprovementCompletionNotice notice)
    {
        if (notice.ForcedCityNotice)
        { CityNotice(notice.Owner, notice.CityName, $"Completed {RuleText.Display(notice.ItemName)}."); }
        else
        { Tell(viewer(), $"The {notice.Adjective} civilization completed {RuleText.Display(notice.ItemName)} in {notice.CityName}."); }
    }
    public void AlmostWonder(AlmostWonderNotice notice) => Tell(viewer(),
        $"The {OutcomeText.Adjective(Current, notice.Owner)} civilization is nearing completion of {Improvement(BuildingIds.Capitalization + 1 + notice.Wonder)}.");
    public void CapitalMoved(CitySlot city, int owner, string name, string adjective) =>
        Tell(viewer(), $"The {adjective} civilization has moved its capital to {name}.");
    public void WonderMovie(int wonder) => wonderMovie(wonder);
    public void Astronauts() => Tell(viewer(), "The space program has revealed the locations of all cities.");
    public void SupportShortage(CitySlot city, UnitTarget selected, UnitType type) =>
        CityNotice(city, $"Production cannot support {UnitName(type)}; a unit must be disbanded.");
    public void UnitRemoved(CitySlot city, UnitTarget selected, bool shortage) => Publish();
    public void MoodNotice(CityMoodNotice notice) => CityNotice(notice.Owner, World.Entities.Cities.At(notice.City).Name, notice.Kind switch
    {
        CityMoodNoticeKind.Disorder => "Civil disorder has stopped production and tax collection.",
        CityMoodNoticeKind.Restored => "Order has been restored.",
        CityMoodNoticeKind.Revolt => $"Continued disorder has brought down the {RuleText.Display(Current.Process.Rules.Definitions.Governments[(int)notice.Government].Identity.Name)} government.",
        CityMoodNoticeKind.Celebration => "The citizens are celebrating their ruler.",
        CityMoodNoticeKind.CelebrationEnded => "The celebration has ended.",
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    });
    public void Notice(CityPollutionNotice notice) => CityNotice(notice.City, notice.Kind switch
    {
        CityPollutionNoticeKind.Pollution => "Pollution has appeared nearby.",
        CityPollutionNoticeKind.Meltdown => "The nuclear power plant has suffered a meltdown.",
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    });
    public void InHock(ImprovementLostNotice notice) => CityNotice(notice.Owner, World.Entities.Cities.At(notice.City).Name,
        $"Unable to pay upkeep for {RuleText.Display(notice.Name)}. It was sold for {notice.Credit} gold.");
    public void WorkerOverflow(CitySlot city) => CityNotice(city, "Some citizens could not be assigned to worked tiles or specialist roles.");
    public void Completed(CityTarget city, bool zoom)
    {
        if (World.Entities.Cities.Live(city.Slot) && World.Entities.Cities.At(city.Slot).Token == city.Token
            && World.Entities.Cities.At(city.Slot).Owner.Value == viewer())
        { cityCompleted(city, zoom); }
        else
        { Publish(); }
    }
    public int ChoosePart(SpaceshipPartChoice choice) => throw new InvalidOperationException("Spaceship assembly requires its retained choice");
    public void NoFurther(int civilization, int part) => Tell(civilization,
        $"No more {GameplayNames.SpaceshipParts[part]} parts can be added to this spaceship.");
    public void Launched(SpaceshipLaunchNotice notice) => Tell(viewer(),
        $"The {notice.Plural} have launched their spaceship. Expected arrival: {OutcomeText.Date(World, notice.ArrivalYear)}.");
    public void ShowShip(int civilization) => showShip(civilization);
}
