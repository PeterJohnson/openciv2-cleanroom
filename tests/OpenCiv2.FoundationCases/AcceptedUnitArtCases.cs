using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void AcceptedUnitArt()
    {
        // S04 accepted sprites retain their own key and extent; P03 consumes owned RGBA.
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit, SolidAssetSheet());
        family.Replace(ClassicAssetKind.Unit, 0, new(3, 1, 9, [7, 9, 254]));
        family.ReplaceUnitMarker(0, new(47, 14));
        family.Replace(ClassicAssetKind.Unit, 62, new(100, 70, 7, Enumerable.Repeat((byte)13, 7000).ToArray()));
        family.ReplaceUnitMarker(62, new(12, 13));
        family.ReplaceUnitMarker(63, new(63, 47));
        uint[] palette = new uint[256]; palette[7] = 0x123456; palette[254] = 0xabcdef; palette[13] = 0xabcdef;
        var archive = new ClassicAssetArchive([new(family, palette)]);
        byte[] bmp = SolidAssetSheet().EncodeBmp();
        var baseline = MapArtSelection.Load(scenario: name => name.EndsWith(".BMP", StringComparison.OrdinalIgnoreCase) ? new MemoryStream(bmp) : null);
        var selected = MapArtSelection.ApplyAcceptedUnits(baseline, archive)!;
        var image = selected.Image("unit/0")!;
        Equal((3, 1), (image.Pixels.Width, image.Pixels.Height));
        BytesEqual(new byte[] { 0x12, 0x34, 0x56, 255, 0, 0, 0, 0, 0xab, 0xcd, 0xef, 255 }, image.Pixels.Pixels.ToArray());
        Equal(new ArtPoint(47, 14), image.Marker!.Value);
        var leader = selected.Image(MapArtCatalog.Stock.Leader.Body)!;
        Equal((100, 70), (leader.Pixels.Width, leader.Pixels.Height)); Equal(new ArtPoint(12, 13), leader.Marker!.Value);
        Equal(true, ReferenceEquals(baseline.Image(MapArtCatalog.Stock.Shield), selected.Image(MapArtCatalog.Stock.Shield)));
        Equal(true, ReferenceEquals(baseline.Image(MapArtCatalog.Stock.Terrain[0].Body), selected.Image(MapArtCatalog.Stock.Terrain[0].Body)));
        Equal(baseline.ShieldColors(1, 0x1234), selected.ShieldColors(1, 0x1234));
        Equal(baseline.Sources.Count + 1, selected.Sources.Count);
        Equal(new MapArtReceipt("accepted/UNITS", archive.Identity), selected.Sources.Last());
        Equal(true, baseline.Diagnostics.SequenceEqual(selected.Diagnostics));
        palette[7] = 0; family.Replace(ClassicAssetKind.Unit, 0, SolidAsset(7));
        Equal((byte)0x12, image.Pixels.Pixels[0]);
        Equal(true, ReferenceEquals(baseline, MapArtSelection.ApplyAcceptedUnits(baseline, ClassicAssetArchive.Empty)));
        Equal(null, MapArtSelection.ApplyAcceptedUnits(null, ClassicAssetArchive.Empty));
        var cities = new ClassicAssetArchive([new(ClassicAssetFamily.Load(ClassicAssetKind.City, SolidAssetSheet()), palette)]);
        Equal(true, ReferenceEquals(baseline, MapArtSelection.ApplyAcceptedUnits(baseline, cities)));
        Equal(null, MapArtSelection.ApplyAcceptedUnits(null, archive)!.Image(MapArtCatalog.Stock.Terrain[0].Body));
        Throws<ArgumentNullException>(() => MapArtSelection.ApplyAcceptedUnits(baseline, null!));
    }
}
