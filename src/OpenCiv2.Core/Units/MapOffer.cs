using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>W03 directional offers. The post-scan cursor, including its out-of-map Y, is significant.</summary>
public static class MapOffer
{
    public static void Give(GameState world, int recipient, int donor, int kind)
    {
        MapKnowledge.RequireLocal(world);
        var map = world.Map;
        for (int i = 0; i < map.Geometry.Area; i++)
        {
            ref var tile = ref map.Tiles[i];
            ref var memory = ref map.RememberedLayer(recipient)[i];
            ref var source = ref map.RememberedLayer(donor)[i];
            if (!tile.RevealedTo.Contains(donor))
            { continue; }
            var point = map.Geometry.Coordinates(i);
            if (!tile.RevealedTo.Contains(recipient))
            {
                memory = default;
                world.NetworkMovement?.Remember(point, recipient, memory);
                MapKnowledge.Explore(world, recipient, point);
            }
            if (kind != 0)
            { continue; }
            var pollution = ((memory & source) | ((memory | source) & tile.Features)) & MapFeatures.Pollution;
            memory = (memory & ~MapFeatures.Pollution) | pollution;
            world.NetworkMovement?.Remember(point, recipient, memory);
            memory |= tile.Features & source;
            world.NetworkMovement?.Remember(point, recipient, memory);
        }

        void Neighborhood(MapPoint position)
        {
            if (!map.Geometry.InBounds(position))
            { return; }
            var known = map.TileAt(position).RevealedTo;
            if (known.Contains(recipient) && known.Contains(donor))
            { return; }
            var cursor = new MapPoint(map.Geometry.Height % 2, map.Geometry.Height);
            foreach (var offset in MapNeighborhoods.City)
            {
                var point = MapNeighborhoods.Offset(map.Geometry, cursor, offset, world.Globals.Rules.FlatWorld);
                if (!map.Geometry.InBounds(point))
                { continue; }
                MapKnowledge.Explore(world, recipient, point);
                MapKnowledge.Explore(world, donor, point);
            }
        }

        if (kind == 0)
        {
            foreach (ref var unit in world.Entities.Units.Scanned)
            {
                if (!unit.Token.Occupied || !unit.Visibility.Contains(donor) && unit.Owner.Value != donor)
                { continue; }
                unit.Visibility = unit.Visibility.With(recipient);
                Neighborhood(unit.Position);
            }
        }
        if (kind is 0 or 1)
        {
            foreach (ref var city in world.Entities.Cities.Scanned)
            {
                if (!city.Token.Occupied || !city.KnownTo.Contains(donor) && city.Owner.Value != donor)
                { continue; }
                city.RememberedSize[recipient] = city.Owner.Value == donor ? unchecked((byte)city.Size) : city.RememberedSize[donor];
                city.KnownTo = city.KnownTo.With(recipient);
                Neighborhood(city.Position);
            }
        }
        world.FlushTileBatch?.Invoke();
    }
}
