using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Authored vectors for F04 §6, not original-executable observations.
    private static RevelationFixture AnalysisFixture()
    {
        var f = WorkingFixture();
        f.World.Entities.Units.SetEnd(0);
        f.World.Entities.Cities.Storage[0].Improvements = default;
        f.World.Civilizations[1].GovernmentScore = default;
        f.World.Civilizations[1].BestShieldSurplus = 0;
        f.Process.Rules.Leaders[1].Attack = 1;
        f.Process.Rules.Leaders[1].Civilize = 1;
        f.Rules.Cosmic = f.Rules.Cosmic with { MonarchyFreeSupport = 2, CommunismFreeSupport = 4, FundamentalismFreeSupport = 255 };
        for (int w = 0; w < RuleLimits.Wonders; ++w)
        { f.World.Globals.WonderCity[w] = -1; f.Rules.WonderObsolescence[w] = AdvanceReference.Never; }
        return f;
    }
    private static short[] AnalysisScores(RevelationFixture f, int owner = 1) =>
        ((ReadOnlySpan<short>)f.World.Civilizations[owner].GovernmentScore).ToArray();

    private static void CityAnalysisSupportScores()
    {
        foreach (Government government in Enum.GetValues<Government>())
            foreach (bool human in new[] { false, true })
                foreach (bool disorder in new[] { false, true })
                {
                    var f = AnalysisFixture(); var work = f.World.Calculation;
                    f.World.Civilizations[1].Government = government;
                    f.World.Globals.HumanPlayers = human ? CivilizationSet.Only(1) : default;
                    f.World.Entities.Cities.Storage[0].Flags.Disorder = disorder;
                    f.Process.Rules.Leaders[1].Civilize = 7; // Isolate the support contributions.
                    foreach (ref short score in (Span<short>)f.World.Civilizations[1].GovernmentScore) score = 100;
                    work.Shields = 2; work.ShieldSupport = 5; work.SupportedUnits = 8;
                    new CityAnalysis(f.World, f.Process.Rules).AddGovernmentScores(new(0), 1);
                    Sequence(new short[] { 118, 95, 94, 96, 100, 92, 92 }, AnalysisScores(f));
                }
        var edge = AnalysisFixture(); edge.Process.Rules.Leaders[1].Civilize = 7;
        edge.World.Entities.Cities.Storage[0].Size = -3;
        edge.World.Calculation.ShieldSupport = 1;
        foreach (ref short score in (Span<short>)edge.World.Civilizations[1].GovernmentScore) score = short.MaxValue;
        new CityAnalysis(edge.World, edge.Process.Rules).AddGovernmentScores(new(0), 1);
        // Shortage adds five, the reversed-bound clamp subtracts three, and Despotism deducts three.
        Sequence(new short[] { -32767, 32764, 32767, 32767, 32767, 32767, 32767 }, AnalysisScores(edge));
        edge.World.Civilizations[1].GovernmentScore = default;
        edge.World.Calculation.Shields = int.MinValue; edge.World.Calculation.ShieldSupport = int.MaxValue;
        edge.World.Calculation.SupportedUnits = int.MinValue;
        new CityAnalysis(edge.World, edge.Process.Rules).AddGovernmentScores(new(0), 1);
        Sequence(new short[] { -8, 0, 0, 0, 0, 0, 0 }, AnalysisScores(edge)); // Wrapped shortage -1, clamp -3.
    }

    private static void CityAnalysisLeaderAndFacilities()
    {
        foreach (var (buildings, wonder, democracy, republic) in new (int[], int, short, short)[]
        {
            ([], -1, -48, -18), ([BuildingIds.Marketplace], -1, -32, -12),
            ([BuildingIds.Bank], -1, -40, -15), ([BuildingIds.Temple], -1, -48, -18),
            ([BuildingIds.Cathedral], -1, -48, -18), ([BuildingIds.Temple, BuildingIds.Cathedral], -1, -40, -15),
            ([BuildingIds.Temple], WonderIds.Michelangelo, -40, -15),
            ([BuildingIds.Temple, BuildingIds.Cathedral], WonderIds.Michelangelo, -40, -15),
            ([BuildingIds.Marketplace, BuildingIds.Bank, BuildingIds.Temple, BuildingIds.Cathedral], -1, -16, -6),
            ([BuildingIds.PoliceStation], -1, -24, 0), ([], WonderIds.WomensSuffrage, -24, 0),
            ([BuildingIds.PoliceStation], WonderIds.WomensSuffrage, -24, 0),
            ([], WonderIds.Shakespeare, 0, 0)
        })
        {
            var f = AnalysisFixture(); f.World.Calculation.AggressiveUnits = 2;
            foreach (int building in buildings) BuildingQueries.SetBuilding(f.World, new(0), building, true);
            if (wonder >= 0) f.World.Globals.WonderCity[wonder] = 0;
            var analysis = new CityAnalysis(f.World, f.Process.Rules);
            analysis.AddGovernmentScores(new(0), 1);
            Equal(democracy, AnalysisScores(f)[6]); Equal(republic, AnalysisScores(f)[5]);
            if (wonder >= 0)
            {
                f.World.Civilizations[1].GovernmentScore = default;
                f.Rules.WonderObsolescence[wonder] = (AdvanceReference)0;
                f.World.Civilizations[7].Advances = default(AdvanceSet).With(0);
                analysis.AddGovernmentScores(new(0), 1);
                // Expiration is global even for a dead, nonhuman civilization.
                int factor = 6 - (buildings.Contains(BuildingIds.Temple) && buildings.Contains(BuildingIds.Cathedral) ? 1 : 0);
                bool police = buildings.Contains(BuildingIds.PoliceStation);
                Equal((short)(-(police ? 4 : 8) * factor), AnalysisScores(f)[6]);
                Equal((short)(police ? 0 : -3 * factor), AnalysisScores(f)[5]);
            }
        }
        var theatre = AnalysisFixture(); theatre.World.Calculation.SupportedUnits = 3;
        theatre.World.Calculation.AggressiveUnits = 2; theatre.World.Globals.WonderCity[WonderIds.Shakespeare] = 0;
        var localTheatre = new CityAnalysis(theatre.World, theatre.Process.Rules);
        localTheatre.AddGovernmentScores(new(0), 1);
        Sequence(new short[] { 1, 0, -1, 0, 0, -3, -3 }, AnalysisScores(theatre)); // Support remains.
        theatre.AddCity(1, 1, new(14, 6)); theatre.World.Globals.WonderCity[WonderIds.Shakespeare] = 1;
        theatre.World.Civilizations[1].GovernmentScore = default;
        localTheatre.AddGovernmentScores(new(0), 1);
        Equal((short)-21, AnalysisScores(theatre)[5]); Equal((short)-51, AnalysisScores(theatre)[6]);
        var signed = AnalysisFixture(); var service = new CityAnalysis(signed.World, signed.Process.Rules);
        signed.World.Calculation.AggressiveUnits = 2; signed.Process.Rules.Leaders[1].Civilize = 10;
        service.AddGovernmentScores(new(0), 1); Equal((short)24, AnalysisScores(signed)[6]); Equal((short)9, AnalysisScores(signed)[5]);
        signed.World.Civilizations[1].GovernmentScore = default;
        signed.Process.Rules.Leaders[1].Civilize = 127; signed.Process.Rules.Leaders[1].Attack = 127;
        signed.World.Calculation.AggressiveUnits = int.MaxValue;
        service.AddGovernmentScores(new(0), 1); Equal((short)11880, AnalysisScores(signed)[6]); Equal((short)0, AnalysisScores(signed)[5]);
        signed.World.Civilizations[1].GovernmentScore = default; signed.Process.Rules.Leaders[1].Attack = -128;
        signed.World.Calculation.AggressiveUnits = 0;
        service.AddGovernmentScores(new(0), 1); Equal((short)0, AnalysisScores(signed)[6]); Equal((short)0, AnalysisScores(signed)[5]);
    }

    private static void CityAnalysisBestShieldPublication()
    {
        var f = AnalysisFixture(); var analysis = new CityAnalysis(f.World, f.Process.Rules);
        foreach (var (shields, support, expected) in new (int, int, short)[]
        { (5, 3, 7), (4, 1, 7), (2, 1, 7), (16384, 0, -32768), (0, 1, -1), (0, 0, 0), (int.MaxValue, 0, 0), (int.MinValue, -9, 9) })
        {
            f.World.Calculation.Shields = shields; f.World.Calculation.ShieldSupport = support;
            analysis.PublishBestShields(1); Equal(expected, f.World.Civilizations[1].BestShieldSurplus);
        }
        f.World.Calculation.Shields = 5; f.World.Calculation.ShieldSupport = 0;
        analysis.AddGovernmentScores(new(0), 1);
        CityTransfer.Transfer(f.World, new(0), 1, 2);
        f.World.Calculation.Shields = 8; f.World.Calculation.ShieldSupport = 3;
        analysis.PublishBestShields(1); Equal((short)13, f.World.Civilizations[1].BestShieldSurplus);
        Equal((short)0, f.World.Civilizations[2].BestShieldSurplus);
        f.World.Globals.Multiplayer = GameMode.Tcp;
        Throws<InvalidOperationException>(() => analysis.PublishBestShields(1));
        Throws<InvalidOperationException>(() => analysis.AddGovernmentScores(new(0), 1));
        Equal((short)13, f.World.Civilizations[1].BestShieldSurplus);
    }

    private static void CityAnalysisActualSupport()
    {
        var f = AnalysisFixture(); f.World.Civilizations[1].Government = Government.Fundamentalism;
        f.Rules.Cosmic = f.Rules.Cosmic with { FundamentalismFreeSupport = 0 };
        f.Rules.Units[4] = f.Rules.Units[4] with
        {
            Role = RuleRole.Attack,
            Domain = RuleDomain.Land,
            Attack = 1,
            Abilities = f.Rules.Units[4].Abilities with { FundamentalismFreeSupport = true }
        };
        for (int i = 0; i < 3; ++i)
        { f.AddUnit(i, 1, 4, i == 0 ? new(10, 6) : new(8, 6)); f.Unit(i).Home = new(0); }
        f.AddUnit(3, 2, 4, new(12, 6)); f.Unit(3).Home = new(0);
        new CitySupport(f.World, f.Rules).Calculate(new(0));
        Equal(3, f.World.Calculation.SupportedUnits); Equal(0, f.World.Calculation.ShieldSupport);
        Equal(1, f.World.Calculation.AggressiveUnits);
        f.World.Calculation.Shields = 4;
        f.World.Civilizations[1].GovernmentScore[6] = -999; // Preserve a prior retirement contribution.
        var analysis = new CityAnalysis(f.World, f.Process.Rules);
        analysis.AddGovernmentScores(new(0), 1);
        Sequence(new short[] { 1, 0, -1, 0, -3, -15, -1038 }, AnalysisScores(f));
        // The captured owner, not a later transferred owner, receives the next contribution.
        CityTransfer.Transfer(f.World, new(0), 1, 2);
        analysis.AddGovernmentScores(new(0), 1);
        Equal((short)-1077, AnalysisScores(f)[6]); Sequence(new short[7], AnalysisScores(f, 2));
        analysis.PublishBestShields(1); Equal((short)8, f.World.Civilizations[1].BestShieldSurplus);
    }
}
