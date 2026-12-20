using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Formats;

/// <summary>Owned opaque adapter fields and their validity relative to the captured map.</summary>
public sealed record MapCompatibilityState(bool TilesBound, OwnedList<StoredTile> Tiles, StoredTile Fallback,
    bool RegionsBound, OwnedList<StoredRegionSummary>? Regions, OwnedList<StoredRegionSummary>? RetainedRegions);

/// <summary>Opaque tile fields follow a particular spatial allocation, including storage swaps.</summary>
public sealed class MapCompatibility
{
    private static readonly ConditionalWeakTable<object, StoredRegionSummary[]> retainedRegions = new();
    private readonly WeakReference<object> storage;
    private readonly WeakReference<object> regionStorage;
    private readonly StoredTile[] tiles;
    private StoredTile fallback;
    private readonly StoredRegionSummary[]? regions;

    public MapCompatibilityState Capture(MapStorage map) => new(BelongsTo(map), new(tiles), fallback, HasRegionsFor(map),
        regions is null ? null : new(regions), CaptureRetainedRegions(map));
    public static OwnedList<StoredRegionSummary>? CaptureRetainedRegions(MapStorage map)
        => retainedRegions.TryGetValue(map.RegionStorageIdentity, out var value) ? new(value) : null;
    public static void RestoreRetainedRegions(MapStorage map, OwnedList<StoredRegionSummary>? saved)
    {
        if (saved is not null && saved.Count != MapLimits.Regions)
        { throw new ArgumentException("Invalid retained map regions", nameof(saved)); }
        retainedRegions.Remove(map.RegionStorageIdentity);
        if (saved is not null)
        { retainedRegions.Add(map.RegionStorageIdentity, saved.ToArray()); }
    }
    public MapCompatibility(MapStorage map, MapCompatibilityState saved)
    {
        if (saved.TilesBound && saved.Tiles.Count != map.Tiles.Length || saved.Regions is not null && saved.Regions.Count != MapLimits.Regions)
        { throw new ArgumentException("Invalid opaque map snapshot", nameof(saved)); }
        storage = new(saved.TilesBound ? map.StorageIdentity : new object());
        regionStorage = new(saved.RegionsBound ? map.RegionStorageIdentity : new object());
        tiles = saved.Tiles.ToArray();
        fallback = saved.Fallback;
        regions = saved.Regions?.ToArray();
        RestoreRetainedRegions(map, saved.RetainedRegions);
    }

    public MapCompatibility(MapStorage map, IEnumerable<StoredTile>? imported = null, IEnumerable<StoredRegionSummary>? importedRegions = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        storage = new(map.StorageIdentity);
        regionStorage = new(map.RegionStorageIdentity);
        regions = importedRegions?.ToArray();
        if (regions is not null && regions.Length != MapLimits.Regions)
        {
            throw new ArgumentException($"Expected {MapLimits.Regions} regions", nameof(importedRegions));
        }

        tiles = imported?.ToArray() ?? new StoredTile[map.Tiles.Length];
        if (tiles.Length != map.Tiles.Length)
        {
            throw new ArgumentException("Imported tiles do not match allocated map", nameof(imported));
        }
        if (regions is not null)
        {
            retainedRegions.Remove(map.RegionStorageIdentity);
            retainedRegions.Add(map.RegionStorageIdentity, regions);
        }
        else if (retainedRegions.TryGetValue(map.RegionStorageIdentity, out var retained))
        {
            regions = retained;
        }
    }

    public bool BelongsTo(MapStorage map) => storage.TryGetTarget(out var original) &&
        ReferenceEquals(original, map.StorageIdentity);

    /// <summary>W02 retained terrain equality and whole-terrain replacement, bound to this allocation.</summary>
    public IGenerationTerrainMarkers GenerationMarkers(MapStorage map)
    {
        if (!BelongsTo(map))
        {
            throw new ArgumentException("Opaque tiles belong to a different map allocation", nameof(map));
        }
        return new GenerationMarkerAdapter(this, map);
    }

    private sealed class GenerationMarkerAdapter(MapCompatibility owner, MapStorage map) : IGenerationTerrainMarkers
    {
        public bool HasMarkers(int index) => (owner.Imported(map, index).TerrainFlags & 0x30) != 0;

        public void Clear(int index) => owner.Imported(map, index).TerrainFlags = 0;

        public void CopyFirstTileToFallback() => owner.Imported(map, null) = owner.Export(map, 0);
    }

    /// <summary>Clear imported opaque terrain flags when an operation replaces the whole terrain encoding.</summary>
    public void ClearTerrainMarkers(MapStorage map, MapPoint position) => Imported(map, map.Geometry.TileIndex(position)).TerrainFlags = 0;

    /// <summary>Apply a classic tile and retain opaque terrain and radius bits for the next export.</summary>
    public void ImportTile(MapStorage map, int index, StoredTile tile)
    {
        Imported(map, index) = tile;
        map.Tiles[index] = StateConversion.ToLive(tile);
    }

    public StoredTile Export(MapStorage map, int index) => StateConversion.PreserveOpaque(
        StateConversion.ToStored(map.Tiles[index]), Imported(map, index));

    public bool HasRegionsFor(MapStorage map) => regionStorage.TryGetTarget(out var original) &&
        ReferenceEquals(original, map.RegionStorageIdentity);

    public StoredRegionSummary ExportRegion(MapStorage map, int index)
    {
        if (!HasRegionsFor(map))
        {
            throw new ArgumentException("Opaque regions belong to a different regional storage", nameof(map));
        }

        var result = StateConversion.ToStored(map.Regions[index]);
        return regions is null ? result : result with { Retained = regions[index].Retained };
    }

    internal ref StoredTile Imported(MapStorage map, int? index)
    {
        if (!BelongsTo(map))
        {
            throw new ArgumentException("Opaque tiles belong to a different map allocation", nameof(map));
        }
        if (index is null)
        {
            return ref fallback;
        }
        return ref tiles[index.Value];
    }
}
