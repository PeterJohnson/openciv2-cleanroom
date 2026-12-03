using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void CouncilEconomicPriorities()
    {
        foreach (var (era, advance, building, count) in new[]
        {
            (CouncilEra.Early, AdvanceIds.Currency, BuildingIds.Marketplace, 2),
            (CouncilEra.Middle, AdvanceIds.Banking, BuildingIds.Bank, 3),
            (CouncilEra.Late, AdvanceIds.Economics, BuildingIds.StockExchange, 4)
        })
        {
            var f = CouncilFixture(count); var c = Council(f);
            f.World.Civilizations[1].ScienceRate = 0; f.World.Civilizations[1].TaxRate = 10;
            f.Rules.Improvements[BuildingIds.Temple] = f.Rules.Improvements[BuildingIds.Temple] with { Upkeep = 2 };
            CouncilBuilding(f, 0, BuildingIds.Temple);
            Equal(1, c.Evaluate(1, CouncilAdvisor.Economic, era)); // Deficit precedes missing technology.
            f.World.Civilizations[1].Gold = 100;
            Equal(2, c.Evaluate(1, CouncilAdvisor.Economic, era)); CouncilKnow(f, advance);
            Equal(3, c.Evaluate(1, CouncilAdvisor.Economic, era)); CouncilBuilding(f, 0, building);
            Equal(4, c.Evaluate(1, CouncilAdvisor.Economic, era)); CouncilKnow(f, AdvanceIds.Trade);
            f.World.Entities.Cities.Storage[0].RouteCount = 255;
            Equal(5, c.Evaluate(1, CouncilAdvisor.Economic, era));
            f.World.Civilizations[1].UnitsActive[49] = 128;
            Equal(6, c.Evaluate(1, CouncilAdvisor.Economic, era));
            // Use an unmodified city so 8 taxes - 2 upkeep is the exact surplus boundary.
            f.World.Entities.Cities.Storage[1].Trade = 7;
            Equal(6, c.Evaluate(1, CouncilAdvisor.Economic, era));
            f.World.Entities.Cities.Storage[1].Trade = 8;
            Equal(7, c.Evaluate(1, CouncilAdvisor.Economic, era));
            Equal(100, f.World.Civilizations[1].Gold); // Quotes do not pay maintenance or revenue.
        }
    }

    private static void CouncilEconomicCityEffects()
    {
        var f = CouncilFixture(3); var c = Council(f);
        f.World.Civilizations[1].ScienceRate = 0; f.World.Civilizations[1].TaxRate = 10;
        CouncilKnow(f, AdvanceIds.Currency); CouncilKnow(f, AdvanceIds.Trade); CouncilBuilding(f, 0, BuildingIds.Marketplace);
        f.World.Entities.Cities.Storage[0].Trade = 10; f.World.Entities.Cities.Storage[0].Flags.Disorder = true;
        f.World.Entities.Cities.Storage[1].Trade = 7; f.World.Entities.Cities.Storage[1].Tax = 29;
        f.World.Entities.Cities.Storage[1].Production = -BuildingIds.Capitalization;
        f.World.Entities.Cities.Storage[2].Owner = new(2); f.World.Entities.Cities.Storage[2].Tax = -123;
        Equal(7, c.Evaluate(1, CouncilAdvisor.Economic, CouncilEra.Early));
        Equal((short)15, f.World.Entities.Cities.Storage[0].Tax); // Disorder excludes income, not distribution.
        Equal((short)29, f.World.Entities.Cities.Storage[1].Tax); // Mode 1 preserves capitalization tax.
        Equal((short)-123, f.World.Entities.Cities.Storage[2].Tax);
        f.World.Entities.Cities.Storage[1].Production = 0; f.World.Entities.Cities.Storage[1].Trade = 0;
        Equal(6, c.Evaluate(1, CouncilAdvisor.Economic, CouncilEra.Early));
        f.Rules.Improvements[BuildingIds.Marketplace] = f.Rules.Improvements[BuildingIds.Marketplace] with { Upkeep = 1 };
        Equal(1, c.Evaluate(1, CouncilAdvisor.Economic, CouncilEra.Early));
        f.World.Globals.WonderCity[WonderIds.AdamSmith] = 0;
        Equal(6, c.Evaluate(1, CouncilAdvisor.Economic, CouncilEra.Early)); // Real C08 wonder exemption.
    }

    private sealed class CouncilCalculationCompiler(Func<RuleCalculationSignature, Func<int, RuleHookValue>, Func<OwnedList<int>>, OwnedList<int>> run) : IRuleCalculationCompiler
    {
        public string CalculationProfile => RuleCalculationApi.Profile;
        public string Identity => new('c', 64);
        public IRuleCalculationProgram CompileCalculation(RuleCalculationSignature signature, string source) =>
            new CalculationTestProgram(signature, (read, builtin) => run(signature, read, builtin));
    }
    private static void CouncilEconomicCustomAndFailure()
    {
        var f = CouncilFixture(2); var calls = new List<(int City, int Building)>();
        f.World.Civilizations[1].ScienceRate = 0; f.World.Civilizations[1].TaxRate = 10;
        for (int i = 0; i < 2; ++i)
        {
            CouncilBuilding(f, i, BuildingIds.Temple); CouncilBuilding(f, i, BuildingIds.Library);
            f.World.Entities.Cities.Storage[i].Trade = (short)(i + 5);
        }
        bool fail = false;
        var compiler = new CouncilCalculationCompiler((signature, read, builtin) =>
        {
            int Field(string name) => read(signature.Fields.ToList().FindIndex(v => v.Name == name)).Value;
            var item = (Field("city_id"), Field("building_id")); calls.Add(item);
            // Every distribution has finished before the first upkeep quote.
            Equal((short)5, f.World.Entities.Cities.Storage[0].Tax); Equal((short)6, f.World.Entities.Cities.Storage[1].Tax);
            if (fail && calls.Count == 2) throw new InvalidOperationException("council upkeep failure");
            return new([Field("city_size")]);
        });
        f.Rules.Calculations = RuleCalculationContent.Bind(CalculationBundle(RuleCalculationSite.BuildingUpkeep, BuiltinFormula).Load().Calculations, f.Rules.Snapshot(), compiler);
        Equal(1, Council(f).Evaluate(1, CouncilAdvisor.Economic, CouncilEra.Early)); // Four size-4 quotes exceed 11 taxes.
        Sequence(new[] { (0, BuildingIds.Temple), (1, BuildingIds.Temple), (0, BuildingIds.Library), (1, BuildingIds.Library) }, calls);
        calls.Clear(); fail = true;
        f.World.Entities.Cities.Storage[0].Tax = -123; f.World.Entities.Cities.Storage[1].Tax = -123;
        f.World.Globals.TransientFlags.AttitudeDirty = true;
        Throws<InvalidOperationException>(() => Council(f).Prepare(1));
        Equal(2, calls.Count); Equal((short)5, f.World.Entities.Cities.Storage[0].Tax); Equal((short)6, f.World.Entities.Cities.Storage[1].Tax);
        Equal(true, f.World.Globals.TransientFlags.AttitudeDirty); // Failed Economic preparation has not entered Domestic.
        Equal(0, f.World.Civilizations[1].Gold);
    }

    private static void CouncilDomesticPredicates()
    {
        foreach (var (government, rates, happy, unhappy, disorder, celebrating, expected) in new[]
        {
            (Government.Democracy, 8, 0, 1, true, false, 1),
            (Government.Democracy, 9, 0, 1, true, false, 2),
            (Government.Republic, 8, 0, 1, true, false, 3),
            (Government.Democracy, 8, 0, 1, false, true, 3),
            (Government.Republic, 9, 0, 0, true, true, 4),
            (Government.Monarchy, 10, 0, 0, true, false, 4),
            (Government.Monarchy, 9, 0, 0, true, false, 5),
            (Government.Monarchy, 10, 1, 0, true, false, 5),
            (Government.Monarchy, 10, 0, 0, true, true, 6),
            (Government.Democracy, 8, 0, 0, true, false, 5),
            (Government.Democracy, 8, 255, 0, true, false, 1), // Signed happy = -1.
            (Government.Democracy, 8, 0, 255, true, false, 5)  // Signed unhappy = -1; disorder alone is insufficient.
        })
        {
            var f = CouncilFixture(); f.World.Civilizations[1].Government = government;
            f.World.Civilizations[1].ScienceRate = (byte)rates; f.World.Civilizations[1].TaxRate = 0;
            ref var city = ref f.World.Entities.Cities.Storage[0]; city.Happy = (byte)happy; city.Unhappy = (byte)unhappy;
            city.Flags.Disorder = disorder; city.Flags.Celebrating = celebrating;
            Equal(expected, Council(f).Evaluate(1, CouncilAdvisor.Domestic, CouncilEra.Early));
        }
    }

    private static void CouncilDomesticRefresh()
    {
        foreach (var government in new[] { Government.Monarchy, Government.Republic, Government.Democracy })
        {
            var f = WorkingFixture(); f.World.Civilizations[1].Government = government;
            f.AddCity(1, 2, new(12, 6)); f.AddCity(2, 1, new(16, 6));
            foreach (int i in new[] { 0, 1, 2 }) f.World.Entities.Cities.Storage[i].Tax = -123;
            f.World.Globals.TransientFlags.AttitudeDirty = true; f.World.Mood.City = null;
            var c = Council(f); _ = c.Evaluate(1, CouncilAdvisor.Domestic, CouncilEra.Early);
            Equal(false, f.World.Globals.TransientFlags.AttitudeDirty);
            Equal((short)-123, f.World.Entities.Cities.Storage[1].Tax);
            Equal(government == Government.Monarchy, f.World.Entities.Cities.Storage[0].Tax == -123);
            Equal(government == Government.Monarchy, f.World.Entities.Cities.Storage[2].Tax == -123);
            Equal(government == Government.Monarchy ? null : (CitySlot?)new CitySlot(2), f.World.Mood.City);
            var before = NativeWorldCodec.Encode(f.World, f.Process);
            _ = c.Evaluate(1, CouncilAdvisor.Domestic, CouncilEra.Early);
            BytesEqual(before, NativeWorldCodec.Encode(f.World, f.Process)); // No second refresh without a request.
        }
        var empty = CouncilFixture(0); empty.World.Globals.TransientFlags.AttitudeDirty = true;
        _ = Council(empty).Evaluate(1, CouncilAdvisor.Domestic, CouncilEra.Early);
        Equal(false, empty.World.Globals.TransientFlags.AttitudeDirty);
    }

    private static void CouncilPreparationAndFailure()
    {
        var f = CouncilFixture(); var c = Council(f);
        f.World.Globals.TransientFlags.AttitudeDirty = true;
        var advice = c.Prepare(1);
        Equal(new CouncilAdvice(1, CouncilEra.Early, 1, 1, 2, 1, 4), advice);
        Sequence(new[] { 1, 1, 2, 1, 4 }, Enum.GetValues<CouncilAdvisor>().Select(a => advice[a]));
        Throws<ArgumentOutOfRangeException>(() => _ = advice[(CouncilAdvisor)5]);
        Equal(false, f.World.Globals.TransientFlags.AttitudeDirty);
        f = WorkingFixture(); f.World.Civilizations[1].Government = Government.Republic;
        f.World.Globals.TransientFlags.AttitudeDirty = true;
        var compiler = new CouncilCalculationCompiler((signature, read, builtin) =>
        {
            Equal(false, f.World.Globals.TransientFlags.AttitudeDirty);
            throw new InvalidOperationException("council mood failure");
        });
        f.Rules.Calculations = RuleCalculationContent.Bind(CalculationBundle(RuleCalculationSite.CityHappiness, BuiltinFormula).Load().Calculations, f.Rules.Snapshot(), compiler);
        Throws<InvalidOperationException>(() => Council(f).Evaluate(1, CouncilAdvisor.Domestic, CouncilEra.Early));
        Equal(false, f.World.Globals.TransientFlags.AttitudeDirty); // Consumed even when calculation fails.
    }
}
