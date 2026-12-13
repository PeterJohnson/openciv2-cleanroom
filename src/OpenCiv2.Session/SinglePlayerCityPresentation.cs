using System.Globalization;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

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
    private void Tell(int recipient, string text, CityNoticeTextKind kind, CityNoticeTextValues? values = null, CityTarget? target = null, int? item = null, MapPoint? site = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        string message = Current.CityNoticeText is { } authored ? authored(kind, values ?? new()) : text;
        var notify = Current.Notify ?? throw new InvalidOperationException("City presentation requires a scoped notice publisher");
        if (Current.NoticeSource is { } source && (target is not null || item is not null))
        {
            bool review = kind is CityNoticeTextKind.ImprovementBuilt or CityNoticeTextKind.UnitBuilt or
                CityNoticeTextKind.ProductionUpgraded or CityNoticeTextKind.InvalidBuild or CityNoticeTextKind.BadSpace;
            string facts = "";
            if (target is { } city && World.Entities.Cities.Live(city.Slot))
            {
                ref var record = ref World.Entities.Cities.At(city.Slot);
                if (record.Token == city.Token && record.Owner.Value == recipient)
                { facts = $"At report · Size {record.Size} · Food stored {record.FoodBox}" + (review ? "" : $" · Shields stored {record.ShieldBox}"); }
            }
            source.Publish(notify, new((byte)recipient), message, World.Globals.MessageOptions.ZoomToCity ? null : target, new(item, facts, review)
            {
                ExplainDisorder = kind is CityNoticeTextKind.Disorder or CityNoticeTextKind.Revolt &&
                    target is { } affected && World.Multiplayer.LocalHuman == recipient && !World.Multiplayer.Saved.AutoplayActive &&
                    (World.Globals.GameOptions.Tutorial || World.Globals.Difficulty < Difficulty.King &&
                        World.Entities.Cities.At(affected.Slot).Flags.SecondDisorderTurn)
            }, site);
        }
        else
        { notify(new((byte)recipient), message); }
    }
    private void CityNotice(CitySlot city, string text, CityNoticeTextKind kind, CityNoticeTextValues? values = null, int? item = null, MapPoint? site = null)
    {
        ref readonly var value = ref World.Entities.Cities.At(city);
        CityNotice(new CityTarget(city, value.Token), value.Owner.Value, value.Name, text, kind, values, item, site);
    }
    private void CityNotice(CityTarget target, int owner, string name, string text, CityNoticeTextKind kind, CityNoticeTextValues? values = null, int? item = null, MapPoint? site = null)
    {
        if (!World.Multiplayer.Saved.AutoplayActive)
        { Tell(owner, $"{name}: {text}", kind, (values ?? new()) with { City = name }, target, item, site); }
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
        FamineCause.Population when World.Calculation.FoodOut < 1 => "Food shortages cost one population.",
        FamineCause.Population => "Food shortages threaten the population.",
        FamineCause.FoodRoute => $"Food shortages affect the food route to {detail}.",
        _ => throw new ArgumentOutOfRangeException(nameof(cause))
    }, cause switch
    {
        FamineCause.SettlerSupport => CityNoticeTextKind.FamineSupport,
        FamineCause.Population => CityNoticeTextKind.FaminePopulation,
        FamineCause.FoodRoute => CityNoticeTextKind.FamineRoute,
        _ => throw new ArgumentOutOfRangeException(nameof(cause))
    }, new(Detail: detail));
    public void GrowthHalted(CitySlot city, int facility) => CityNotice(city, $"Growth requires {Improvement(facility)}.", CityNoticeTextKind.GrowthHalted, new(Item: Improvement(facility)));
    public void FoodShortage(CitySlot city) => CityNotice(city, "Food consumption exceeds production.", CityNoticeTextKind.FoodShortage);
    public void Upgraded(CitySlot city, UnitType oldType, UnitType newType) =>
        CityNotice(city, $"Production has changed from {UnitName(oldType)} to {UnitName(newType)}.",
            CityNoticeTextKind.ProductionUpgraded, new(Item: UnitName(newType), Previous: UnitName(oldType)), newType.Value);
    // The producing city may already have disappeared when a final settler is announced.
    public void Built(UnitCompletionNotice notice) => CityNotice(notice.City, notice.Owner, notice.CityName, $"Completed {UnitName(notice.Type)}.", CityNoticeTextKind.UnitBuilt, new(Item: UnitName(notice.Type)), notice.Type.Value);
    public void InvalidBuild(CitySlot city, int improvement, string name) => CityNotice(city, $"Cannot build {RuleText.Display(name)}: it has already been built.", CityNoticeTextKind.InvalidBuild, new(Item: RuleText.Display(name)), -improvement);
    public void BadSpace(CitySlot city, int improvement, string name) => CityNotice(city, $"Cannot add {RuleText.Display(name)} to the spaceship.", CityNoticeTextKind.BadSpace, new(Item: RuleText.Display(name)), -improvement);
    public void Manhattan(CitySlot city, int recipient) => Tell(recipient,
        $"{Improvement(BuildingIds.Capitalization + 1 + WonderIds.Manhattan)} is complete. Nuclear weapons can now be built.",
        CityNoticeTextKind.Manhattan, new(Item: Improvement(BuildingIds.Capitalization + 1 + WonderIds.Manhattan)));
    public void Built(ImprovementCompletionNotice notice)
    {
        if (notice.ForcedCityNotice)
        { CityNotice(notice.City, notice.Owner, notice.CityName, $"Completed {RuleText.Display(notice.ItemName)}.", CityNoticeTextKind.ImprovementBuilt, new(Item: RuleText.Display(notice.ItemName)), -notice.Improvement); }
        else
        {
            Tell(viewer(), $"The {notice.Adjective} civilization completed {RuleText.Display(notice.ItemName)} in {notice.CityName}.",
            CityNoticeTextKind.WonderBuilt, new(City: notice.CityName, Item: RuleText.Display(notice.ItemName), Adjective: notice.Adjective), item: -notice.Improvement);
        }
    }
    public void AlmostWonder(AlmostWonderNotice notice) => Tell(viewer(),
        $"The {OutcomeText.Adjective(Current, notice.Owner)} civilization is nearing completion of {Improvement(BuildingIds.Capitalization + 1 + notice.Wonder)}.",
        CityNoticeTextKind.AlmostWonder, new(Item: Improvement(BuildingIds.Capitalization + 1 + notice.Wonder), Adjective: OutcomeText.Adjective(Current, notice.Owner)), item: -(39 + notice.Wonder));
    public void CapitalMoved(CitySlot city, int owner, string name, string adjective) =>
        Tell(viewer(), $"The {adjective} civilization has moved its capital to {name}.", CityNoticeTextKind.CapitalMoved, new(City: name, Adjective: adjective));
    public void WonderMovie(int wonder) => wonderMovie(wonder);
    public void Astronauts() => Tell(viewer(), "The space program has revealed the locations of all cities.", CityNoticeTextKind.Astronauts);
    public void SupportShortage(CitySlot city, UnitTarget selected, UnitType type) =>
        CityNotice(city, $"Production cannot support {UnitName(type)}; a unit must be disbanded.", CityNoticeTextKind.SupportShortage, new(Item: UnitName(type)), type.Value);
    public void UnitRemoved(CitySlot city, UnitTarget selected, bool shortage) => Publish();
    public void MoodNotice(CityMoodNotice notice) => CityNotice(new CityTarget(notice.City, World.Entities.Cities.At(notice.City).Token), notice.Owner, World.Entities.Cities.At(notice.City).Name, notice.Kind switch
    {
        CityMoodNoticeKind.Disorder => "Civil disorder has stopped production and tax collection.",
        CityMoodNoticeKind.Restored => "Order has been restored.",
        CityMoodNoticeKind.Revolt => $"Continued disorder has brought down the {RuleText.Display(Current.Process.Rules.Definitions.Governments[(int)notice.Government].Identity.Name)} government.",
        CityMoodNoticeKind.Celebration => "The citizens are celebrating their ruler.",
        CityMoodNoticeKind.CelebrationEnded => "The celebration has ended.",
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    }, notice.Kind switch
    {
        CityMoodNoticeKind.Disorder => CityNoticeTextKind.Disorder,
        CityMoodNoticeKind.Restored => CityNoticeTextKind.Restored,
        CityMoodNoticeKind.Revolt => CityNoticeTextKind.Revolt,
        CityMoodNoticeKind.Celebration => CityNoticeTextKind.Celebration,
        CityMoodNoticeKind.CelebrationEnded => CityNoticeTextKind.CelebrationEnded,
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    }, new(Government: notice.Kind == CityMoodNoticeKind.Revolt
        ? RuleText.Display(Current.Process.Rules.Definitions.Governments[(int)notice.Government].Identity.Name) : null));
    public void Notice(CityPollutionNotice notice) => CityNotice(notice.City, notice.Kind switch
    {
        CityPollutionNoticeKind.Pollution => "Pollution has appeared nearby.",
        CityPollutionNoticeKind.Meltdown => "The nuclear power plant has suffered a meltdown.",
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    }, notice.Kind switch
    {
        CityPollutionNoticeKind.Pollution => CityNoticeTextKind.Pollution,
        CityPollutionNoticeKind.Meltdown => CityNoticeTextKind.Meltdown,
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    }, item: notice.Kind == CityPollutionNoticeKind.Meltdown ? -BuildingIds.NuclearPlant : null, site: notice.Site);
    public void InHock(ImprovementLostNotice notice) => CityNotice(new CityTarget(notice.City, World.Entities.Cities.At(notice.City).Token), notice.Owner, World.Entities.Cities.At(notice.City).Name,
        $"Unable to pay upkeep for {RuleText.Display(notice.Name)}. It was sold for {notice.Credit} gold.",
        CityNoticeTextKind.InHock, new(Item: RuleText.Display(notice.Name), Gold: notice.Credit.ToString(CultureInfo.InvariantCulture)), -notice.Building);
    public void WorkerOverflow(CitySlot city) => CityNotice(city, "Some citizens could not be assigned to worked tiles or specialist roles.", CityNoticeTextKind.WorkerOverflow);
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
        $"No more {GameplayNames.SpaceshipParts[part]} parts can be added to this spaceship.", CityNoticeTextKind.NoFurtherParts, new(Item: GameplayNames.SpaceshipParts[part]));
    public void Launched(SpaceshipLaunchNotice notice) => Tell(viewer(),
        $"The {notice.Plural} have launched their spaceship. Expected arrival: {OutcomeText.Date(World, notice.ArrivalYear)}.",
        CityNoticeTextKind.Launched, new(Plural: notice.Plural, ArrivalYear: notice.ArrivalYear, Monthly: World.Globals.Status.Scenario && World.Scenario.YearIncrement < 0));
    public void ShowShip(int civilization) => showShip(civilization);
}
