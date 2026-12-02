using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

public sealed partial class MapArtSelection
{
    private static MapArtSelection? ApplyAcceptedTerrain(MapArtSelection? baseline, ClassicAssetArchive archive)
    {
        var ground = archive.Family("TERRAIN1");
        var overlays = archive.Family("TERRAIN2");
        if (ground is null && overlays is null)
        { return baseline; }
        var images = baseline is null ? new Dictionary<string, MapImageOverride>(StringComparer.Ordinal) : new(baseline.images);
        var colors = baseline is null ? new Dictionary<int, FactionColors>() : new(baseline.colors);
        var sources = baseline is null ? new List<MapArtReceipt>() : baseline.Sources.ToList();
        var diagnostics = baseline is null ? new List<string>() : baseline.Diagnostics.ToList();
        var catalog = MapArtCatalog.Stock;
        if (ground is not null)
        {
            for (int i = 0; i < catalog.Terrain.Count; i++)
            {
                var terrain = catalog.Terrain[i];
                Add(ground, ClassicAssetKind.Terrain, i, terrain.Body);
                Add(ground, ClassicAssetKind.Terrain, i + 22, terrain.FirstResource);
                Add(ground, ClassicAssetKind.Terrain, i + 33, terrain.SecondResource);
            }
            // P03 §5 builds blends and fog from separate masks at load time. S04 §11
            // replaces the listed live targets only, without rebuilding those sprites.
            string[] details = [catalog.Improvements["irrigation"], catalog.Improvements["farmland"],
                catalog.Improvements["mine"], catalog.Improvements["pollution"], catalog.GrasslandShield,
                catalog.Improvements["village"]];
            for (int i = 0; i < details.Length; i++)
            { Add(ground, ClassicAssetKind.TerrainMiscellaneous, i, details[i]); }
            for (int i = 0; i < catalog.Roads.Count; i++)
            {
                Add(ground, ClassicAssetKind.TerrainMiscellaneous, i + 6, catalog.Roads[i]);
                Add(ground, ClassicAssetKind.TerrainMiscellaneous, i + 15, catalog.Rails[i]);
            }
            sources.Add(new("accepted/TERRAIN1", archive.Identity));
        }
        if (overlays is not null)
        {
            for (int i = 0; i < catalog.Rivers.Count; i++)
            {
                Add(overlays, ClassicAssetKind.TerrainOverlay, i, catalog.Rivers[i]);
                Add(overlays, ClassicAssetKind.TerrainOverlay, i + 16, catalog.Relief[3][i]);
            }
            for (int q = 0; q < catalog.Mouths.Count; q++)
            {
                Add(overlays, ClassicAssetKind.TerrainOverlay, q + 64, catalog.Mouths[q]);
                for (int variant = 0; variant < catalog.Coasts[q].Variants.Count; variant++)
                { Add(overlays, ClassicAssetKind.Coast, variant * 4 + q, catalog.Coasts[q].Variants[variant]); }
            }
            // P03 assigns Hills/Mountains to banks 32/48; S04 assigns Mountains/Hills.
            // Until that existing contract question is resolved, retain both baselines.
            diagnostics.Add("Accepted TERRAIN2 keeps baseline connected Hills/Mountains: the P03/S04 bank mapping remains unresolved.");
            sources.Add(new("accepted/TERRAIN2", archive.Identity));
        }
        return new(images, colors, sources, diagnostics);

        void Add(ClassicAssetSnapshot snapshot, ClassicAssetKind kind, int cell, string key)
            => images[key] = new(AcceptedPixels(snapshot, snapshot.Saved.Sprite(kind, cell)));
    }
}
