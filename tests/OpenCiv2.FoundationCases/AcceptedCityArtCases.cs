using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void AcceptedCityArt()
    {
        // P03 §5/S04 §11: accepted sprites replace bodies, not retained live markers.
        var family = ClassicAssetFamily.Load(ClassicAssetKind.City, SolidAssetSheet());
        for (int i = 0; i < 48; ++i) { family.Replace(ClassicAssetKind.City, i, new(1, 1, 9, [(byte)(10 + i)])); }
        for (int i = 0; i < 16; ++i) { family.Replace(ClassicAssetKind.Flag, i, new(1, 1, 9, [(byte)(100 + i)])); }
        for (int i = 0; i < 3; ++i) { family.Replace(ClassicAssetKind.CityMiscellaneous, i, new(1, 1, 9, [(byte)(150 + i)])); }
        family.Replace(ClassicAssetKind.CityMiscellaneous, 3, new(5, 1, 9, [6, 5, 7, 9, 254]));
        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x100000u + (uint)i).ToArray();
        var snapshot = new ClassicAssetSnapshot(family, palette);
        var archive = new ClassicAssetArchive([snapshot]);
        byte[] pixels = Enumerable.Repeat((byte)13, 640 * 480).ToArray();
        pixels[38 * 640 + 18] = pixels[38 * 640 + 24] = 4;
        pixels[43 * 640] = pixels[86 * 640] = 4;
        pixels[38 * 640 + 33] = pixels[79 * 640] = 3;
        pixels[429 * 640 + 4] = 33; pixels[429 * 640 + 7] = 34; pixels[423 * 640 + 1] = 35;
        byte[] bmp = new ClassicAssetSheet(pixels, palette).EncodeBmp();
        var baseline = MapArtSelection.Load(scenario: name => name == "CITIES.BMP" ? new MemoryStream(bmp) : null);
        var catalog = MapArtCatalog.Stock;
        var selected = MapArtSelection.ApplyAccepted(baseline, archive)!;
        int[] cells = [0, 24, 1, 25, 2, 26, 3, 27, 4, 28, 5, 29, 6, 30, 7, 31,
            8, 32, 9, 33, 10, 34, 11, 35, 12, 36, 13, 37, 14, 38, 15, 39,
            16, 40, 17, 41, 18, 42, 19, 43, 20, 44, 21, 45, 22, 46, 23, 47];
        for (int i = 0; i < cells.Length; ++i)
        {
            var city = selected.Image(catalog.Cities[i].Body)!;
            BytesEqual(new byte[] { 16, 0, (byte)(10 + cells[i]), 255 }, city.Pixels.Pixels.ToArray());
            Equal(baseline.Image(catalog.Cities[i].Body)!.Marker, city.Marker);
            Equal(baseline.Image(catalog.Cities[i].Body)!.Flag, city.Flag);
        }
        var first = selected.Image(catalog.Cities[0].Body)!;
        Equal(new ArtPoint(22, 32), first.Marker!.Value); Equal(new ArtPoint(32, 40), first.Flag!.Value);
        for (int i = 0; i < 8; ++i)
        {
            var faction = catalog.Factions[i];
            BytesEqual(new byte[] { 16, 0, (byte)(100 + 2 * i), 255 }, selected.Image(faction.BrightFlag)!.Pixels.Pixels.ToArray());
            BytesEqual(new byte[] { 16, 0, (byte)(101 + 2 * i), 255 }, selected.Image(faction.DarkFlag)!.Pixels.Pixels.ToArray());
            Equal(baseline.Color(i, 0), selected.Color(i, 0)); Equal(baseline.ShieldColors(i, 0), selected.ShieldColors(i, 0));
        }
        string[] misc = ["fortified", "fortress", "airbase"];
        for (int i = 0; i < misc.Length; ++i)
        { BytesEqual(new byte[] { 16, 0, (byte)(150 + i), 255 }, selected.Image(catalog.Improvements[misc[i]])!.Pixels.Pixels.ToArray()); }
        BytesEqual(new byte[] { 16, 0, 33, 255, 16, 0, 34, 255, 16, 0, 7, 255, 0, 0, 0, 0, 16, 0, 254, 255 },
            selected.Image(catalog.Factions[0].OccupiedAirbase)!.Pixels.Pixels.ToArray());
        Equal(0x100023u, selected.Color(0, 0));
        Equal(new MapArtReceipt("accepted/CITIES", archive.Identity), selected.Sources.Last());
        Equal(baseline.Sources.Count + 1, selected.Sources.Count); Sequence(baseline.Diagnostics, selected.Diagnostics);
        Equal(true, ReferenceEquals(baseline, MapArtSelection.ApplyAccepted(baseline, ClassicAssetArchive.Empty)));
        Equal(null, MapArtSelection.ApplyAccepted(null, ClassicAssetArchive.Empty));
        var stock = MapArtSelection.ApplyAccepted(null, archive)!;
        Equal(null, stock.Image(catalog.Cities[0].Body)!.Marker); Equal(null, stock.Image(catalog.Cities[0].Body)!.Flag);
        uint tint = catalog.Factions[0].Rgb;
        BytesEqual(new byte[] { (byte)(tint >> 16), (byte)(tint >> 8 & 255), (byte)(tint & 255), 255 },
            stock.Image(catalog.Factions[0].OccupiedAirbase)!.Pixels.Pixels[..4].ToArray());
        Equal(null, stock.Image(catalog.Units[0].Body)); Equal(null, stock.Image(catalog.Terrain[0].Body));
        family.Replace(ClassicAssetKind.City, 0, SolidAsset(7)); palette[10] = 0;
        Equal((byte)10, first.Pixels.Pixels[2]);
        var units = ClassicAssetFamily.Load(ClassicAssetKind.Unit, SolidAssetSheet(13));
        units.ReplaceUnitMarker(0, new(47, 14));
        var combined = MapArtSelection.ApplyAccepted(baseline, archive.With(new(units, palette)))!;
        Equal(new ArtPoint(47, 14), combined.Image(catalog.Units[0].Body)!.Marker!.Value);
        BytesEqual(first.Pixels.Pixels.ToArray(), combined.Image(catalog.Cities[0].Body)!.Pixels.Pixels.ToArray());
        Equal(baseline.Sources.Count + 2, combined.Sources.Count);
        family.Replace(ClassicAssetKind.City, 47, new(100, 70, 7, Enumerable.Repeat((byte)10, 7000).ToArray()));
        var large = MapArtSelection.ApplyAccepted(null, new([new(family, palette)]))!.Image(catalog.Cities[47].Body)!;
        Equal((100, 70, 28000), (large.Pixels.Width, large.Pixels.Height, large.Pixels.Pixels.Length));
        Throws<ArgumentNullException>(() => MapArtSelection.ApplyAccepted(baseline, null!));
    }
}
