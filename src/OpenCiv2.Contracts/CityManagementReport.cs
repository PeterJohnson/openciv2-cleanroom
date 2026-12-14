using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public sealed record CityResourceInfo(int Food, int FoodRequired, int FoodCapacity, int FoodIn, int FoodOut,
    int Shields, int ShieldSupport, int ShieldWaste, int Trade, int Corruption, int Luxury, int Science, int Tax,
    int Pollution);
public sealed record CityCitizenInfo(int Happy, int Unhappy, int ExcessUnhappy, OwnedList<int> Specialists);
public sealed record CityTileInfo(int Index, MapPoint Position, bool Worked, bool Available,
    int? Food, int? Shields, int? Trade);
public sealed record CityFacilityInfo(int Item, string Name, int Upkeep, bool Expired);
public sealed record CityProductionInfo(int Item, string Name, int Stock, int Cost, int Turns,
    bool Automated, bool UnitsOnly, bool ImprovementsOnly);
public sealed record CityUnitInfo(UnitTarget? Target, UnitType Type, CivilizationSlot Owner, string Name, OwnUnit? Owned);
public sealed record CitySupportedUnitInfo(UnitTarget Target, UnitType Type, CivilizationSlot Owner,
    MapPoint Position, string Name, OwnUnit? Owned);
public sealed record CityRouteInfo(CityTarget? Partner, string PartnerName, int Commodity, int Trade);

/// <summary>P06 information explicitly prepared by city.prepare or a retained city visit. All values are owned and
/// immutable. Client reads never calculate economy, yields, advice or production choices.</summary>
public sealed record CityManagementReport(CityTarget City, CivilizationSlot Owner, string Name, MapPoint Position,
    int Size, int FoodStock, bool Disorder, bool Celebrating, bool ImprovementSold,
    CityResourceInfo Resources, PlayRates Rates, CityCitizenInfo Citizens, CityProductionInfo Production,
    OwnedList<CityTileInfo> Tiles, OwnedList<CityFacilityInfo> Facilities,
    OwnedList<CityUnitInfo> PresentUnits, OwnedList<CitySupportedUnitInfo> SupportedUnits,
    OwnedList<CityRouteInfo> Routes, OwnedList<int> Supplies, OwnedList<int> Demands)
{
    public OwnedList<string> CommodityNames { get; init; } = OwnedList<string>.Empty;
}

public enum CitySite { Coast, River, Inland }

public sealed record CityMoodStage(int Stage, int Happy, int Unhappy, int Excess, bool Display);
public sealed record CityUnitSupport(UnitTarget Unit, int Shields, int Food, int Unhappy);

public sealed record PreparedCityReport(LiveObservation Observation, CityManagementReport City);

/// <summary>Transient P06 display details for the exact prepared report. The existing
/// persisted city record is independent of window-specific presentation data.</summary>
public sealed record CityDisplayDetails(OwnedList<CityMoodStage> Mood, OwnedList<CityUnitSupport> Support)
{
    public int CitizenStyle { get; init; }
    public int PanoramaVariant { get; init; }
    public CitySite Site { get; init; } = CitySite.Inland;
    public bool UnrestrictedSales { get; init; }
}
