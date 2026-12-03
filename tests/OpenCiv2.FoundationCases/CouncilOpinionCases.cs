using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P09 §2 expectations are specification-derived, not original-game observations.
    private static RevelationFixture CouncilFixture(int cities = 1)
    {
        var f = new RevelationFixture();
        f.World.Globals.CivsAlive = CivilizationSet.Only(1).With(2).With(3).With(4);
        f.World.Civilizations[1].Government = Government.Monarchy;
        f.World.Civilizations[1].ScienceRate = 6;
        f.World.Civilizations[1].TaxRate = 4;
        for (int i = 0; i < f.Rules.Units.Length; ++i)
            f.Rules.Units[i] = f.Rules.Units[i] with { Prerequisite = AdvanceReference.Never };
        foreach (int b in new[] { BuildingIds.Library, BuildingIds.University, BuildingIds.ResearchLab })
            f.Rules.Improvements[b] = f.Rules.Improvements[b] with { Prerequisite = AdvanceReference.Never };
        for (int i = 0; i < cities; ++i) f.AddCity(i, 1, new((short)(4 + 2 * i), 6));
        return f;
    }
    private static CouncilOpinions Council(RevelationFixture f) => new(f.World, f.Rules, Economy(f));
    private static void CouncilKnow(RevelationFixture f, int advance, int actor = 1) =>
        f.World.Civilizations[actor].Advances = f.World.Civilizations[actor].Advances.With(advance);
    private static void CouncilBuilding(RevelationFixture f, int city, int building, bool present = true) =>
        BuildingQueries.SetBuilding(f.World, new((ushort)city), building, present);
    private static void CouncilUnits(RevelationFixture f, int count)
    { for (int i = 0; i < count; ++i) f.AddUnit(i, 1, 3, new(4, 6)); }

    private static void CouncilEraAndAdmission()
    {
        var f = CouncilFixture(); var council = Council(f);
        Equal(CouncilEra.Early, council.Era(1)); CouncilKnow(f, AdvanceIds.Invention);
        Equal(CouncilEra.Early, council.Era(1)); CouncilKnow(f, AdvanceIds.Philosophy);
        Equal(CouncilEra.Middle, council.Era(1)); CouncilKnow(f, AdvanceIds.Automobile);
        Equal(CouncilEra.Middle, council.Era(1)); CouncilKnow(f, AdvanceIds.Electronics);
        Equal(CouncilEra.Late, council.Era(1));
        var before = NativeWorldCodec.Encode(f.World, f.Process);
        foreach (var advisor in new[] { CouncilAdvisor.Military, CouncilAdvisor.Science, CouncilAdvisor.Foreign })
            _ = council.Evaluate(1, advisor, CouncilEra.Late);
        BytesEqual(before, NativeWorldCodec.Encode(f.World, f.Process));
        Throws<ArgumentOutOfRangeException>(() => council.Era(-1));
        Throws<ArgumentOutOfRangeException>(() => council.Era(8));
        Throws<ArgumentOutOfRangeException>(() => council.Evaluate(1, (CouncilAdvisor)5, CouncilEra.Early));
        Throws<ArgumentOutOfRangeException>(() => council.Evaluate(1, CouncilAdvisor.Military, (CouncilEra)3));
    }

    private static void CouncilMilitaryPriority()
    {
        var f = CouncilFixture(2); var c = Council(f);
        CouncilUnits(f, 4); Equal(1, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
        f.World.Civilizations[1].Government = Government.Republic;
        Equal(4, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early)); // All owned unit types count.
        CouncilBuilding(f, 0, BuildingIds.Barracks);
        Equal(6, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
        f.World.Globals.PowerRank[1] = 5;
        Equal(7, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
        f.World.Civilizations[1].Treaties[7].War = true;
        Equal(6, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early)); // Inactive enemy counts.
        CouncilKnow(f, AdvanceIds.Masonry);
        CouncilBuilding(f, 0, BuildingIds.Palace); CouncilBuilding(f, 0, BuildingIds.CityWalls);
        CouncilBuilding(f, 1, BuildingIds.Palace);
        Equal(5, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early)); // Last Palace wins.
        f.World.Globals.WonderCity[WonderIds.GreatWall] = 0;
        Equal(6, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
        f.World.Globals.WonderCity[WonderIds.GreatWall] = -1;
        CouncilBuilding(f, 1, BuildingIds.CityWalls);
        Equal(6, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
        f.World.Civilizations[1].Government = Government.Monarchy;
        f.AddUnit(4, 1, 3, new(4, 6)); // ceil(5/2) reaches the monarchy threshold.
        Equal(6, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
        var empty = CouncilFixture(0); CouncilUnits(empty, 3);
        Equal(4, Council(empty).Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
    }

    private static void CouncilMilitaryCapabilities()
    {
        var f = CouncilFixture(); CouncilUnits(f, 3); var c = Council(f);
        f.Rules.Units[61] = f.Rules.Units[61] with { Prerequisite = (AdvanceReference)10, Domain = RuleDomain.Air, Role = RuleRole.Defend };
        CouncilKnow(f, 10, 6); CouncilKnow(f, 10, 7); // Two inactive rivals exceed floor((4-1)/2).
        Equal(2, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
        f.Rules.Units[61] = f.Rules.Units[61] with { Role = RuleRole.Trade };
        Equal(4, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
        CouncilKnow(f, AdvanceIds.Seafaring, 6); CouncilKnow(f, AdvanceIds.NuclearPower, 7);
        Equal(3, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
        CouncilKnow(f, AdvanceIds.Seafaring);
        Equal(4, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early)); // Strictly stronger, not equal.
        f.Rules.Units[61] = f.Rules.Units[61] with { Domain = RuleDomain.Sea };
        Equal(3, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early)); // Sea trade types count too.
        CouncilKnow(f, 10);
        Equal(4, c.Evaluate(1, CouncilAdvisor.Military, CouncilEra.Early));
    }

    private static void CouncilScienceRatesAndPeers()
    {
        var f = CouncilFixture(); var c = Council(f);
        foreach (var (government, below, at) in new[] { (Government.Monarchy, 5, 6), (Government.Republic, 3, 4), (Government.Democracy, 3, 4) })
        {
            f.World.Civilizations[1].Government = government;
            f.World.Civilizations[1].ScienceRate = (byte)below; Equal(2, c.Evaluate(1, CouncilAdvisor.Science, CouncilEra.Early));
            f.World.Civilizations[1].ScienceRate = (byte)at; Equal(1, c.Evaluate(1, CouncilAdvisor.Science, CouncilEra.Early));
        }
        f.World.Civilizations[1].Government = Government.Fundamentalism; f.World.Civilizations[1].ScienceRate = 0;
        Equal(1, c.Evaluate(1, CouncilAdvisor.Science, CouncilEra.Early));
        f.World.Civilizations[1].NumAdvances = 200;
        Equal(7, c.Evaluate(1, CouncilAdvisor.Science, CouncilEra.Early)); // Lead precedes rate checks, unsigned count.
        f.World.Civilizations[7].NumAdvances = 200;
        Equal(5, c.Evaluate(1, CouncilAdvisor.Science, CouncilEra.Early)); // Equality and inactive rivals count.
        f.World.Civilizations[6].NumAdvances = 255;
        Equal(1, c.Evaluate(1, CouncilAdvisor.Science, CouncilEra.Early));
    }

    private static void CouncilScienceBuildingsAndTrade()
    {
        foreach (var (era, building) in new[] { (CouncilEra.Early, BuildingIds.Library), (CouncilEra.Middle, BuildingIds.University), (CouncilEra.Late, BuildingIds.ResearchLab) })
        {
            var f = CouncilFixture(4); var c = Council(f); CouncilKnow(f, AdvanceIds.Trade);
            f.Rules.Improvements[building] = f.Rules.Improvements[building] with { Prerequisite = AdvanceReference.None };
            Equal(3, c.Evaluate(1, CouncilAdvisor.Science, era));
            CouncilBuilding(f, 0, building); CouncilBuilding(f, 1, building);
            Equal(4, c.Evaluate(1, CouncilAdvisor.Science, era));
            f.World.Civilizations[1].UnitsActive[48] = 1;
            Equal(1, c.Evaluate(1, CouncilAdvisor.Science, era));
            f.World.Entities.Cities.Storage[0].RouteCount = 255;
            Equal(4, c.Evaluate(1, CouncilAdvisor.Science, era)); // Signed -1, not 255 routes.
            f.World.Civilizations[1].UnitsActive[49] = 128;
            Equal(1, c.Evaluate(1, CouncilAdvisor.Science, era)); // Active counts remain unsigned.
        }
    }

    private static void CouncilForeignPriorityAndPerspective()
    {
        var f = CouncilFixture(); var c = Council(f);
        Equal(1, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Early));
        f.World.Civilizations[1].Treaties[7].Contact = true;
        Equal(3, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Early));
        CouncilKnow(f, AdvanceIds.Writing);
        Equal(6, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Middle));
        f.World.Civilizations[1].Flags.TradedTechnology = true;
        Equal(5, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Early));
        f.World.Civilizations[1].Treaties[7].Embassy = true;
        Equal(7, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Early));
        f.World.Multiplayer.LocalHuman = 2;
        Equal(5, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Early)); // Actor's embassy no longer supplies intelligence.
        f.World.Civilizations[2].Treaties[6].Embassy = true;
        Equal(7, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Early)); // Uncontacted peer supplies intelligence.
        Equal(3, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Late)); CouncilKnow(f, 27);
        Equal(7, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Late));
        f.World.Civilizations[1].Treaties[6].Contact = true;
        Equal(2, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Late));
        f.World.Civilizations[1].Flags.HasAllied = true;
        Equal(7, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Late));
        f.World.Civilizations[1].Treaties[6].War = true; f.World.Civilizations[1].Treaties[7].War = true;
        Equal(5, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Late));
        f.World.Civilizations[2].Treaties[7].Embassy = true;
        Equal(6, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Late));
        f.World.Civilizations[1].Reputation = 2;
        Equal(4, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Late));
        f.World.Civilizations[1].Treaties[7].War = false;
        Equal(7, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Late));
        f.World.Civilizations[1].Reputation = 3;
        Equal(4, c.Evaluate(1, CouncilAdvisor.Foreign, CouncilEra.Late));
    }
}
