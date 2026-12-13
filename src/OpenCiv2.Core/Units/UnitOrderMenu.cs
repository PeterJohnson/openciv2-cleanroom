using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>P05 §6 display predicates for an owned unit. W04 and C01
/// execute and validate the actual orders independently.</summary>
public static class UnitOrderMenu
{
    public static OrderMenuFacts Observe(GameState world, RuleTables rules, UnitSlot slot)
    {
        var unit = world.Entities.Units.At(slot);
        var rule = rules.Units[unit.Type.Value];
        var point = unit.Position;
        var tile = world.Map.TileAt(point);
        int owner = unit.Owner.Value;
        bool Has(int advance) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, advance);
        bool settler = rule.Role == RuleRole.Settle;
        var city = CityQueries.At(world, point);
        bool join = city.HasValue;
        bool found = settler && (city is { } existing ? world.Entities.Cities.At(existing).Size <= 9 : !tile.Ocean &&
            !MapNeighborhoods.Directions.Any(d =>
            {
                var p = MapNeighborhoods.Offset(world.Map.Geometry, point, d, world.Globals.Rules.FlatWorld);
                return world.Map.Geometry.InBounds(p) && world.Map.CityOwner(p) is not null;
            }));
        var work = rules.Terrain[(int)tile.Terrain].Work;
        string? Target(TerrainResult? result) => result is { } t && (int)t >= 0 && (int)t < RuleLimits.BaseTerrains ? RuleText.Display(rules.Terrain[(int)t].Identity.Name) : null;
        return new(settler, join, found, Has(AdvanceIds.Radio), Has(AdvanceIds.Construction), rule.Capacity != 0,
            rule.Domain == RuleDomain.Land && rule.Attack != 0,
            UnitAvailability.CanBuild(world, rules, owner, null, new(1)), unit.Type.Value == 1,
            tile.Features.HasFlag(MapFeatures.Road) && Has(AdvanceIds.Railroad),
            tile.Features.HasFlag(MapFeatures.Irrigation), Target(work?.Irrigation.Result),
            Target(work?.Mining.Result), Target(work?.Transformation))
        {
            FoundingHint = !settler ? "Only settlers can build or join a city."
                : !found && join ? "Only cities of size 9 or less can be joined."
                : !found && tile.Ocean ? "A city cannot be founded on the ocean."
                : !found ? "A city cannot be founded next to another city."
                : join ? $"Join while below size {rules.Cosmic.AqueductSize}. The settler adds one population."
                : "Build a city here and choose its name."
        };
    }
}
