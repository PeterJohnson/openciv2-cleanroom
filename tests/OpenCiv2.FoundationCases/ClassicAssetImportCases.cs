using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void ClassicAssetImportPaths()
    {
        foreach (var kind in Enum.GetValues<ClassicAssetKind>())
        {
            string path = "C:\\custom\\" + ClassicAssetLayout.SheetName(kind).ToLowerInvariant() + "extra.bmp.old";
            Equal(ClassicAssetImportFormat.Bmp, ClassicAssetImport.InspectPath(kind, path));
            Throws<InvalidDataException>(() => ClassicAssetImport.InspectPath(kind, "C:\\custom\\wrong.bmp"));
            Throws<InvalidDataException>(() => ClassicAssetImport.InspectPath(kind, path.Replace(".bmp.old", ".png")));
        }
        foreach (var kind in new[] { ClassicAssetKind.Terrain, ClassicAssetKind.TerrainMiscellaneous })
        {
            Equal(ClassicAssetImportFormat.Gif, ClassicAssetImport.InspectPath(kind, "terrain9anything.gif"));
            Throws<InvalidDataException>(() => ClassicAssetImport.InspectPath(kind, "terrain0.bmp"));
            Throws<InvalidDataException>(() => ClassicAssetImport.InspectPath(kind, "terrain.bmp"));
            Throws<InvalidDataException>(() => ClassicAssetImport.InspectPath(kind, "terrainX.bmp"));
        }
        foreach (var kind in new[] { ClassicAssetKind.TerrainOverlay, ClassicAssetKind.Coast })
        {
            Equal(ClassicAssetImportFormat.Bmp, ClassicAssetImport.InspectPath(kind, "terrain0.bmp"));
            Throws<InvalidDataException>(() => ClassicAssetImport.InspectPath(kind, "terrain7.gif"));
        }
        Equal(ClassicAssetImportFormat.Bmp, ClassicAssetImport.InspectPath(ClassicAssetKind.Unit, "C:\\folder.bmp\\units.gif"));
        Equal(ClassicAssetImportFormat.Gif, ClassicAssetImport.InspectPath(ClassicAssetKind.Unit, "C:\\folder.gif\\units.dat"));
        Throws<InvalidDataException>(() => ClassicAssetImport.InspectPath(ClassicAssetKind.Unit, "/folder/units.bmp"));
        Throws<ArgumentException>(() => ClassicAssetImport.InspectPath(ClassicAssetKind.Unit, "units.bmp\0"));
        Throws<ArgumentOutOfRangeException>(() => ClassicAssetImport.InspectPath((ClassicAssetKind)12, "units.bmp"));
    }

    private static void ClassicAssetImportOwnership()
    {
        byte[] bytes = AssetInputBmp();
        uint[] palette = Enumerable.Repeat(0x123456u, 256).ToArray();
        var picker = ClassicAssetImport.Open(ClassicAssetKind.Unit, "C:\\Custom\\Units.bmp", bytes, palette);
        Equal(ContentIdentity.Sha256(bytes), picker.SourceSha256); Equal("C:\\Custom\\Units.bmp", picker.SourcePath);
        Equal((0, 63, true), (picker.SelectedCell, picker.Count, picker.CanImportAll));
        Equal((byte)7, picker.Preview.Pixel(0, 0)); Equal((byte)7, picker.Preview.Pixel(1, 0));
        Equal(0x123456u, picker.Palette[9]); Equal(0x1e1400u, picker.Palette[10]); Equal(0x123456u, picker.Palette[202]);
        Array.Clear(bytes); Array.Clear(palette);
        picker.Select(62); Equal((byte)13, picker.Preview.Pixel(0, 0)); Equal(0x1e1400u, picker.Palette[10]);
        var old = picker.Preview;
        Throws<ArgumentOutOfRangeException>(() => picker.Select(63)); Equal(62, picker.SelectedCell); Equal(old, picker.Preview);
        picker.Cancel(); Equal(false, picker.IsOpen); Throws<InvalidOperationException>(() => picker.Select(0));
        var gif = ClassicAssetImport.Open(ClassicAssetKind.Technology, "icons.gif", AssetInputGif(), new uint[256]);
        Equal(ClassicAssetImportFormat.Gif, gif.Format); Equal((byte)11, gif.Preview.Pixel(0, 0));
        Equal(0x28323cu, gif.Palette[11]);
        Throws<InvalidDataException>(() => ClassicAssetImport.Open(ClassicAssetKind.Unit, "C:\\dir.bmp\\units.gif", AssetInputGif(), new uint[256]));
        Throws<InvalidDataException>(() => ClassicAssetImport.Open(ClassicAssetKind.Unit, "units.gif", AssetInputBmp(), new uint[256]));
        Throws<InvalidDataException>(() => ClassicAssetImport.Open(ClassicAssetKind.Unit, "units.bmp", new byte[ClassicAssetImport.MaximumBytes + 1], new uint[256]));
        Throws<InvalidDataException>(() => ClassicAssetImport.Open(ClassicAssetKind.Unit, "units.bmp", "BM"u8, new uint[256]));
    }

    private static void ClassicAssetImportSingle()
    {
        var live = ClassicAssetFamily.Load(ClassicAssetKind.Technology, SolidAssetSheet());
        live.Replace(ClassicAssetKind.Technology, 0, SolidAsset(20, 2, 2));
        var draft = new ClassicPixelEditor(ClassicAssetKind.Technology, live.Sprite(ClassicAssetKind.Technology, 0), new(12, 3), new(30));
        draft.Press(0, 0, ClassicPaintButtons.Left); draft.Release();
        var source = SolidAssetSheet(42); source.Paint(ClassicAssetKind.Technology, 19, SolidAsset(43, 36, 20));
        var picker = ClassicAssetImport.Open(ClassicAssetKind.Technology, "icons.bmp", source.EncodeBmp(), new uint[256]);
        picker.Select(19); picker.ApplySingle(draft);
        Equal(false, picker.IsOpen); Equal(true, draft.IsOpen);
        Equal((2, 2, (byte)7, new ArtPoint(12, 3)), (draft.Width, draft.Height, draft.Key, draft.Marker));
        Equal((byte)43, draft.Snapshot().Pixel(1, 1)); Equal((byte)20, live.Sprite(ClassicAssetKind.Technology, 0).Pixel(0, 0));
        draft.Undo(); Equal((byte)20, draft.Snapshot().Pixel(0, 0)); // single import does not refresh old undo
        draft.Cancel(); Equal((byte)20, live.Sprite(ClassicAssetKind.Technology, 0).Pixel(0, 0));
        Throws<InvalidOperationException>(() => picker.ApplySingle(draft));

        // Offered cells without live counterparts remain legitimate single-import sources.
        var flags = ClassicAssetImport.Open(ClassicAssetKind.Flag, "cities.bmp", source.EncodeBmp(), new uint[256]);
        flags.Select(17); Equal((14, 22), (flags.Preview.Width, flags.Preview.Height));
        var terrain = ClassicAssetImport.Open(ClassicAssetKind.Terrain, "terrain1.bmp", source.EncodeBmp(), new uint[256]);
        terrain.Select(21); Equal((64, 32), (terrain.Preview.Width, terrain.Preview.Height));
    }

    private static void ClassicAssetImportBulk()
    {
        var live = ClassicAssetFamily.Load(ClassicAssetKind.Unit, SolidAssetSheet());
        live.Replace(ClassicAssetKind.Unit, 1, SolidAsset(20, 2, 2)); live.ReplaceUnitMarker(1, new(12, 3));
        var draft = new ClassicPixelEditor(ClassicAssetKind.Unit, live.Sprite(ClassicAssetKind.Unit, 1), live.UnitMarker(1), new(30), SolidAsset(7));
        draft.Press(0, 0, ClassicPaintButtons.Left); draft.Release();
        var source = SolidAssetSheet(42); source.Paint(ClassicAssetKind.Unit, 1, SolidAsset(43, 64, 48)); source.PaintUnitMarker(1, 8, 9);
        var picker = ClassicAssetImport.Open(ClassicAssetKind.Unit, "units.bmp", source.EncodeBmp(), new uint[256]);
        picker.Select(62);
        Equal(0, picker.ImportAll(live, draft, 1, false)); Equal(true, picker.IsOpen);
        Equal((byte)30, draft.Snapshot().Pixel(0, 0)); Equal((byte)20, live.Sprite(ClassicAssetKind.Unit, 1).Pixel(0, 0));
        Equal(63, picker.ImportAll(live, draft, 1, true)); Equal(false, picker.IsOpen);
        Equal((2, 2), (draft.Width, draft.Height)); Equal((byte)43, draft.Snapshot().Pixel(1, 1));
        Equal(new ArtPoint(12, 3), draft.Marker); Equal(new ArtPoint(12, 3), live.UnitMarker(1));
        Equal((byte)42, live.Sprite(ClassicAssetKind.Unit, 62).Pixel(0, 0));
        draft.Cancel(); Equal((byte)43, live.Sprite(ClassicAssetKind.Unit, 1).Pixel(0, 0));
        var archive = new ClassicAssetArchive([new(live, new uint[256])]);
        Equal((byte)43, ClassicAssetArchiveCodec.Decode(ClassicAssetArchiveCodec.Encode(archive)).Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 1).Pixel(0, 0));

        var icons = ClassicAssetFamily.Load(ClassicAssetKind.Cursor, SolidAssetSheet());
        var cursorDraft = new ClassicPixelEditor(ClassicAssetKind.Cursor, icons.Sprite(ClassicAssetKind.Cursor, 0), default, new(), tileBackdrop: SolidAsset(7));
        cursorDraft.Press(0, 0, ClassicPaintButtons.Left); cursorDraft.Release();
        var cursor = ClassicAssetImport.Open(ClassicAssetKind.Cursor, "icons.bmp", source.EncodeBmp(), new uint[256]);
        Equal(false, cursor.CanImportAll); Equal(0, cursor.ImportAll(icons, cursorDraft, 0, true));
        Equal(false, cursor.IsOpen); Equal((byte)13, cursorDraft.Snapshot().Pixel(0, 0));
    }

    private static void ClassicAssetImportAdmission()
    {
        var unit = new ClassicPixelEditor(ClassicAssetKind.Unit, SolidAsset(20), new(12, 3), new(), SolidAsset(7));
        unit.SelectTool(ClassicPixelTool.Dots); unit.SelectTool(ClassicPixelTool.Marker);
        unit.BeginImport(); Equal(ClassicPixelTool.Dots, unit.Tool);
        var cancelled = ClassicAssetImport.Open(ClassicAssetKind.Unit, "units.bmp", SolidAssetSheet(42).EncodeBmp(), new uint[256]);
        cancelled.Cancel(); Equal(true, unit.IsOpen); Equal((byte)20, unit.Snapshot().Pixel(0, 0));
        Equal(new ArtPoint(12, 3), unit.Marker);
        unit.SelectTool(ClassicPixelTool.Eyedropper); unit.BeginImport();
        Throws<InvalidDataException>(() => ClassicAssetImport.Open(ClassicAssetKind.Unit, "units.bmp", "BM"u8, new uint[256]));
        Equal(ClassicPixelTool.Dots, unit.Tool); Equal((byte)20, unit.Snapshot().Pixel(0, 0));
        unit.Cancel(); Throws<InvalidOperationException>(() => unit.BeginImport());

        var picker = ClassicAssetImport.Open(ClassicAssetKind.Technology, "icons.bmp", SolidAssetSheet(42).EncodeBmp(), new uint[256]);
        var wrong = new ClassicPixelEditor(ClassicAssetKind.Explosion, SolidAsset(20), default, new());
        Throws<InvalidOperationException>(() => picker.ApplySingle(wrong));
        var live = ClassicAssetFamily.Load(ClassicAssetKind.Technology, SolidAssetSheet());
        var draft = new ClassicPixelEditor(ClassicAssetKind.Technology, live.Sprite(ClassicAssetKind.Technology, 0), default, new());
        Throws<ArgumentOutOfRangeException>(() => picker.ImportAll(live, draft, 20, true));
        Equal((byte)13, live.Sprite(ClassicAssetKind.Technology, 0).Pixel(0, 0)); Equal(true, picker.IsOpen);
        draft.Cancel(); Throws<InvalidOperationException>(() => picker.ImportAll(live, draft, 0, true));
        Equal((byte)13, live.Sprite(ClassicAssetKind.Technology, 0).Pixel(0, 0));
        picker.Cancel(); Throws<InvalidOperationException>(() => picker.Cancel());
    }
}
