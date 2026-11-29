using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

/// <summary>C01 local city deletion. Presentation owns closing/refreshing views; callers own civilization elimination.</summary>
public sealed partial class CityRemoval(GameState world, RuleTables rules, StackOperations stacks,
    UnitLoss loss, Action<CityTarget> removed)
{
    public void Delete(int slot)
    {
        foreach (var check in DeleteSteps(slot))
        { loss.CompleteCheck(check); }
    }

    internal IEnumerable<CivilizationCheck> DeleteSteps(int slot)
    {
        using var operation = BeginDelete(slot);
        while (!operation.Completed)
        {
            if (operation.Advance() is { } check)
            { yield return check; }
        }
    }

    private void FinishDeletion(int slot, CityTarget target, MapPoint position, int owner)
    {
        world.Entities.Cities.Storage[slot].Token = default;
        if (slot == world.Entities.Cities.End - 1)
        {
            world.Entities.Cities.SetEnd(world.Entities.Cities.End - 1);
            world.Globals.CityEnd = unchecked((short)world.Entities.Cities.End);
        }
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref var other = ref world.Entities.Cities.Storage[i];
            if (!other.Token.Occupied)
            {
                continue;
            }
            for (int route = unchecked((sbyte)other.RouteCount) - 1; route >= 0; --route)
            {
                if ((other.RoutePartners[route]?.Value ?? -1) == slot)
                {
                    TradeRoutes.Remove(world, new((ushort)i), route);
                }
            }
        }
        for (int i = 0; i < RuleLimits.Wonders; ++i)
        {
            if (world.Globals.WonderCity[i] == slot)
            {
                world.Globals.WonderCity[i] = BuildingQueries.Destroyed;
            }
        }
        CivilizationSet nearbyOwners = default;
        world.Map.TileAt(position).Features &= ~MapFeatures.CitySite;
        for (int i = 0; i < MapNeighborhoods.Radius.Length; ++i)
        {
            var point = MapNeighborhoods.Offset(world.Map.Geometry, position, MapNeighborhoods.Radius[i], world.Globals.Rules.FlatWorld);
            if (!world.Map.Geometry.InBounds(point) || world.Map.TileAt(point).Ocean)
            {
                continue;
            }
            ref var tile = ref world.Map.TileAt(point);
            tile.Fertility = (byte)(8 + tile.Fertility % 8);
            if (i <= 20)
            {
                if (tile.Claimant == owner)
                {
                    tile.Claimant = 0;
                }
                if (world.Map.CityOrUnitOwner(point) is > 0 and < EntityLimits.Civilizations and var other && other != owner)
                {
                    nearbyOwners = nearbyOwners.With(other);
                }
            }
        }
        if (nearbyOwners.Count != 0)
        {
            for (int current = stacks.FirstAt(position); current >= 0; current = stacks.Next(current))
            {
                ref var unit = ref world.Entities.Units.Storage[current];
                unit.Visibility = unit.Visibility.Union(nearbyOwners);
            }
        }
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            if (world.Entities.Cities.Storage[i].Token.Occupied)
            {
                CityArea.Refresh(world, new((ushort)i));
            }
        }
        removed(target);
        world.CityDeletionActive = false;
    }

    /// <summary>C01 deletion scans all supported units; C09 capture passes its retained old owner.</summary>
    internal IEnumerable<CivilizationCheck> SupportedUnitSteps(int slot, int? oldOwner = null)
    {
        using var operation = BeginSupportedUnits(slot, oldOwner);
        while (!operation.Completed)
        {
            if (operation.Advance() is { } check)
            { yield return check; }
        }
    }
}
