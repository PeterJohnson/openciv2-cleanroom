using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum AdvisorKind { CityStatus, Attitudes, TopCities, Military, MilitaryLosses, Trade, Science, Wonders, Demographics, Casualties }
public enum CityAttitude { Ordinary, Content, Unhappy }
public enum MilitaryAbility
{
    AirToAir, Air, SeeTwo, IgnoreZonesOfControl, IgnoreWalls, Amphibious, CarryMissiles,
    CarryAircraft, Paradrop, Alpine, AntiHorseDefense, AntiAirDefense, CoastBound,
    FundamentalismFreeSupport, SubmarineCharacteristics
}
public sealed record AdvisorHeading(CivilizationSlot Actor, string Civilization, string RulerTitle,
    string Ruler, string Government, int Year)
{
    /// <summary>Prepared P04 date text; absent for legacy reports or unavailable date labels.</summary>
    public string? DateText { get; init; }
}
/// <summary>P07 owned report facts. Explicit preparation may calculate gameplay; reading,
/// sorting or rendering this immutable model never does.</summary>
public abstract record AdvisorReport(AdvisorHeading Heading)
{
    public abstract AdvisorKind Kind { get; }
}
public sealed record CityStatusRow(CityTarget City, string Name, int Food, int Shields, int Trade,
    int Production, string ProductionName, int ShieldStock, int ShieldCost);
public sealed record CityStatusReport(AdvisorHeading Heading, OwnedList<CityStatusRow> Cities) : AdvisorReport(Heading)
{ public override AdvisorKind Kind => AdvisorKind.CityStatus; }
public sealed record CityAttitudeRow(CityTarget City, CivilizationSlot Owner, string Name, int Size,
    CityAttitude Attitude, int Happy, int Ordinary, int Unhappy, OwnedList<int> Specialists);
public sealed record CityAttitudesReport(AdvisorHeading Heading, OwnedList<CityAttitudeRow> Cities) : AdvisorReport(Heading)
{ public override AdvisorKind Kind => AdvisorKind.Attitudes; }
public sealed record TopCityNames(string Civilization, OwnedList<string> Wonders);
public sealed record TopCityRow(CityAttitudeRow City, int Score, OwnedList<int> Wonders)
{
    /// <summary>Prepared public names in the same order as Wonders; absent in legacy reports.</summary>
    public TopCityNames? Names { get; init; }
}
public sealed record TopCitiesReport(AdvisorHeading Heading, OwnedList<TopCityRow> Cities) : AdvisorReport(Heading)
{ public override AdvisorKind Kind => AdvisorKind.TopCities; }
public sealed record MilitaryUnitRow(int Type, string Name, int Attack, int Defense, int Movement,
    int HitPoints, int Firepower, int Capacity, OwnedList<MilitaryAbility> Abilities, int Owned, int InProduction);
public sealed record MilitaryReport(AdvisorHeading Heading, OwnedList<MilitaryUnitRow> Units) : AdvisorReport(Heading)
{ public override AdvisorKind Kind => AdvisorKind.Military; }
public sealed record CivilizationLoss(CivilizationSlot Civilization, string Name, int Count);
public sealed record MilitaryLossRow(int Type, string Name, OwnedList<CivilizationLoss> Losses);
public sealed record MilitaryLossReport(AdvisorHeading Heading, OwnedList<MilitaryLossRow> Units) : AdvisorReport(Heading)
{ public override AdvisorKind Kind => AdvisorKind.MilitaryLosses; }
public sealed record TradeCityRow(CityTarget City, string Name, bool Disorder, int? Tax, int? Science);
public sealed record TradeBuildingRow(int Building, string Name, int Count, int Upkeep);
public sealed record TradeAdvisorReport(AdvisorHeading Heading, OwnedList<TradeCityRow> Cities,
    OwnedList<TradeBuildingRow> Buildings, int Tax, int Science, int Upkeep, int ResearchTurns) : AdvisorReport(Heading)
{ public override AdvisorKind Kind => AdvisorKind.Trade; }
public sealed record ScienceAdvanceRow(int Advance, string Name, int Category, int Epoch, bool FirstDiscoverer);
public sealed record ScienceAdvisorReport(AdvisorHeading Heading, int? Research, string? ResearchName,
    int Cost, int Progress, int Science, int? ResearchTurns, OwnedList<ScienceAdvanceRow> Advances) : AdvisorReport(Heading)
{ public override AdvisorKind Kind => AdvisorKind.Science; }
public sealed record WonderReportRow(int Wonder, int Era, string Name, bool Destroyed, CitySlot? Location,
    string? CityName, CivilizationSlot Owner, string OwnerAdjective);
public sealed record WondersReport(AdvisorHeading Heading, OwnedList<WonderReportRow> Wonders) : AdvisorReport(Heading)
{
    public override AdvisorKind Kind => AdvisorKind.Wonders;
    public OwnedList<string> EraTitles { get; init; } = OwnedList<string>.Empty;
}
public sealed record PreparedAdvisorReport(LiveObservation Observation, AdvisorReport Report);

public enum DemographicMetric
{
    Approval, Population, GrossNationalProduct, Manufacturing, Land, Literacy, Disease,
    Pollution, LifeExpectancy, FamilySize, MilitaryService, AnnualIncome, Productivity
}
public sealed record DemographicLeader(CivilizationSlot Civilization, string Name, int Value);
/// <summary>P07 §12 numerical units: population is in ten-thousands, land in thousands,
/// pollution in tens, and FamilySize Value is in tenths (its leader value is whole units).
/// Leader is absent when undisclosed or when the actor leads; rank remains public.</summary>
public sealed record DemographicRow(DemographicMetric Metric, int Value, int Rank, DemographicLeader? Leader);
public sealed record DemographicsReport(AdvisorHeading Heading, OwnedList<DemographicRow> Rows) : AdvisorReport(Heading)
{ public override AdvisorKind Kind => AdvisorKind.Demographics; }

/// <summary>Owned combat-history entry, captured independently of the mutable ring slot.</summary>
public sealed record CasualtyRow(int Record, int Type, string Name, int Year, string? DateText,
    MapPoint Position, int OpponentColor, string OpponentName);
public sealed record CasualtyReport(AdvisorHeading Heading, OwnedList<CasualtyRow> Records) : AdvisorReport(Heading)
{ public override AdvisorKind Kind => AdvisorKind.Casualties; }
