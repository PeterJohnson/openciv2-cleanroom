using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
namespace OpenCiv2.Core;

/// <summary>S03 §4 terrain commands. Separate from work completion and scenario ChangeTerrain.</summary>
public sealed class TerrainEditor(GameState world, RuleTables rules, Action<MapPoint>? clearTerrainMarkers = null)
{
    public WorldEditorTerrain? Inspect(MapPoint position, ulong revision = 0)
    {
        if (!world.Map.Allocated || !world.Map.Geometry.InBounds(position) || world.Map.CityOwner(position) is not null)
        {
            return null;
        }

        var tile = world.Map.TileAt(position);
        if ((int)tile.Terrain > 10)
        {
            return null;
        }

        List<EditorTerrainType> chain = [];
        if (!tile.Ocean)
        {
            int next = (int)tile.Terrain;
            var seen = new HashSet<int>();
            while (next >= 0)
            {
                // A malformed custom cycle cannot hang an inspection or publish a partial edit.
                if (next > 10 || !seen.Add(next))
                {
                    return null;
                }

                chain.Add(Type(next));
                next = (int)(rules.Terrain[next].Work?.Irrigation.Result ?? TerrainResult.NoResult);
            }
        }
        var features = tile.Features;
        var selected = EditorTerrainFeatures.None;
        if (features.HasFlag(MapFeatures.Irrigation))
        {
            selected |= EditorTerrainFeatures.Irrigation;
        }

        if (features.HasFlag(MapFeatures.Mine))
        {
            selected |= EditorTerrainFeatures.Mine;
        }

        if (features.HasFlag(MapFeatures.Road))
        {
            selected |= EditorTerrainFeatures.Road;
        }

        if (features.HasFlag(MapFeatures.Railroad))
        {
            selected |= EditorTerrainFeatures.Railroad;
        }

        if (features.HasFlag(MapFeatures.Fortification) && !tile.Airbase)
        {
            selected |= EditorTerrainFeatures.Fortress;
        }

        if (tile.Airbase)
        {
            selected |= EditorTerrainFeatures.Airbase;
        }

        if (features.HasFlag(MapFeatures.Pollution))
        {
            selected |= EditorTerrainFeatures.Pollution;
        }

        return new(revision, position, (int)tile.Terrain, tile.Ocean, selected, new(chain), new(Enumerable.Range(0, 11).Select(Type)));
        EditorTerrainType Type(int value)
        {
            string name = RuleText.Display(rules.Terrain[value].Identity.Name);
            return new(value, string.IsNullOrWhiteSpace(name) ? ((Terrain)value).ToString() : name);
        }
    }
    public ObjectEditResult Apply(TerrainWorldEdit edit)
    {
        var inspection = Inspect(edit.Position);
        if (inspection is null)
        {
            return ObjectEditResult.Unavailable;
        }

        if (!Enum.IsDefined(edit.Kind) || edit.Kind == TerrainWorldEditKind.Prepare && edit.Value != 0
            || edit.Kind == TerrainWorldEditKind.Features && (edit.Value < 0 || edit.Value > 127)
            || edit.Kind == TerrainWorldEditKind.Terrain && edit.Value is < 0 or > 10
            || inspection.Ocean && (edit.Kind != TerrainWorldEditKind.Terrain || edit.ChainTerrain is not null)
            || !inspection.Ocean && edit.ChainTerrain is { } chain && !inspection.Chain.Any(t => t.Value == chain))
        {
            return ObjectEditResult.InvalidChoice;
        }

        ref var tile = ref world.Map.TileAt(edit.Position);
        Terrain original = tile.Terrain;
        if (!inspection.Ocean)
        {
            clearTerrainMarkers?.Invoke(edit.Position);
            tile.Terrain = (Terrain)(edit.ChainTerrain ?? inspection.Chain[^1].Value);
            tile.ResourceSuppressed = false;
        }
        if (edit.Kind == TerrainWorldEditKind.Features)
        {
            var selected = (EditorTerrainFeatures)edit.Value;
            if (tile.Features.HasFlag(MapFeatures.Pollution))
            {
                world.Globals.PollutedTiles = unchecked((short)(world.Globals.PollutedTiles - 1));
            }

            MapFeatures features = tile.Features & MapFeatures.Unit;
            if (selected.HasFlag(EditorTerrainFeatures.Irrigation))
            {
                features |= MapFeatures.Irrigation;
            }

            if (selected.HasFlag(EditorTerrainFeatures.Mine))
            {
                features |= MapFeatures.Mine;
            }

            if (selected.HasFlag(EditorTerrainFeatures.Road))
            {
                features |= MapFeatures.Road;
            }

            if (selected.HasFlag(EditorTerrainFeatures.Railroad))
            {
                features |= MapFeatures.Road | MapFeatures.Railroad;
            }

            if (selected.HasFlag(EditorTerrainFeatures.Fortress))
            {
                features |= MapFeatures.Fortification;
            }

            if (selected.HasFlag(EditorTerrainFeatures.Airbase))
            {
                features |= MapFeatures.CitySite | MapFeatures.Fortification;
            }

            if (selected.HasFlag(EditorTerrainFeatures.Pollution))
            { features |= MapFeatures.Pollution; world.Globals.PollutedTiles = unchecked((short)(world.Globals.PollutedTiles + 1)); }
            tile.Features = features;
            for (int c = 1; c < EntityLimits.Civilizations; ++c)
            {
                if (tile.RevealedTo.Contains(c))
                {
                    MapKnowledge.Remember(world, c, edit.Position);
                }
            }
        }
        else if (edit.Kind == TerrainWorldEditKind.Terrain && edit.Value != (int)original)
        {
            clearTerrainMarkers?.Invoke(edit.Position);
            tile.Terrain = (Terrain)edit.Value;
            tile.ResourceSuppressed = false;
            if (tile.Ocean)
            {
                tile.River = false;
            }

            if (tile.Ocean || original == Terrain.Ocean)
            {
                byte region = 63;
                foreach (var offset in MapNeighborhoods.Directions)
                {
                    var neighbor = MapNeighborhoods.Offset(world.Map.Geometry, edit.Position, offset, world.Globals.Rules.FlatWorld);
                    if (world.Map.Geometry.InBounds(neighbor) && world.Map.TileAt(neighbor).Ocean == tile.Ocean)
                    {
                        region = Math.Min(region, world.Map.TileAt(neighbor).Region);
                    }
                }
                tile.Region = region;
            }
        }
        return ObjectEditResult.Applied;
    }
}
