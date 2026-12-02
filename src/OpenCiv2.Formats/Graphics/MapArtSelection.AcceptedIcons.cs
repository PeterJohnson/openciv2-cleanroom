using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

public sealed partial class MapArtSelection
{
    private static MapArtSelection? ApplyAcceptedMapIcons(MapArtSelection? baseline, ClassicAssetArchive archive)
    {
        if (archive.Family("ICONS") is not { } snapshot)
        { return baseline; }
        var images = baseline is null ? new Dictionary<string, MapImageOverride>(StringComparer.Ordinal) : new(baseline.images);
        var colors = baseline is null ? new Dictionary<int, FactionColors>() : new(baseline.colors);
        var sources = baseline is null ? new List<MapArtReceipt>() : baseline.Sources.ToList();
        var diagnostics = baseline is null ? new List<string>() : baseline.Diagnostics.ToList();
        var catalog = MapArtCatalog.Stock;
        Add(ClassicAssetKind.Cursor, 0, catalog.Overlays["selection"]);
        for (int i = 0; i < catalog.Explosion.Count; i++)
        { Add(ClassicAssetKind.Explosion, i, catalog.Explosion[i]); }
        // S04's accepted family has no grid, radius, disorder or nuclear target.
        // Retain those P03 baseline selections; technology/building UI is separate.
        sources.Add(new("accepted/ICONS", archive.Identity));
        return new(images, colors, sources, diagnostics);

        void Add(ClassicAssetKind kind, int cell, string key)
            => images[key] = new(AcceptedPixels(snapshot, snapshot.Saved.Sprite(kind, cell)));
    }
}
