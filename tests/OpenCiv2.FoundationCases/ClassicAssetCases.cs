using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S04 §9: specification-derived boundary cells, including split grids and coast ordering.
    private static void ClassicAssetRectangles()
    {
        (ClassicAssetKind Kind, int Cell, ClassicAssetRectangle Rectangle)[] examples =
        [
            (ClassicAssetKind.Technology, 0, new(343, 211, 36, 20)),
            (ClassicAssetKind.Technology, 4, new(380, 211, 36, 20)),
            (ClassicAssetKind.Technology, 19, new(491, 274, 36, 20)),
            (ClassicAssetKind.City, 23, new(196, 284, 64, 48)),
            (ClassicAssetKind.City, 24, new(334, 39, 64, 48)),
            (ClassicAssetKind.City, 47, new(529, 284, 64, 48)),
            (ClassicAssetKind.CityMiscellaneous, 3, new(338, 423, 64, 48)),
            (ClassicAssetKind.Flag, 16, new(121, 425, 14, 22)),
            (ClassicAssetKind.Flag, 17, new(121, 448, 14, 22)),
            (ClassicAssetKind.Building, 37, new(528, 85, 36, 20)),
            (ClassicAssetKind.Building, 38, new(343, 106, 36, 20)),
            (ClassicAssetKind.Building, 65, new(565, 169, 36, 20)),
            (ClassicAssetKind.Cursor, 0, new(199, 256, 64, 32)),
            (ClassicAssetKind.Explosion, 7, new(232, 356, 32, 32)),
            (ClassicAssetKind.Terrain, 10, new(1, 331, 64, 32)),
            (ClassicAssetKind.Terrain, 11, new(66, 1, 64, 32)),
            (ClassicAssetKind.Terrain, 43, new(196, 331, 64, 32)),
            (ClassicAssetKind.TerrainOverlay, 7, new(456, 67, 64, 32)),
            (ClassicAssetKind.TerrainOverlay, 8, new(1, 100, 64, 32)),
            (ClassicAssetKind.TerrainOverlay, 16, new(1, 133, 64, 32)),
            (ClassicAssetKind.TerrainOverlay, 63, new(456, 298, 64, 32)),
            (ClassicAssetKind.TerrainOverlay, 64, new(1, 331, 64, 32)),
            (ClassicAssetKind.TerrainOverlay, 67, new(196, 331, 64, 32)),
            (ClassicAssetKind.Coast, 0, new(1, 429, 32, 16)),
            (ClassicAssetKind.Coast, 1, new(34, 463, 32, 16)),
            (ClassicAssetKind.Coast, 2, new(1, 446, 32, 16)),
            (ClassicAssetKind.Coast, 3, new(1, 463, 32, 16)),
            (ClassicAssetKind.Coast, 31, new(463, 463, 32, 16)),
            (ClassicAssetKind.TerrainMiscellaneous, 5, new(456, 265, 64, 32)),
            (ClassicAssetKind.TerrainMiscellaneous, 6, new(1, 364, 64, 32)),
            (ClassicAssetKind.TerrainMiscellaneous, 23, new(521, 397, 64, 32)),
            (ClassicAssetKind.Unit, 62, new(521, 295, 64, 48))
        ];
        foreach (var (kind, cell, rectangle) in examples) { Equal(rectangle, ClassicAssetLayout.Cell(kind, cell)); }
        int[] counts = [20, 48, 4, 18, 66, 1, 8, 44, 68, 32, 24, 63];
        foreach (var kind in Enum.GetValues<ClassicAssetKind>())
        {
            Equal(counts[(int)kind], ClassicAssetLayout.Count(kind));
            var cells = Enumerable.Range(0, ClassicAssetLayout.Count(kind)).Select(i => ClassicAssetLayout.Cell(kind, i)).ToArray();
            Equal(cells.Length, cells.Distinct().Count());
            Equal(true, cells.All(r => r.X > 0 && r.Y > 0 && r.X + r.Width <= 640 && r.Y + r.Height <= 480));
            Throws<ArgumentOutOfRangeException>(() => ClassicAssetLayout.Cell(kind, -1));
            Throws<ArgumentOutOfRangeException>(() => ClassicAssetLayout.Cell(kind, cells.Length));
        }
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetLayout.Count((ClassicAssetKind)99));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetLayout.SheetName((ClassicAssetKind)99));
        Equal("ICONS", ClassicAssetLayout.SheetName(ClassicAssetKind.Technology));
        Equal("CITIES", ClassicAssetLayout.SheetName(ClassicAssetKind.Flag));
        Equal("TERRAIN1", ClassicAssetLayout.SheetName(ClassicAssetKind.TerrainMiscellaneous));
        Equal("TERRAIN2", ClassicAssetLayout.SheetName(ClassicAssetKind.Coast));
        Equal("UNITS", ClassicAssetLayout.SheetName(ClassicAssetKind.Unit));
    }

    private static void ClassicAssetBulkSelections()
    {
        Equal("0,22,33,1,23,34,2,24,35,3,25,36,4,26,37,5,27,38,6,28,39,7,29,40,8,30,41,9,31,42,10,32,43",
            string.Join(',', ClassicAssetLayout.BulkCells(ClassicAssetKind.Terrain)));
        Equal("0,16,32,48,1,17,33,49", string.Join(',', ClassicAssetLayout.BulkCells(ClassicAssetKind.TerrainOverlay).Take(8)));
        Equal("15,31,47,63,64,65,66,67", string.Join(',', ClassicAssetLayout.BulkCells(ClassicAssetKind.TerrainOverlay).TakeLast(8)));
        Equal("0,1,2,3,4,5,6,15,7,16,8,17,9,18,10,19,11,20,12,21,13,22,14,23",
            string.Join(',', ClassicAssetLayout.BulkCells(ClassicAssetKind.TerrainMiscellaneous)));
        Equal(0, ClassicAssetLayout.BulkCells(ClassicAssetKind.Cursor).Count());
        Equal(15, ClassicAssetLayout.BulkCells(ClassicAssetKind.Flag).Last());
        Equal(62, ClassicAssetLayout.BulkCells(ClassicAssetKind.Unit).Last());
        foreach (var kind in Enum.GetValues<ClassicAssetKind>())
        {
            var cells = ClassicAssetLayout.BulkCells(kind).ToArray();
            Equal(cells.Length, cells.Distinct().Count());
            Equal(true, cells.All(i => i >= 0 && i < ClassicAssetLayout.Count(kind)));
        }
    }

    // Authored nominal BMP input, deliberately independent of the new encoder.
    private static byte[] AssetInputBmp()
    {
        byte[] bytes = new byte[308278];
        "BM"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10), 1078);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), 640);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), 480);
        bytes[26] = 1; bytes[28] = 8;
        for (int i = 0; i < 256; i++)
        { bytes[54 + 4 * i] = (byte)i; bytes[55 + 4 * i] = 20; bytes[56 + 4 * i] = 30; }
        bytes.AsSpan(1078).Fill(3);
        bytes[1078] = 0; // lower left
        bytes[1078 + 479 * 640] = 255; // upper left, logical palette9
        bytes[1078 + 478 * 640 + 1] = 253; // unit0 top-left, logical key7
        bytes[1078 + 478 * 640 + 2] = 255; // unit0 transparent normalization
        return bytes;
    }

    private static void ClassicAssetSheetImport()
    {
        // P03 Appendix B's true-color-host palette, before a source sheet is read.
        var fallback = ClassicAssetPalette.Create();
        Sequence(new uint[] { 0, 0x800000, 0x008000, 0x808000, 0x000080, 0x800080, 0x008080, 0xc0c0c0, 0xc0dcc0, 0xa4c8f0 }, fallback.Take(10));
        Sequence(new uint[] { 0xfffbf0, 0xa0a0a4, 0x808080, 0xff0000, 0x00ff00, 0xffff00, 0x0000ff, 0xff00ff, 0x00ffff, 0xffffff }, fallback.Skip(246));
        Equal(true, fallback.Skip(10).Take(236).All(c => c == 0));
        fallback[0] = 1; Equal(0u, ClassicAssetPalette.Create()[0]);
        var initialized = ClassicAssetSheet.Decode(AssetInputBmp(), fallback);
        foreach (int i in Enumerable.Range(0, 10).Concat(Enumerable.Range(202, 54)))
        { Equal(fallback[i], initialized.Color((byte)i)); }
        uint[] palette = Enumerable.Repeat(0x123456u, 256).ToArray();
        byte[] bytes = AssetInputBmp();
        var sheet = ClassicAssetSheet.Decode(bytes, palette);
        palette[10] = 0;
        bytes.AsSpan().Clear();
        Equal((byte)9, sheet.Pixel(0, 0));
        Equal((byte)10, sheet.Pixel(0, 479));
        Equal(0x1e1400u, sheet.Color(10));
        Equal(0x1e14bfu, sheet.Color(201));
        Equal(0x123456u, sheet.Color(202));
        Equal(0x123456u, sheet.Color(7));
        var sprite = sheet.Extract(ClassicAssetKind.Unit, 0);
        Equal((byte)7, sprite.Key);
        Equal((byte)7, sprite.Pixel(0, 0));
        Equal((byte)7, sprite.Pixel(1, 0));
        Equal((byte)13, sprite.Pixel(2, 0));
        Equal((byte)9, sheet.Pixel(2, 1)); // extracting never rewrites the sheet
        var pixels = new byte[64 * 48]; sprite.CopyPixels(pixels); pixels[2] = 0;
        Equal((byte)13, sprite.Pixel(2, 0));
        bytes = AssetInputBmp(); bytes[46] = 2;
        var shortPalette = ClassicAssetSheet.Decode(bytes, palette);
        Equal(0x1e1401u, shortPalette.Color(11));
        Equal(0x123456u, shortPalette.Color(12));
        bytes = AssetInputBmp();
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), -480);
        Equal((byte)10, ClassicAssetSheet.Decode(bytes, palette).Pixel(0, 0));
        Throws<InvalidDataException>(() => ClassicAssetSheet.Decode(bytes.AsSpan(0, 100), palette));
        Throws<InvalidDataException>(() => ClassicAssetSheet.Decode(bytes.AsSpan(0, bytes.Length - 1), palette));
        bytes[47] = 2;
        Throws<InvalidDataException>(() => ClassicAssetSheet.Decode(bytes, palette));
        Throws<ArgumentException>(() => ClassicAssetSheet.Decode(AssetInputBmp(), new uint[255]));
        Throws<ArgumentException>(() => new ClassicIndexedSprite(2, 2, 7, [1]));
        Throws<ArgumentOutOfRangeException>(() => sprite.Pixel(-1, 0));
        Throws<ArgumentOutOfRangeException>(() => sheet.Pixel(640, 0));
    }

    private static void ClassicAssetSheetGif()
    {
        byte[] bytes = AssetInputGif();
        var sheet = ClassicAssetSheet.Decode(bytes, Enumerable.Repeat(0xabcdefu, 256).ToArray());
        Equal((byte)11, sheet.Pixel(0, 0)); Equal((byte)11, sheet.Pixel(639, 479));
        Equal(0x0a141eu, sheet.Color(10)); Equal(0x28323cu, sheet.Color(11));
        Equal(0xabcdefu, sheet.Color(12));
        Throws<InvalidDataException>(() => ClassicAssetSheet.Decode(bytes[..^2], new uint[256]));
    }

    private static byte[] AssetInputGif()
    {
        // GIF89a: two colors, one complete constant-color frame. Clear before each literal
        // keeps all codes three bits wide, avoiding reliance on our decoder's dictionary builder.
        using var stream = new MemoryStream();
        stream.Write("GIF89a"u8);
        stream.Write([128, 2, 224, 1, 128, 0, 0, 10, 20, 30, 40, 50, 60]);
        stream.Write([44, 0, 0, 0, 0, 128, 2, 224, 1, 0, 2]);
        var codes = new List<byte>();
        int pending = 0, bits = 0;
        void Code(int value)
        {
            pending |= value << bits; bits += 3;
            if (bits >= 8) { codes.Add((byte)(pending & 255)); pending >>= 8; bits -= 8; }
        }
        for (int i = 0; i < 640 * 480; i++) { Code(4); Code(1); }
        Code(5); if (bits != 0) { codes.Add((byte)pending); }
        for (int i = 0; i < codes.Count; i += 255)
        {
            int length = Math.Min(255, codes.Count - i);
            stream.WriteByte((byte)length); stream.Write(codes.GetRange(i, length).ToArray());
        }
        stream.Write([0, 59]);
        return stream.ToArray();
    }

    private static void ClassicAssetSheetPainting()
    {
        var sheet = ClassicAssetSheet.Decode(AssetInputBmp(), new uint[256]);
        var original = sheet.Copy();
        var sprite = new ClassicIndexedSprite(2, 2, 7, [7, 19, 20, 7]);
        var backdrop = new ClassicIndexedSprite(3, 2, 8, [30, 31, 32, 33, 8, 35]);
        sheet.Paint(ClassicAssetKind.Unit, 0, sprite, backdrop);
        Equal((byte)30, sheet.Pixel(1, 1)); Equal((byte)19, sheet.Pixel(2, 1));
        Equal((byte)20, sheet.Pixel(1, 2)); Equal((byte)7, sheet.Pixel(2, 2));
        Equal((byte)32, sheet.Pixel(3, 1)); // backdrop keeps its own extent
        Equal((byte)13, sheet.Pixel(4, 1)); // no fill to nominal 64×48 cell
        Equal((byte)9, original.Pixel(2, 1));
        Equal((byte)19, sprite.Pixel(1, 0));
        sheet.PaintUnitMarker(0, 47, 14);
        Equal((byte)4, sheet.Pixel(48, 0)); Equal((byte)8, sheet.Pixel(47, 0));
        Equal((byte)4, sheet.Pixel(0, 15)); Equal((byte)8, sheet.Pixel(0, 14));
        Equal((byte)9, sheet.Pixel(0, 0)); // corner isn't a marker run
        Equal((byte)13, sheet.Pixel(65, 0));
        var before = sheet.EncodeBmp();
        Throws<ArgumentOutOfRangeException>(() => sheet.PaintUnitMarker(0, 64, 0));
        Equal(true, before.SequenceEqual(sheet.EncodeBmp()));
        var oversized = new ClassicIndexedSprite(640, 480, 7, Enumerable.Repeat((byte)40, 640 * 480).ToArray());
        sheet.Paint(ClassicAssetKind.Coast, 31, oversized);
        Equal((byte)40, sheet.Pixel(639, 479));
        Equal((byte)13, sheet.Pixel(462, 479));
        Equal((byte)13, sheet.Pixel(639, 462));
    }

    private static void ClassicAssetSheetOutput()
    {
        var sheet = ClassicAssetSheet.Decode(AssetInputBmp(), new uint[256]);
        sheet.PaintUnitMarker(0, 5, 14);
        byte[] bytes = sheet.EncodeBmp();
        Equal(308278, bytes.Length);
        Equal("424D36B4040000000000360400002800000080020000E0010000010008000000000000B0040000000000000000000000000000000000",
            Convert.ToHexString(bytes.AsSpan(0, 54)));
        Equal("00141E00", Convert.ToHexString(bytes.AsSpan(54, 4)));
        Equal("BF141E00", Convert.ToHexString(bytes.AsSpan(54 + 191 * 4, 4)));
        Equal("00000000", Convert.ToHexString(bytes.AsSpan(54 + 192 * 4, 4)));
        Equal("FFFF0000", Convert.ToHexString(bytes.AsSpan(54 + 236 * 4, 4)));
        Equal("FF00000000007F000000FF00FF00FF0000FF000087548700", Convert.ToHexString(bytes.AsSpan(54 + 250 * 4, 24)));
        Equal((byte)0, bytes[1078]); Equal((byte)255, bytes[1078 + 479 * 640]);
        Equal((byte)250, bytes[1078 + 479 * 640 + 6]); // logical4 -> file250
        Equal((byte)254, bytes[1078 + 479 * 640 + 5]); // logical8 -> file254
        var again = ClassicAssetSheet.Decode(bytes, new uint[256]);
        Equal((byte)4, again.Pixel(6, 0));
        Equal(sheet.Color(201), again.Color(201));
        bytes.AsSpan().Clear();
        Equal((byte)4, sheet.Pixel(6, 0));
    }
}
