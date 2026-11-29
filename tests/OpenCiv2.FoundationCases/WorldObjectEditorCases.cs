using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §5/X01: editor stores deliberately differ from normal movement, healing and fortification.
    private static void EditorUnitValues()
    {
        var f = new RevelationFixture(); f.AddUnit(0, 1, 3, new(10, 10));
        ref var unit = ref f.Unit(0);
        unit.MovesUsed = 9; unit.Damage = 7; unit.Counter = 4; unit.AuxiliaryTimer = 8;
        unit.Orders = UnitOrder.Sleeping; unit.Flags.Waiting = true;
        var editor = new WorldObjectEditor(f.World, f.Rules);
        var selected = editor.Select(new UnitTarget(new(0), unit.Token))!;
        var expected = unit;
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Movement()));
        expected.MovesUsed = 0; Equal(expected, unit);
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Veteran()));
        expected.Flags.Veteran = true; Equal(expected, unit);
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Veteran()));
        expected.Flags.Veteran = false; Equal(expected, unit);
        foreach (var (input, damage) in new[] { (-1, 255), (256, 0), (271, 15), (int.MaxValue, 255), (int.MinValue, 0) })
        {
            Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Damage(input)));
            expected.Damage = (byte)damage; Equal(expected, unit);
        }
        foreach (int cargo in Enumerable.Range(0, 17))
        {
            Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Cargo(cargo)));
            expected.Counter = cargo == 16 ? byte.MaxValue : (byte)cargo; Equal(expected, unit);
        }
        foreach (int invalid in new[] { -1, 17, int.MaxValue })
        { Equal(ObjectEditResult.InvalidChoice, editor.Apply(selected, new UnitEdit.Cargo(invalid))); Equal(expected, unit); }
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Fortification()));
        expected.Orders = UnitOrder.Fortified; Equal(expected, unit);
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Fortification()));
        expected.Orders = UnitOrder.None; Equal(expected, unit);
        f.Rules.Units[3] = f.Rules.Units[3] with { Domain = RuleDomain.Sea, Role = RuleRole.Attack };
        Equal(ObjectEditResult.Unavailable, editor.Apply(selected, new UnitEdit.Fortification()));
        Equal(ObjectEditResult.Unavailable, editor.Apply(selected, new UnitEdit.Cargo(0)));
        Equal(expected, unit);
        unit.Type = new(255); expected.Type = unit.Type;
        Equal(ObjectEditResult.Unavailable, editor.Apply(selected, new UnitEdit.Fortification())); Equal(expected, unit);
        Equal(0, f.Notices.Count); Equal(0, f.Removed.Count); Equal(0, f.Synchronizations);
    }

    private static void EditorUnitHomeChoices()
    {
        var f = new RevelationFixture(); f.AddUnit(0, 1, 0, new(10, 10));
        var editor = new WorldObjectEditor(f.World, f.Rules);
        var selected = editor.Select(new UnitTarget(new(0), f.Unit(0).Token))!;
        Equal(ObjectEditResult.Unavailable, editor.Apply(selected, new UnitEdit.Home(null)));
        f.AddCity(0, 2, new(2, 2)); f.AddCity(3, 1, new(4, 4)); f.AddCity(1, 1, new(6, 6));
        var choices = editor.Homes(selected);
        Sequence(new ushort[] { 1, 3 }, choices.Select(c => c.Slot.Value));
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Home(choices[1])));
        Equal((CitySlot?)new CitySlot(3), f.Unit(0).Home);
        var before = f.Unit(0);
        Equal(ObjectEditResult.InvalidChoice, editor.Apply(selected, new UnitEdit.Home(new(new(0), new(1)))));
        Equal(before, f.Unit(0));
        f.World.Entities.Cities.Storage[3].Token = new(100);
        Equal(ObjectEditResult.InvalidChoice, editor.Apply(selected, new UnitEdit.Home(choices[1])));
        Equal(before, f.Unit(0));
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Home(null)));
        Equal((CitySlot?)null, f.Unit(0).Home);
        f.World.Entities.Cities.Storage[1].Owner = new(2);
        f.World.Entities.Cities.Storage[3].Owner = new(2);
        Equal(0, editor.Homes(selected).Count);
        Equal(ObjectEditResult.Unavailable, editor.Apply(selected, new UnitEdit.Home(null)));
        // F02: high slots are unsigned identities; backing slot 255 is not a home reference.
        f.AddCity(200, 1, new(8, 8)); f.AddCity(255, 1, new(12, 12));
        Sequence(new ushort[] { 200 }, editor.Homes(selected).Select(c => c.Slot.Value));
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new UnitEdit.Home(editor.Homes(selected)[0])));
        Equal((CitySlot?)new CitySlot(200), f.Unit(0).Home);
        before = f.Unit(0);
        Equal(ObjectEditResult.InvalidChoice, editor.Apply(selected,
            new UnitEdit.Home(new(new(255), f.World.Entities.Cities.Storage[255].Token))));
        Equal(before, f.Unit(0));
        f.World.Entities.Cities.Storage[200].Owner = new(2);
        Equal(0, editor.Homes(selected).Count);
    }

    // S03 §5: direct size/stock/status edits do not invoke C02/C04/C05/C06.
    private static void EditorCityValues()
    {
        var f = new RevelationFixture(); f.AddCity(0, 1, new(10, 10));
        ref var city = ref f.World.Entities.Cities.Storage[0];
        city.Flags.Disorder = city.Flags.Celebrating = city.Flags.WonderBuilt = true;
        city.FoodBox = 53; city.ShieldBox = 31; city.Happy = 2; city.Unhappy = 3;
        city.WorkedTiles = default(CityWorkSet).With(7); city.SpecialistCount = 2; city.Specialists[0] = SpecialistKind.Scientist;
        var editor = new WorldObjectEditor(f.World, f.Rules);
        var selected = editor.Select(new CityTarget(new(0), city.Token))!;
        var expected = city;
        foreach (var (input, size) in new[] { (0, 0), (128, -128), (255, -1), (260, 4), (int.MinValue, 0) })
        {
            Equal(ObjectEditResult.Applied, editor.Apply(selected, new CityEdit.Size(input)));
            expected.Size = (sbyte)size; Equal(expected, city);
        }
        foreach (var (input, shields) in new[] { (32768, -32768), (-1, -1), (65536, 0), (int.MaxValue, -1) })
        {
            Equal(ObjectEditResult.Applied, editor.Apply(selected, new CityEdit.Shields(input)));
            expected.ShieldBox = (short)shields; Equal(expected, city);
        }
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new CityEdit.ClearUnrest()));
        expected.Flags.Disorder = expected.Flags.Celebrating = false; Equal(expected, city);
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new CityEdit.Objective()));
        expected.Flags.Objective = true; Equal(expected, city);
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new CityEdit.Objective()));
        expected.Flags.Objective = false; Equal(expected, city);
        f.World.Globals.WonderCity[0] = f.World.Globals.WonderCity[27] = 0;
        f.World.Globals.WonderCity[1] = 3; f.World.Globals.WonderCity[2] = BuildingQueries.Destroyed;
        f.World.Globals.FirstDiscoverer[0] = 4; f.World.Globals.AdvanceKnownBy[0] = CivilizationSet.Only(4);
        Equal(ObjectEditResult.Applied, editor.Apply(selected, new CityEdit.RemoveWonders()));
        Equal((short)-1, f.World.Globals.WonderCity[0]); Equal((short)-1, f.World.Globals.WonderCity[27]);
        Equal((short)3, f.World.Globals.WonderCity[1]); Equal((short)-2, f.World.Globals.WonderCity[2]);
        Equal((byte)4, f.World.Globals.FirstDiscoverer[0]); Equal(CivilizationSet.Only(4), f.World.Globals.AdvanceKnownBy[0]);
        Equal(expected, city);
    }

    private static void EditorCopyBuildings()
    {
        foreach (bool destinationPalace in new[] { false, true })
            foreach (bool sourcePalace in new[] { false, true })
            {
                var f = new RevelationFixture(); f.AddCity(0, 1, new(10, 10)); f.AddCity(1, 2, new(12, 10));
                ref var destination = ref f.World.Entities.Cities.Storage[0];
                ref var source = ref f.World.Entities.Cities.Storage[1];
                destination.Improvements = default(ImprovementSet).With(BuildingIds.Palace, destinationPalace).With(BuildingIds.Granary);
                source.Improvements = default(ImprovementSet).With(BuildingIds.Palace, sourcePalace).With(BuildingIds.Temple).With(0);
                f.World.Globals.WonderCity[4] = 1;
                var editor = new WorldObjectEditor(f.World, f.Rules);
                var selected = editor.Select(new CityTarget(new(0), destination.Token))!;
                var expected = destination; var originalSource = source;
                Equal(ObjectEditResult.Applied, editor.Apply(selected, new CityEdit.CopyImprovements(new(new(1), source.Token))));
                expected.Improvements = source.Improvements.With(BuildingIds.Palace, destinationPalace);
                Equal(expected, destination); Equal(originalSource, source); Equal((short)1, f.World.Globals.WonderCity[4]);
                Equal(ObjectEditResult.InvalidChoice, editor.Apply(selected, new CityEdit.CopyImprovements(selected.Target)));
                Equal(ObjectEditResult.InvalidChoice, editor.Apply(selected, new CityEdit.CopyImprovements(new(new(1), new(999)))));
                Equal(expected, destination);
            }
    }

    private static void EditorStaleSelections()
    {
        foreach (string change in new[] { "owner", "deleted", "reused", "world" })
        {
            var f = new RevelationFixture(); f.AddUnit(0, 1, 0, new(10, 10)); f.AddCity(0, 1, new(12, 10));
            var editor = new WorldObjectEditor(f.World, f.Rules);
            var unit = editor.Select(new UnitTarget(new(0), f.Unit(0).Token))!;
            var city = editor.Select(new CityTarget(new(0), f.World.Entities.Cities.Storage[0].Token))!;
            if (change == "owner") { f.Unit(0).Owner = new(2); f.World.Entities.Cities.Storage[0].Owner = new(2); }
            if (change is "deleted" or "reused")
            {
                uint token = change == "deleted" ? 0u : 99u;
                f.Unit(0).Token = new(token); f.World.Entities.Cities.Storage[0].Token = new(token);
            }
            if (change == "world")
            {
                f = new RevelationFixture(); f.AddUnit(0, 1, 0, new(10, 10)); f.AddCity(0, 1, new(12, 10));
                editor = new(f.World, f.Rules);
            }
            var oldUnit = f.Unit(0); var oldCity = f.World.Entities.Cities.Storage[0];
            Equal(ObjectEditResult.StaleTarget, editor.Apply(unit, new UnitEdit.Damage(5)));
            Equal(ObjectEditResult.StaleTarget, editor.Apply(city, new CityEdit.Size(9)));
            Equal(0, editor.Homes(unit).Count); Equal(oldUnit, f.Unit(0)); Equal(oldCity, f.World.Entities.Cities.Storage[0]);
        }
        var input = new RevelationFixture(); input.AddUnit(0, 1, 0, new(10, 10)); input.AddCity(0, 1, new(12, 10));
        var view = new WorldObjectEditor(input.World, input.Rules);
        Equal(null, view.Select(new UnitTarget(new(ushort.MaxValue), new(1))));
        Equal(null, view.Select(new CityTarget(new(ushort.MaxValue), new(1))));
        input.Unit(0).Position = new(-1, -1); input.World.Entities.Cities.Storage[0].Position = new(-1, -1);
        Equal(null, view.Select(new UnitTarget(new(0), new(1))));
        Equal(null, view.Select(new CityTarget(new(0), new(1))));
    }
}
