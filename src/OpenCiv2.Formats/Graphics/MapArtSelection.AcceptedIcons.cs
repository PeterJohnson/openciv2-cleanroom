using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

public sealed partial class MapArtSelection
{
    private static MapArtSelection? ApplyAcceptedIcons(MapArtSelection? baseline, ClassicAssetArchive archive)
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
        foreach (var binding in RuleIconBindings.All)
        { Add(binding.Kind, binding.Cell, binding.Key); }
        // S04's accepted family has no grid, radius, disorder or nuclear target.
        // Retain those P03 baseline selections.
        sources.Add(new("accepted/ICONS", archive.Identity));
        return new(images, colors, sources, diagnostics);

        void Add(ClassicAssetKind kind, int cell, string key)
        {
            var pixels = AcceptedPixels(snapshot, snapshot.Saved.Sprite(kind, cell));
            // S04 publishes a whole family even for a single-cell edit. Do not
            // displace named illustrations for unchanged installation symbols.
            if (images.TryGetValue(key, out var previous) && SameAppearance(previous.Pixels, pixels))
            { return; }
            images[key] = new(pixels) { ReplacesIcon = true };
        }

        static bool SameAppearance(RgbaImage left, RgbaImage right)
        {
            if (left.Width != right.Width || left.Height != right.Height)
            { return false; }
            var a = left.Pixels;
            var b = right.Pixels;
            for (int i = 0; i < a.Length; i += 4)
            {
                if (a[i + 3] == 0 && b[i + 3] == 0)
                { continue; }
                if (!a.Slice(i, 4).SequenceEqual(b.Slice(i, 4)))
                { return false; }
            }
            return true;
        }
    }
}
