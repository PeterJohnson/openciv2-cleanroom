using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>V05 §8. The host resolves IDs against the live pools at execution time.</summary>
public sealed class ParleyTransfers(GameState world, RuleTables rules, StackOperations stacks,
    DiplomaticCities cities, UnitRevelation revelation)
{
    private MapPoint Offset(MapPoint center, MapPoint offset) =>
        MapNeighborhoods.Offset(world.Map.Geometry, center, offset, world.Globals.Rules.FlatWorld);

    public bool Eligible(int slot)
    {
        var position = world.Entities.Units.Scanned[slot].Position;
        foreach (var direction in MapNeighborhoods.Directions)
        {
            var point = Offset(position, direction);
            if (world.Map.Geometry.InBounds(point) && !world.Map.TileAt(point).Ocean)
            { return true; }
        }
        return stacks.Count(slot) == 1;
    }

    private int FindUnit(int id)
    {
        var units = world.Entities.Units.Scanned;
        for (int slot = units.Length - 1; slot >= 0; slot--)
        {
            if (units[slot].Token.Occupied && units[slot].Token.Value == unchecked((uint)id))
            { return Eligible(slot) ? slot : -1; }
        }
        return -1;
    }

    private MapPoint? Drop(int slot, int recipient, bool move)
    {
        var unit = world.Entities.Units.Scanned[slot];
        var position = unit.Position;
        var map = world.Map;
        if (!move && map.CityOwner(position) == null && stacks.Count(slot) <= 1)
        { return position; }
        var domain = rules.Units[unit.Type.Value].Domain;
        foreach (var offset in MapNeighborhoods.Radius)
        {
            var point = Offset(position, offset);
            if (!map.Geometry.InBounds(point) || move && point == position)
            { continue; }
            var city = map.CityOwner(point);
            var owner = map.UnitOwner(point);
            if (city != recipient && owner != recipient && (city != null || owner != null))
            { continue; }
            bool ocean = map.TileAt(point).Ocean;
            if (domain == RuleDomain.Land && ocean || domain == RuleDomain.Sea && !ocean)
            { continue; }
            return point;
        }
        return null;
    }

    /// <summary>Each yielded companion must finish cargo deletion before the stack is read again.</summary>
    public IEnumerable<int> Units(int recipient, IEnumerable<int> ids)
    {
        foreach (int id in ids)
        {
            int slot = FindUnit(id);
            if (slot < 0)
            { continue; }
            var unit = world.Entities.Units.Scanned[slot];
            if (unit.Owner.Value == recipient)
            { continue; }
            if (rules.Units[unit.Type.Value].Domain == RuleDomain.Sea)
            {
                while (stacks.Count(slot) > 1)
                {
                    int companion = stacks.First(slot);
                    if (companion == slot)
                    { companion = stacks.Next(slot); }
                    int owner = world.Entities.Units.Scanned[companion].Owner.Value;
                    if (Drop(companion, owner, true) is { } point)
                    { stacks.Relocate(companion, point, false); }
                    else
                    { yield return companion; }
                }
            }
            if (Drop(slot, recipient, false) is not { } target)
            { continue; }
            cities.TransferUnit(slot, recipient, unit.Owner.Value);
            stacks.Relocate(slot, target, false);
            revelation.Reveal(slot, false);
        }
    }
}
