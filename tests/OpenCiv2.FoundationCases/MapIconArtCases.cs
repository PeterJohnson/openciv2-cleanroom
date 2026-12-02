using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void ClassicMapIconArt()
    {
        // P03 §5's external ICONS layout, independently enumerated expected rectangles.
        var catalog = MapArtCatalog.Stock;
        string[] keys = [catalog.Overlays["selection"], catalog.Overlays["grid"], catalog.Overlays["cityRadius"],
            catalog.Disorder, .. catalog.Explosion];
        (int X, int Y, int W, int H)[] rects = [(199, 256, 64, 32), (199, 289, 64, 32), (248, 430, 64, 32), (166, 223, 30, 30),
            (1, 356, 32, 32), (34, 356, 32, 32), (67, 356, 32, 32), (100, 356, 32, 32),
            (133, 356, 32, 32), (166, 356, 32, 32), (199, 356, 32, 32), (232, 356, 32, 32)];
        byte[] pixels = Enumerable.Repeat((byte)7, 640 * 480).ToArray();
        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x100000u + (uint)i).ToArray();
        for (int i = 0; i < rects.Length; i++)
        {
            var (x, y, w, h) = rects[i];
            for (int row = 0; row < h; row++) { pixels.AsSpan((y + row) * 640 + x, w).Fill((byte)(20 + i)); }
            pixels[y * 640 + x] = 9; pixels[y * 640 + x + 1] = 7;
        }
        byte[] bmp = new ClassicAssetSheet(pixels, palette).EncodeBmp();
        var selected = MapArtSelection.Load(scenario: name => name == "ICONS.BMP" ? new MemoryStream(bmp) : null);
        for (int i = 0; i < keys.Length; i++)
        {
            var image = selected.Image(keys[i])!.Pixels;
            Equal((rects[i].W, rects[i].H), (image.Width, image.Height));
            Equal((byte)0, image.Pixels[3]); Equal((byte)0, image.Pixels[7]);
            BytesEqual(new byte[] { 16, 0, (byte)(20 + i), 255 }, image.Pixels.Slice(8, 4).ToArray());
            BytesEqual(new byte[] { 16, 0, (byte)(20 + i), 255 }, image.Pixels.Slice(image.Pixels.Length - 4, 4).ToArray());
        }
        Equal("scenario/ICONS.BMP", selected.Sources.Single().Source); Equal(0, selected.Diagnostics.Count);
        Equal(null, selected.Image(catalog.Nuclear[0])); Equal(null, selected.Image(catalog.Terrain[0].Body));
        byte[] gif = AssetInputGif();
        var fallback = MapArtSelection.Load(scenario: name => name.StartsWith("ICONS.", StringComparison.Ordinal) ? new MemoryStream([0]) : null,
            installation: name => name == "ICONS.GIF" ? new MemoryStream(gif) : null);
        Equal("installation/ICONS.GIF", fallback.Sources.Single().Source); Equal(2, fallback.Diagnostics.Count);
        Equal(32, fallback.Image(catalog.Explosion[7])!.Pixels.Width);
        Equal(null, MapArtSelection.Load().Image(catalog.Overlays["selection"]));
    }
    private static void AcceptedMapIconArt()
    {
        // S04 §§9–11: only cursor/explosion map targets belong to the accepted ICONS family.
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Explosion, SolidAssetSheet());
        for (int i = 0; i < 8; i++) { family.Replace(ClassicAssetKind.Explosion, i, new(1, 1, 9, [(byte)(20 + i)])); }
        family.Replace(ClassicAssetKind.Cursor, 0, new(4, 1, 9, [6, 7, 9, 254]));
        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x100000u + (uint)i).ToArray();
        var archive = new ClassicAssetArchive([new(family, palette)]);
        byte[] bmp = SolidAssetSheet(13).EncodeBmp();
        var baseline = MapArtSelection.Load(scenario: name => name is "ICONS.BMP" or "CITIES.BMP" ? new MemoryStream(bmp) : null);
        var catalog = MapArtCatalog.Stock; var selected = MapArtSelection.ApplyAccepted(baseline, archive)!;
        for (int i = 0; i < 8; i++) { BytesEqual(new byte[] { 16, 0, (byte)(20 + i), 255 }, selected.Image(catalog.Explosion[i])!.Pixels.Pixels.ToArray()); }
        BytesEqual(new byte[] { 16, 0, 6, 255, 16, 0, 7, 255, 0, 0, 0, 0, 16, 0, 254, 255 }, selected.Image(catalog.Overlays["selection"])!.Pixels.Pixels.ToArray());
        foreach (string key in new[] { catalog.Overlays["grid"], catalog.Overlays["cityRadius"], catalog.Disorder, catalog.Nuclear[0], catalog.Cities[0].Body })
        { Equal(true, ReferenceEquals(baseline.Image(key), selected.Image(key))); }
        Equal(baseline.Color(0, 0), selected.Color(0, 0)); Sequence(baseline.Diagnostics, selected.Diagnostics);
        Equal(new MapArtReceipt("accepted/ICONS", archive.Identity), selected.Sources.Last());
        Equal(true, ReferenceEquals(baseline, MapArtSelection.ApplyAccepted(baseline, ClassicAssetArchive.Empty)));
        var stock = MapArtSelection.ApplyAccepted(null, archive)!; Equal(null, stock.Image(catalog.Disorder)); Equal(null, stock.Image(catalog.Overlays["grid"]));
        family.Replace(ClassicAssetKind.Explosion, 0, new(50, 40, 7, Enumerable.Repeat((byte)13, 2000).ToArray())); palette[20] = 0;
        Equal((byte)20, selected.Image(catalog.Explosion[0])!.Pixels.Pixels[2]);
        var large = MapArtSelection.ApplyAccepted(null, new([new(family, palette)]))!.Image(catalog.Explosion[0])!.Pixels;
        Equal((50, 40, 8000), (large.Width, large.Height, large.Pixels.Length));
    }
}
