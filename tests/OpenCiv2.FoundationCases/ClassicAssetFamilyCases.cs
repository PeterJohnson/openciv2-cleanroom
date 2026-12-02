using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ClassicIndexedSprite SolidAsset(byte color, int width = 1, int height = 1)
        => new(width, height, 7, Enumerable.Repeat(color, width * height).ToArray());
    private static ClassicAssetSheet SolidAssetSheet(byte color = 13)
        => new(Enumerable.Repeat(color, 640 * 480).ToArray(), Enumerable.Repeat(0x123456u, 256).ToArray());

    // S04 §11: bulk publication is distinct from immutable draft/snapshot references and disk output.
    private static void ClassicAssetFamilyImport()
    {
        var source = SolidAssetSheet();
        var imported = SolidAssetSheet(9);
        foreach (var kind in Enum.GetValues<ClassicAssetKind>())
        {
            var family = ClassicAssetFamily.Load(kind, source);
            var snapshot = family.Copy();
            int changed = family.ImportAll(kind, imported);
            Equal(ClassicAssetLayout.BulkCells(kind).Count(), changed);
            foreach (int cell in ClassicAssetLayout.BulkCells(kind))
            {
                Equal((byte)7, family.Sprite(kind, cell).Pixel(0, 0));
                Equal((byte)13, snapshot.Sprite(kind, cell).Pixel(0, 0));
            }
            if (kind == ClassicAssetKind.Cursor) { Equal((byte)13, family.Sprite(kind, 0).Pixel(0, 0)); }
            var other = kind == ClassicAssetKind.Unit ? ClassicAssetKind.City : ClassicAssetKind.Unit;
            Throws<ArgumentException>(() => family.ImportAll(other, imported));
        }
        var terrain = ClassicAssetFamily.Load(ClassicAssetKind.Terrain, source);
        Throws<ArgumentOutOfRangeException>(() => terrain.Sprite(ClassicAssetKind.Terrain, 11));
        Throws<ArgumentOutOfRangeException>(() => terrain.Replace(ClassicAssetKind.Terrain, 21, SolidAsset(42)));
        var cities = ClassicAssetFamily.Load(ClassicAssetKind.City, source);
        Throws<ArgumentOutOfRangeException>(() => cities.Sprite(ClassicAssetKind.Flag, 16));
        cities.ImportAll(ClassicAssetKind.Flag, imported);
        Equal((byte)13, cities.Sprite(ClassicAssetKind.City, 0).Pixel(0, 0));
        Equal((byte)7, cities.Sprite(ClassicAssetKind.Flag, 15).Pixel(0, 0));
        cities.Replace(ClassicAssetKind.City, 47, SolidAsset(44));
        Equal((byte)44, cities.Sprite(ClassicAssetKind.City, 47).Pixel(0, 0));
        Equal((byte)13, source.Pixel(529, 284));
        Equal((byte)9, imported.Pixel(529, 284));
    }

    private static void ClassicAssetMarkersAndBackdrops()
    {
        byte[] pixels = Enumerable.Repeat((byte)13, 640 * 480).ToArray();
        pixels[2] = 4; pixels[48] = 4; // two top markers: last wins
        pixels[2 * 640] = 4; pixels[15 * 640] = 4;
        pixels[1 * 640 + 575] = 9; pixels[50 * 640 + 575] = 9;
        var source = new ClassicAssetSheet(pixels, new uint[256]);
        Equal(new ArtPoint(47, 14), source.UnitMarker(0));
        Equal(new ArtPoint(0, 0), source.UnitMarker(1));
        Equal((byte)9, source.EditorBackdrop(true).Pixel(0, 0));
        Equal(48, source.EditorBackdrop(true).Height);
        Equal((byte)9, source.EditorBackdrop(false).Pixel(0, 0));
        Equal(32, source.EditorBackdrop(false).Height);
        var units = ClassicAssetFamily.Load(ClassicAssetKind.Unit, source);
        Equal(new ArtPoint(47, 14), units.UnitMarker(0));
        Equal(new ArtPoint(0, 0), units.UnitMarker(63));
        var snapshot = units.Copy();
        var imported = SolidAssetSheet(22); imported.PaintUnitMarker(0, 5, 3);
        units.ImportAll(ClassicAssetKind.Unit, imported);
        Equal(new ArtPoint(47, 14), units.UnitMarker(0)); // import-all never imports offsets
        units.ReplaceUnitMarker(0, new(8, 9)); units.ReplaceUnitMarker(63, new(47, 14));
        Equal(new ArtPoint(47, 14), snapshot.UnitMarker(0));
        Equal(new ArtPoint(0, 0), snapshot.UnitMarker(63));
        Throws<ArgumentOutOfRangeException>(() => units.ReplaceUnitMarker(64, default));
        Throws<ArgumentOutOfRangeException>(() => units.ReplaceUnitMarker(0, new(64, 0)));
        Throws<ArgumentOutOfRangeException>(() => units.ReplaceUnitMarker(0, new(0, 48)));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetFamily.Load(ClassicAssetKind.City, source).UnitMarker(0));
        var output = units.Compose(ClassicAssetKind.Unit, source, SolidAsset(7, 64, 48));
        Equal(new ArtPoint(8, 9), output.UnitMarker(0));
        Equal((byte)22, output.Pixel(521, 295)); // sprite62 is retained despite only 62 editable rules
        Equal(new ArtPoint(47, 14), source.UnitMarker(0));
        Equal((byte)22, units.Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0));
    }

    private static void ClassicAssetWriterScope()
    {
        var source = SolidAssetSheet(13);
        var icons = ClassicAssetFamily.Load(ClassicAssetKind.Technology, source);
        icons.Replace(ClassicAssetKind.Technology, 0, SolidAsset(40));
        icons.Replace(ClassicAssetKind.Building, 0, SolidAsset(41));
        icons.Replace(ClassicAssetKind.Cursor, 0, SolidAsset(42));
        icons.Replace(ClassicAssetKind.Explosion, 0, SolidAsset(43));
        var technology = icons.Compose(ClassicAssetKind.Technology, source);
        Equal((byte)40, technology.Pixel(343, 211));
        Equal((byte)13, technology.Pixel(343, 1)); Equal((byte)13, technology.Pixel(199, 256));
        foreach (var selected in new[] { ClassicAssetKind.Building, ClassicAssetKind.Cursor, ClassicAssetKind.Explosion })
        {
            var buildings = icons.Compose(selected, source, SolidAsset(50), SolidAsset(51));
            Equal((byte)13, buildings.Pixel(343, 211));
            Equal((byte)41, buildings.Pixel(343, 1)); Equal((byte)42, buildings.Pixel(199, 256));
            Equal((byte)43, buildings.Pixel(1, 356));
        }
        Equal((byte)13, source.Pixel(343, 211));
        Throws<ArgumentException>(() => icons.Compose(ClassicAssetKind.Unit, source));
        var cities = ClassicAssetFamily.Load(ClassicAssetKind.City, SolidAssetSheet(7));
        var cityOutput = cities.Compose(ClassicAssetKind.Flag, source, SolidAsset(50, 64, 48));
        Equal((byte)50, cityOutput.Pixel(1, 39)); Equal((byte)50, cityOutput.Pixel(334, 39));
        Equal((byte)50, cityOutput.Pixel(338, 423)); Equal((byte)7, cityOutput.Pixel(1, 425));
        Equal((byte)13, cityOutput.Pixel(121, 425)); // unused flag cells untouched
        Throws<ArgumentNullException>(() => cities.Compose(ClassicAssetKind.City, source));
        var terrain1 = ClassicAssetFamily.Load(ClassicAssetKind.Terrain, SolidAssetSheet(7));
        var land = terrain1.Compose(ClassicAssetKind.TerrainMiscellaneous, source, tileBackdrop: SolidAsset(51, 64, 32));
        Equal((byte)51, land.Pixel(1, 1)); Equal((byte)51, land.Pixel(131, 1)); Equal((byte)51, land.Pixel(196, 1));
        Equal((byte)13, land.Pixel(66, 1)); // unused terrain column retained
        Equal((byte)51, land.Pixel(456, 100)); Equal((byte)51, land.Pixel(521, 397));
        var terrain2 = ClassicAssetFamily.Load(ClassicAssetKind.Coast, SolidAssetSheet(7));
        var overlays = terrain2.Compose(ClassicAssetKind.Coast, source, tileBackdrop: SolidAsset(52, 64, 32));
        Equal((byte)52, overlays.Pixel(1, 67)); Equal((byte)52, overlays.Pixel(196, 331));
        Equal((byte)7, overlays.Pixel(1, 429)); Equal((byte)7, overlays.Pixel(463, 463));
        Equal(0x123456u, overlays.Color(10));
    }

    // Oversized live sprites overlap neighboring cells: real output pixels establish traversal order.
    private static void ClassicAssetWriterOrder()
    {
        var source = SolidAssetSheet();
        var icons = ClassicAssetFamily.Load(ClassicAssetKind.Technology, source);
        icons.Replace(ClassicAssetKind.Technology, 4, SolidAsset(41, 80, 50));
        icons.Replace(ClassicAssetKind.Technology, 1, SolidAsset(42, 80, 20));
        Equal((byte)42, icons.Compose(ClassicAssetKind.Technology, source).Pixel(416, 232));
        var cities = ClassicAssetFamily.Load(ClassicAssetKind.City, source);
        cities.Replace(ClassicAssetKind.City, 1, SolidAsset(43, 500, 48));
        Equal((byte)43, cities.Compose(ClassicAssetKind.City, source, SolidAsset(7)).Pixel(334, 39));
        var terrain = ClassicAssetFamily.Load(ClassicAssetKind.Terrain, source);
        terrain.Replace(ClassicAssetKind.Terrain, 22, SolidAsset(44, 80, 70));
        terrain.Replace(ClassicAssetKind.Terrain, 1, SolidAsset(45, 200, 32));
        Equal((byte)45, terrain.Compose(ClassicAssetKind.Terrain, source, tileBackdrop: SolidAsset(7)).Pixel(195, 34));
        var improvements = ClassicAssetFamily.Load(ClassicAssetKind.Terrain, source);
        improvements.Replace(ClassicAssetKind.TerrainMiscellaneous, 0, SolidAsset(46, 64, 5));
        var result = improvements.Compose(ClassicAssetKind.Terrain, SolidAssetSheet(20), tileBackdrop: SolidAsset(7));
        Equal((byte)46, result.Pixel(456, 104)); Equal((byte)20, result.Pixel(456, 105));
    }

    private static void ClassicAssetFileFallback()
    {
        var storage = new RuleExportStorage();
        byte[] bmp = AssetInputBmp(), gif = AssetInputGif();
        storage.Files["SCENARIO\\ICONS.BMP"] = bmp;
        storage.Files["SCENARIO\\ICONS.GIF"] = gif;
        storage.Files["HOME\\ICONS.GIF"] = gif;
        ClassicAssetSource Load() => ClassicAssetFile.Load(storage, ClassicAssetKind.Technology, "SCENARIO", "HOME", new uint[256]);
        var first = Load(); Equal("SCENARIO\\ICONS.BMP", first.Path); Equal(0, first.Diagnostics.Count);
        Sequence(new[] { "read:SCENARIO\\ICONS.BMP" }, storage.Calls);
        storage.Calls.Clear(); storage.Files["SCENARIO\\ICONS.BMP"] = gif; // suffix must match bytes
        var second = Load(); Equal("SCENARIO\\ICONS.GIF", second.Path); Equal(1, second.Diagnostics.Count);
        Sequence(new[] { "read:SCENARIO\\ICONS.BMP", "read:SCENARIO\\ICONS.GIF" }, storage.Calls);
        storage.Calls.Clear(); storage.Files["SCENARIO\\ICONS.GIF"] = gif[..^2];
        var third = Load(); Equal("HOME\\ICONS.GIF", third.Path); Equal(2, third.Diagnostics.Count);
        Sequence(new[] { "read:SCENARIO\\ICONS.BMP", "read:SCENARIO\\ICONS.GIF", "read:HOME\\ICONS.GIF" }, storage.Calls);
        Equal((byte)11, third.Sheet.Pixel(0, 0));
        storage.Files.Remove("HOME\\ICONS.GIF");
        Throws<InvalidDataException>(() => Load());
        Equal((byte)11, third.Sheet.Pixel(0, 0)); // failed load cannot consume previous sheet
        storage.FailRead = true; storage.Calls.Clear(); Throws<InvalidDataException>(() => Load()); Equal(3, storage.Calls.Count);
        storage.FailRead = false; storage.Calls.Clear();
        Throws<ArgumentException>(() => ClassicAssetFile.Load(storage, ClassicAssetKind.Unit, "bad\0", "HOME", new uint[256]));
        Throws<ArgumentException>(() => ClassicAssetFile.Load(storage, ClassicAssetKind.Unit, "SCENARIO", "HOME", new uint[255]));
        Equal(0, storage.Calls.Count);
    }

    private static void ClassicAssetFilePublication()
    {
        var storage = new RuleExportStorage();
        byte[] previous = AssetInputBmp(); storage.Files["SCENARIO\\ICONS.BMP"] = previous;
        storage.Files["SCENARIO\\ICONS.BAK"] = [17];
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Technology, SolidAssetSheet());
        family.Replace(ClassicAssetKind.Technology, 0, SolidAsset(41));
        var prepared = ClassicAssetFile.Prepare(storage, family, ClassicAssetKind.Technology, "SCENARIO", "HOME", new uint[256]);
        Equal("SCENARIO\\ICONS.BMP", prepared.Source); Equal(prepared.Source, prepared.Destination);
        BytesEqual(previous, storage.Files[prepared.Destination]);
        Equal((byte)41, ClassicAssetSheet.Decode(prepared.Bytes.ToArray(), new uint[256]).Pixel(343, 211));
        family.Replace(ClassicAssetKind.Technology, 0, SolidAsset(42));
        var exported = prepared.Bytes.ToArray(); exported.AsSpan().Clear();
        storage.FailWrite = true;
        Throws<IOException>(() => ClassicAssetFile.Publish(storage, prepared));
        BytesEqual(previous, storage.Files[prepared.Destination]);
        Equal((byte)42, family.Sprite(ClassicAssetKind.Technology, 0).Pixel(0, 0));
        storage.FailWrite = false; ClassicAssetFile.Publish(storage, prepared);
        Equal((byte)41, ClassicAssetSheet.Decode(storage.Files[prepared.Destination], new uint[256]).Pixel(343, 211));
        Equal((byte)17, storage.Files["SCENARIO\\ICONS.BAK"][0]);
        Equal(false, storage.Calls.Any(c => c.StartsWith("backup:", StringComparison.Ordinal)));
        storage.FailRead = true;
        Throws<InvalidDataException>(() => ClassicAssetFile.Prepare(storage, family, ClassicAssetKind.Technology, "SCENARIO", "HOME", new uint[256]));
        Equal((byte)42, family.Sprite(ClassicAssetKind.Technology, 0).Pixel(0, 0));
        var fallback = new RuleExportStorage(); fallback.Files["HOME/ICONS.GIF"] = AssetInputGif();
        var newFile = ClassicAssetFile.Prepare(fallback, family, ClassicAssetKind.Technology, "SCENARIO/", "HOME/", new uint[256]);
        Equal("HOME/ICONS.GIF", newFile.Source); Equal("SCENARIO/ICONS.BMP", newFile.Destination);
        ClassicAssetFile.Publish(fallback, newFile); Equal(true, fallback.Files.ContainsKey("SCENARIO/ICONS.BMP"));
    }
}
