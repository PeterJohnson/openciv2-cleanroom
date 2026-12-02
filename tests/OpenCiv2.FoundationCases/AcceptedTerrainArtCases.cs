using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void AcceptedGroundArt()
    {
        // S04 §11 targets; P03 §5 separately loaded blend/fog sprites stay retained.
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Terrain, SolidAssetSheet());
        foreach (int cell in ClassicAssetLayout.BulkCells(ClassicAssetKind.Terrain))
        { family.Replace(ClassicAssetKind.Terrain, cell, new(1, 1, 9, [(byte)(20 + cell)])); }
        for (int cell = 0; cell < 24; cell++)
        { family.Replace(ClassicAssetKind.TerrainMiscellaneous, cell, new(1, 1, 9, [(byte)(100 + cell)])); }
        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x100000u + (uint)i).ToArray();
        var archive = new ClassicAssetArchive([new(family, palette)]);
        byte[] bmp = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), palette).EncodeBmp();
        var baseline = MapArtSelection.Load(scenario: name => name is "TERRAIN1.BMP" or "TERRAIN2.BMP" or "CITIES.BMP" ? new MemoryStream(bmp) : null);
        var catalog = MapArtCatalog.Stock;
        var selected = MapArtSelection.ApplyAccepted(baseline, archive)!;
        for (int terrain = 0; terrain < 11; terrain++)
        {
            Pixel(catalog.Terrain[terrain].Body, 20 + terrain);
            Pixel(catalog.Terrain[terrain].FirstResource, 42 + terrain);
            Pixel(catalog.Terrain[terrain].SecondResource, 53 + terrain);
            foreach (string edge in catalog.Terrain[terrain].Edge) { Same(edge); }
        }
        string[] details = ["irrigation", "farmland", "mine", "pollution", "village"];
        int[] cells = [0, 1, 2, 3, 5];
        for (int i = 0; i < details.Length; i++) { Pixel(catalog.Improvements[details[i]], 100 + cells[i]); }
        Pixel(catalog.GrasslandShield, 104);
        for (int i = 0; i < 9; i++) { Pixel(catalog.Roads[i], 106 + i); Pixel(catalog.Rails[i], 115 + i); }
        Same(catalog.Fog); foreach (string edge in catalog.FogEdges) { Same(edge); }
        Same(catalog.Rivers[0]); Same(catalog.Cities[0].Body);
        Equal(baseline.ShieldColors(0, 0), selected.ShieldColors(0, 0)); Equal(baseline.Color(0, 0), selected.Color(0, 0));
        Sequence(baseline.Diagnostics, selected.Diagnostics);
        Equal(new MapArtReceipt("accepted/TERRAIN1", archive.Identity), selected.Sources.Last());
        Equal(true, ReferenceEquals(baseline, MapArtSelection.ApplyAccepted(baseline, ClassicAssetArchive.Empty)));
        var stock = MapArtSelection.ApplyAccepted(null, archive)!;
        Equal(null, stock.Image(catalog.Terrain[0].Edge[0])); Equal(null, stock.Image(catalog.Fog));
        family.Replace(ClassicAssetKind.Terrain, 0, SolidAsset(7)); palette[20] = 0;
        Pixel(catalog.Terrain[0].Body, 20);
        family.Replace(ClassicAssetKind.Terrain, 0, new(4, 1, 9, [6, 7, 9, 254]));
        var exact = MapArtSelection.ApplyAccepted(null, new([new(family, palette)]))!.Image(catalog.Terrain[0].Body)!.Pixels;
        BytesEqual(new byte[] { 16, 0, 6, 255, 16, 0, 7, 255, 0, 0, 0, 0, 16, 0, 254, 255 }, exact.Pixels.ToArray());
        family.Replace(ClassicAssetKind.TerrainMiscellaneous, 23, new(100, 70, 7, Enumerable.Repeat((byte)13, 7000).ToArray()));
        var large = MapArtSelection.ApplyAccepted(null, new([new(family, palette)]))!.Image(catalog.Rails[8])!.Pixels;
        Equal((100, 70, 28000), (large.Width, large.Height, large.Pixels.Length));
        void Pixel(string key, int index) => BytesEqual(new byte[] { 16, 0, (byte)index, 255 }, selected.Image(key)!.Pixels.Pixels.ToArray());
        void Same(string key) => Equal(true, ReferenceEquals(baseline.Image(key), selected.Image(key)));
    }
    private static void AcceptedOverlayArt()
    {
        // S04 coast cell order is variant*4+quarter; P03 uses four variant arrays.
        var family = ClassicAssetFamily.Load(ClassicAssetKind.TerrainOverlay, SolidAssetSheet());
        for (int cell = 0; cell < 68; cell++) { family.Replace(ClassicAssetKind.TerrainOverlay, cell, new(1, 1, 9, [(byte)(20 + cell)])); }
        for (int cell = 0; cell < 32; cell++) { family.Replace(ClassicAssetKind.Coast, cell, new(1, 1, 9, [(byte)(100 + cell)])); }
        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x100000u + (uint)i).ToArray();
        var archive = new ClassicAssetArchive([new(family, palette)]);
        byte[] bmp = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), palette).EncodeBmp();
        var baseline = MapArtSelection.Load(scenario: name => name is "TERRAIN1.BMP" or "TERRAIN2.BMP" ? new MemoryStream(bmp) : null);
        var catalog = MapArtCatalog.Stock; var selected = MapArtSelection.ApplyAccepted(baseline, archive)!;
        for (int i = 0; i < 16; i++)
        {
            Pixel(catalog.Rivers[i], 20 + i); Pixel(catalog.Relief[3][i], 36 + i);
            // Explicit existing contract deferral: do not guess which S04 bank is Hills.
            foreach (int type in new[] { 4, 5 }) { Equal(true, ReferenceEquals(baseline.Image(catalog.Relief[type][i]), selected.Image(catalog.Relief[type][i]))); }
        }
        for (int q = 0; q < 4; q++)
        {
            Pixel(catalog.Mouths[q], 84 + q);
            for (int variant = 0; variant < 8; variant++) { Pixel(catalog.Coasts[q].Variants[variant], 100 + variant * 4 + q); }
        }
        Equal(true, ReferenceEquals(baseline.Image(catalog.Terrain[0].Body), selected.Image(catalog.Terrain[0].Body)));
        Equal(baseline.Diagnostics.Count + 1, selected.Diagnostics.Count);
        Equal(true, selected.Diagnostics.Last().Contains("Hills/Mountains", StringComparison.Ordinal));
        Equal(new MapArtReceipt("accepted/TERRAIN2", archive.Identity), selected.Sources.Last());
        var stock = MapArtSelection.ApplyAccepted(null, archive)!;
        Equal(null, stock.Image(catalog.Relief[4][0])); Equal(null, stock.Image(catalog.Relief[5][0]));
        var combined = archive.With(new(ClassicAssetFamily.Load(ClassicAssetKind.Terrain, SolidAssetSheet(13)), palette))
            .With(new(ClassicAssetFamily.Load(ClassicAssetKind.City, SolidAssetSheet(14)), palette))
            .With(new(ClassicAssetFamily.Load(ClassicAssetKind.Unit, SolidAssetSheet(15)), palette));
        var all = MapArtSelection.ApplyAccepted(null, combined)!;
        Equal((byte)13, all.Image(catalog.Terrain[0].Body)!.Pixels.Pixels[2]);
        Equal((byte)14, all.Image(catalog.Cities[0].Body)!.Pixels.Pixels[2]); Equal((byte)15, all.Image(catalog.Units[0].Body)!.Pixels.Pixels[2]);
        Equal(4, all.Sources.Count); Equal(1, all.Diagnostics.Count);
        family.Replace(ClassicAssetKind.Coast, 0, SolidAsset(7)); palette[100] = 0; Pixel(catalog.Coasts[0].Variants[0], 100);
        void Pixel(string key, int index) => BytesEqual(new byte[] { 16, 0, (byte)index, 255 }, selected.Image(key)!.Pixels.Pixels.ToArray());
    }
}
