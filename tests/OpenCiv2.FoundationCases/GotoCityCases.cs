using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void GotoCityDestinations()
    {
        var f = new RevelationFixture();
        MapPoint origin = new(12, 12), near = new(16, 12), far = new(30, 12);
        f.AddUnit(0, 1, 0, origin);
        f.AddCity(0, 1, far);
        f.AddCity(1, 1, near);
        f.AddCity(2, 2, new(20, 12));
        f.AddCity(3, 1, new(10, 12));
        var world = f.World;
        var rules = f.Rules;
        world.Map.TileAt(new(10, 12)).Region = 6;
        rules.Units[0] = rules.Units[0] with { Role = RuleRole.Settle };
        rules.Improvements[BuildingIds.Airport] = rules.Improvements[BuildingIds.Airport] with { Identity = new("airport", "Airport") };
        ref var city = ref world.Entities.Cities.Storage[1];
        city.Improvements = city.Improvements.With(BuildingIds.Airport);
        city.Name = "North";
        world.Map.TileAt(near).Features |= MapFeatures.Pollution;
        world.Map.TileAt(new(14, 12)).Features |= MapFeatures.Pollution;
        var unit = new UnitTarget(new(0), f.Unit(0).Token);
        var choices = new UnitGotoCities(world, rules, unit);
        string Slots(bool all = false) => string.Join(",", choices.Candidates(world, rules, all).Select(o => o.Value));
        Equal("0,1", Slots());
        Equal("North (1 pollution) (Airport)", choices.Candidates(world, rules, false)[1].Label);
        Equal("0,1", Slots(true));
        world.Entities.Cities.Storage[2].RememberedSize[1] = 1;
        Equal("0,1,2", Slots(true));
        Equal("0,1", Slots());
        f.Unit(0).Type = new(2);
        rules.Units[2] = rules.Units[2] with { Range = 1 };
        Equal("1,3", Slots());
        f.Unit(0).MovesUsed = 3;
        Equal("3", Slots());
        f.Unit(0).Counter = 1;
        Equal("", Slots());
        rules.Units[2] = rules.Units[2] with { Range = 0 };
        Equal("0,1,3", Slots());
        f.Unit(0).Type = new(1);
        world.Map.TileAt(origin).Terrain = Terrain.Ocean;
        world.Map.TileAt(origin).Region = 7;
        world.Map.TileAt(new(14, 12)).Terrain = Terrain.Ocean;
        world.Map.TileAt(new(14, 12)).Region = 7;
        choices = new(world, rules, unit);
        Equal("1,3", Slots());
        world.Map.TileAt(origin).Terrain = Terrain.Grassland;
        f.AddCity(4, 1, origin);
        choices = new(world, rules, unit);
        Equal("1,4", Slots());
    }
}
