using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void DemographicCity(PlaySessionFixture f, bool foreign = false)
    {
        f.World.Entities.Cities.Storage[2].Token = default;
        if (!foreign) { f.World.Entities.Cities.Storage[1].Token = default; }
        foreach (ref var tile in f.World.Map.Tiles)
        { tile.ResourceSuppressed = true; tile.River = false; tile.RevealedTo = CivilizationSet.Only(1).With(2); }
        f.F.Data.Rules.Terrain[(int)Terrain.Plains] = f.F.Data.Rules.Terrain[(int)Terrain.Plains] with
        { Work = new(new(TerrainResult.ImproveInPlace, 0), new(TerrainResult.ImproveInPlace, 0)) };
        f.World.Entities.Cities.Storage[0].Production = f.World.Entities.Cities.Storage[1].Production = 4;
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Palace, true);
        if (foreign) { BuildingQueries.SetBuilding(f.World, new(1), BuildingIds.Palace, true); }
        f.World.Civilizations[1].NumAdvances = 5;
    }
    private static DemographicRow Metric(DemographicsReport report, DemographicMetric metric) => report.Rows.Single(row => row.Metric == metric);

    // P07 §12: real C03, thirteen independent hand-derived values and immutable publication.
    private static void DemographicsAllMetrics()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); DemographicCity(f);
        foreach (ref var tile in f.World.Map.Tiles) { tile.Owner = null; }
        f.World.Map.Tiles[0].Owner = f.World.Map.Tiles[1].Owner = 1; f.World.Map.Tiles[2].Owner = 2;
        f.World.Map.Tiles[3].Owner = 255;
        f.World.Entities.Cities.Storage[0].Tax = -100;
        var report = PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
        // Size 2 gives food/shields 6 and trade 7 (the center's road bonus), denominator 3,
        // population 3, happiness 2, food surplus 2, productivity 19, and income 7.
        Sequence(new[] { 33, 3, 7, 6, 2, 4, 50, 0, 25, 46, 3, 11, 63 }, report.Rows.Select(row => row.Value));
        Sequence(Enumerable.Range(0, 13), report.Rows.Select(row => (int)row.Metric));
        Equal((short)7, f.World.Entities.Cities.Storage[0].Tax); Equal((CitySlot?)new CitySlot(0), f.World.Mood.City);
        Equal(1, f.World.Calculation.PollutionDivisor); Equal(true, report.Rows.All(row => row.Rank == 1));
        var retained = f.Player.ObserveAdvisor(AdvisorKind.Demographics)!;
        ulong draws = f.F.Game.F.Life.Random.Draws;
        NoAdvisorCalculation(f);
        for (int i = 0; i < 5; ++i) { Equal(retained, f.Player.ObserveAdvisor(AdvisorKind.Demographics)); }
        Equal(draws, f.F.Game.F.Life.Random.Draws); Equal(null, f.Other.ObserveAdvisor(AdvisorKind.Demographics));
        Equal(retained.Observation.Revision, f.Player.OwnCities().Observation.Revision); f.Done();
    }

    // Health is overwritten by Disease, then reduced by Pollution before Life expectancy.
    private static void DemographicsHealthAndKnowledge()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); DemographicCity(f);
        foreach (int building in new[] { BuildingIds.Granary, BuildingIds.Aqueduct, BuildingIds.SewerSystem, BuildingIds.Library, BuildingIds.University })
        { BuildingQueries.SetBuilding(f.World, new(0), building, true); }
        f.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Alphabet).With(AdvanceIds.Writing)
            .With(AdvanceIds.Literacy).With(AdvanceIds.University).With(AdvanceIds.Medicine);
        f.World.Globals.WonderCity[WonderIds.CureForCancer] = 0;
        f.F.Data.Rules.WonderObsolescence[WonderIds.CureForCancer] = AdvanceReference.None;
        f.F.Data.Rules.Terrain[(int)Terrain.Plains] = f.F.Data.Rules.Terrain[(int)Terrain.Plains] with { Shields = 10 };
        var report = PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
        Equal(96, Metric(report, DemographicMetric.Literacy).Value); // (6+4)*2/3=6, doubled four times.
        Equal(4, Metric(report, DemographicMetric.Disease).Value); // 150/(6+3)=16, then two halves.
        Equal(10, Metric(report, DemographicMetric.Pollution).Value);
        Equal(42, Metric(report, DemographicMetric.LifeExpectancy).Value); // 1800/24 - 100/3.
        Equal(2, Metric(report, DemographicMetric.Pollution).Rank);
        Equal(null, Metric(report, DemographicMetric.Pollution).Leader);
        f.World.Civilizations[1].Treaties[2].Embassy = true;
        report = PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
        Equal(0, Metric(report, DemographicMetric.Pollution).Leader!.Value);
        f.World.Globals.WonderCity[WonderIds.CureForCancer] = -1;
        report = PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
        Equal(8, Metric(report, DemographicMetric.Disease).Value); Equal(31, Metric(report, DemographicMetric.LifeExpectancy).Value);
        // Pyramids substitutes for Granary without double-counting a city that has both.
        f.World.Globals.WonderCity[WonderIds.Pyramids] = 0;
        f.F.Data.Rules.WonderObsolescence[WonderIds.Pyramids] = AdvanceReference.None;
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Granary, false);
        Equal(8, Metric(PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics), DemographicMetric.Disease).Value);
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Granary, true);
        Equal(8, Metric(PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics), DemographicMetric.Disease).Value); f.Done();
    }

    private static void DemographicsIncomeOrdering()
    {
        foreach (var (trade, income, expected) in new[] { (38, 116, 9860), (40, 122, 10200) })
        {
            using var f = new PlaySessionFixture([]); BeginOrders(f); DemographicCity(f);
            f.World.Civilizations[1].NumAdvances = 255;
            f.F.Data.Rules.Terrain[(int)Terrain.Plains] = f.F.Data.Rules.Terrain[(int)Terrain.Plains] with { Trade = (byte)trade };
            f.World.Map.TileAt(f.World.Entities.Cities.Storage[0].Position).River = true;
            var report = PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
            Equal(income, Metric(report, DemographicMetric.GrossNationalProduct).Value);
            Equal(expected, Metric(report, DemographicMetric.AnnualIncome).Value); f.Done();
        }
    }

    private static void DemographicsRankingAndDisclosure()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        foreach (ref var city in f.World.Entities.Cities.Scanned) { city.Token = default; }
        f.World.Civilizations[1].MilitaryCount = 0; f.World.Civilizations[2].MilitaryCount = 4;
        f.World.Civilizations[3].MilitaryCount = 100; // Dead civilizations compute metrics but do not rank.
        f.World.Names[2].Tribe = "Known only with intelligence";
        CustomCivilizationNames(f.World, f.Runtime.Process.Rules, 2);
        f.World.Globals.Status.Scored = true;
        f.World.Civilizations[2].Treaties[1].Embassy = true;
        var report = PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
        var row = Metric(report, DemographicMetric.MilitaryService);
        Equal(2, row.Rank); Equal(0, row.Value); Equal(null, row.Leader);
        f.UnrestrictedReports = true;
        Equal(null, Metric((DemographicsReport)f.Player.ObserveAdvisor(AdvisorKind.Demographics)!.Report, DemographicMetric.MilitaryService).Leader);
        report = PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
        Equal(new DemographicLeader(new(2), "Known only with intelligence", 40), Metric(report, DemographicMetric.MilitaryService).Leader);
        f.UnrestrictedReports = false; f.World.Civilizations[1].Treaties[2].Embassy = true;
        Equal(40, Metric(PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics), DemographicMetric.MilitaryService).Leader!.Value);
        f.World.Civilizations[1].Treaties[2].Embassy = false;
        Equal(null, Metric(PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics), DemographicMetric.MilitaryService).Leader);
        f.Done();
    }

    // Family-size ranks use whole values, with first-slot tie preference; dead owners still recalculate.
    private static void DemographicsFamilyTiesAndAllCities()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); DemographicCity(f, foreign: true);
        f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        f.World.Entities.Cities.Storage[1].Size = 3;
        f.World.Entities.Cities.Storage[1].KnownTo = default;
        f.World.Civilizations[2].Treaties[1].Embassy = true;
        var report = PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
        Equal(46, Metric(report, DemographicMetric.FamilySize).Value); Equal(1, Metric(report, DemographicMetric.FamilySize).Rank);
        var reports = new AdvisorReports(f.World, f.F.Data.Process.Rules, f.Session.Gameplay.Economy,
            new CityWorking(f.World, f.F.Data.Rules, f.Session.Gameplay.Stacks), () => true);
        var other = (DemographicsReport)reports.Prepare(2, AdvisorKind.Demographics);
        Equal(40, Metric(other, DemographicMetric.FamilySize).Value); Equal(1, Metric(other, DemographicMetric.FamilySize).Rank);
        Equal(new CivilizationSlot(1), Metric(other, DemographicMetric.FamilySize).Leader!.Civilization);
        Equal(4, Metric(other, DemographicMetric.FamilySize).Leader!.Value);
        f.World.Globals.CivsAlive = CivilizationSet.Only(1);
        f.World.Entities.Cities.Storage[1].Tax = -100;
        PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
        Equal(false, f.World.Entities.Cities.Storage[1].Tax == -100);
        Equal((CitySlot?)new CitySlot(1), f.World.Mood.City);
        Throws<ArgumentOutOfRangeException>(() => reports.Prepare(0, AdvisorKind.Demographics)); f.Done();
    }

    private static void DemographicsFailurePrefix()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); DemographicCity(f, foreign: true);
        PrepareAdvisor<DemographicsReport>(f, AdvisorKind.Demographics);
        f.World.Entities.Cities.Storage[0].Tax = -100;
        var point = f.World.Entities.Cities.Storage[1].Position;
        f.World.Map.TileAt(point).Terrain = Terrain.Tundra;
        f.F.Data.Rules.Terrain[(int)Terrain.Tundra] = f.F.Data.Rules.Terrain[(int)Terrain.Tundra] with { Work = null };
        var step = f.Run(AdvisorRequest(AdvisorKind.Demographics));
        Equal(CommandStatus.Failed, step.Status); Equal("operation_exception", step.Code);
        Equal((short)7, f.World.Entities.Cities.Storage[0].Tax); Equal((CitySlot?)new CitySlot(1), f.World.Mood.City);
        Equal(null, f.Player.ObserveAdvisor(AdvisorKind.Demographics)); f.Done();
    }
}
