using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>U04 captures the travel origin once and rescans live city slots in order on each toggle.</summary>
public sealed class UnitGotoCities
{
    private readonly UnitTarget target;
    public MapPoint Origin { get; }
    private readonly CivilizationSlot owner;
    private readonly byte region;
    private readonly bool ocean, settle;

    public UnitGotoCities(GameState world, RuleTables rules, UnitTarget target)
    {
        this.target = target;
        ref readonly var unit = ref world.Entities.Units.At(target.Slot);
        owner = unit.Owner;
        Origin = unit.Position;
        var tile = world.Map.TileAt(Origin);
        region = tile.Region;
        ocean = tile.Ocean;
        settle = rules.Units[unit.Type.Value].Role == RuleRole.Settle;
    }
    public List<InteractionOption> Candidates(GameState world, RuleTables rules, bool showAll)
    {
        List<InteractionOption> rows = [];
        ref readonly var unit = ref world.Entities.Units.At(target.Slot);
        var rule = rules.Units[unit.Type.Value];
        var shape = world.Map.Geometry;
        bool flat = world.Globals.Rules.FlatWorld;
        for (int i = 0; i < world.Entities.Cities.End; i++)
        {
            ref readonly var city = ref world.Entities.Cities.Storage[i];
            if (!city.Token.Occupied || (!showAll && city.Owner != owner))
            {
                continue;
            }

            var slot = new CitySlot((ushort)i);
            if (rule.Domain == RuleDomain.Land && world.Map.TileAt(city.Position).Region != region)
            {
                continue;
            }

            if (rule.Domain == RuleDomain.Sea && !(ocean ? CityQueries.TouchesBody(world, slot, region)
                : CityQueries.At(world, Origin) is { } port && CityQueries.ShareOcean(world, port, slot)))
            {
                continue;
            }

            if (rule.Domain == RuleDomain.Air && rule.Range != 0)
            {
                int range = unchecked((sbyte)rule.Range), counter = unchecked((sbyte)unit.Counter);
                int reach = unchecked((range - counter - 1) * UnitMovement.Allowance(world, rules, unit) + UnitMovement.Left(world, rules, unit)) / rules.Cosmic.RoadMovementMultiplier;
                if (shape.StepDistance(Origin, city.Position, flat) > reach)
                {
                    continue;
                }
            }
            if (city.Owner != owner && city.RememberedSize[owner.Value] == 0 && world.Globals.RevealMap == 0)
            {
                continue;
            }

            string name = city.Name;
            if (settle)
            {
                int pollution = 0;
                for (int j = 0; j < 20; j++)
                {
                    var at = MapNeighborhoods.Offset(shape, city.Position, MapNeighborhoods.City[j], flat);
                    if (shape.InBounds(at) && (world.Map.TileAt(at).Features & MapFeatures.Pollution) != 0)
                    {
                        pollution++;
                    }
                }
                if (pollution > 0)
                {
                    name += $" ({pollution} pollution)";
                }
            }
            if (city.Owner == owner && BuildingQueries.HasBuilding(world, slot, BuildingIds.Airport))
            {
                name += " (" + RuleText.Display(rules.Improvements[BuildingIds.Airport].Identity.Name) + ")";
            }

            rows.Add(new(i, name, $"({city.Position.X}, {city.Position.Y})"));
        }
        return rows;
    }
}
