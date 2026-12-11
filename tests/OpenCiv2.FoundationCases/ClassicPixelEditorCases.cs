using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private const ClassicPaintButtons BothPaintButtons = ClassicPaintButtons.Left | ClassicPaintButtons.Right;
    private static ClassicPixelEditor PixelDraft(int width = 6, int height = 4, ClassicPixelColors? colors = null)
        => new(ClassicAssetKind.Technology, SolidAsset(7, width, height), default, colors ?? new(30, 40));
    private static string PixelRows(ClassicPixelEditor editor, byte ink = 30)
    {
        var image = editor.Snapshot();
        return string.Join('/', Enumerable.Range(0, image.Height).Select(y =>
            new string(Enumerable.Range(0, image.Width).Select(x => image.Pixel(x, y) == ink ? '#' : '.').ToArray())));
    }

    // S04 §10: source-pixel strokes, independent of UI scale or native mouse coordinates.
    private static void ClassicPixelLines()
    {
        var forward = PixelDraft();
        forward.Press(0, 0, ClassicPaintButtons.Left); forward.Move(5, 3); forward.Release();
        Equal("##..../.###../...##./......", PixelRows(forward));
        Equal((byte)7, forward.Snapshot().Pixel(5, 3)); // endpoint is omitted
        var reverse = PixelDraft();
        reverse.Press(5, 0, ClassicPaintButtons.Left); reverse.Move(0, 3);
        Equal("...###/.###../##..../......", PixelRows(reverse));
        var descending = PixelDraft();
        descending.Press(5, 3, ClassicPaintButtons.Left); descending.Move(0, 0);
        Equal(".#..../.###../...##./.....#", PixelRows(descending));
        var horizontal = PixelDraft();
        horizontal.Press(1, 1, BothPaintButtons); horizontal.Move(4, 1);
        Equal("....../.###../....../......", PixelRows(horizontal));
        horizontal.Move(4, 1); Equal((byte)7, horizontal.Snapshot().Pixel(4, 1));
        horizontal.Move(5, 1); Equal((byte)30, horizontal.Snapshot().Pixel(4, 1));
        horizontal.Release(); horizontal.Move(5, 2); Equal((byte)7, horizontal.Snapshot().Pixel(5, 2));
        horizontal.Undo(); Equal("....../....../....../......", PixelRows(horizontal));
        horizontal.Undo(); Equal("....../.####./....../......", PixelRows(horizontal));
    }

    private static void ClassicPixelStrokeTransitions()
    {
        var line = PixelDraft(6, 1);
        line.Press(0, 0, ClassicPaintButtons.Left); line.LeaveCanvas(); line.Move(4, 0);
        Equal("#.....", PixelRows(line)); // reentry starts a fresh segment, with no endpoint plot
        line.Move(5, 0); Equal("#...#.", PixelRows(line));
        line.Release(); line.SelectTool(ClassicPixelTool.Dots);
        line.Press(1, 0, ClassicPaintButtons.Right); line.Move(3, 0); line.LeaveCanvas(); line.Move(5, 0);
        Equal(".#.#.#", PixelRows(line, 40));
        line.Undo(); Equal("#...#.", PixelRows(line));
        line.Undo(); Equal(".#.#.#", PixelRows(line, 40));
        var captured = PixelDraft(6, 1);
        captured.Press(0, 0, ClassicPaintButtons.Left);
        captured.SelectColor(31, ClassicPaintButtons.Left); // swatch changes don't recolor a held stroke
        captured.Move(3, 0); captured.Release();
        Equal("###...", PixelRows(captured));
        captured.Press(4, 0, ClassicPaintButtons.Left); captured.Release();
        Equal((byte)31, captured.Snapshot().Pixel(4, 0));
        captured.SelectTool(ClassicPixelTool.Eyedropper);
        captured.Press(1, 0, ClassicPaintButtons.Right);
        Equal((byte)30, captured.Colors.Right); Equal((byte)40, captured.Colors.PreviousRight);
        Equal(ClassicPixelTool.Line, captured.Tool); Equal(false, captured.Painting);
    }

    private static void ClassicPixelBrushes()
    {
        var small = PixelDraft(5, 5); small.SelectBrush(ClassicPixelBrush.SmallCross);
        small.Press(2, 2, ClassicPaintButtons.Left); small.Release();
        Equal("...../..#../.###./..#../.....", PixelRows(small));
        var large = PixelDraft(5, 5); large.SelectBrush(ClassicPixelBrush.LargeCross);
        large.Press(2, 2, ClassicPaintButtons.Left); large.Release();
        Equal("...../..##./.####/.####/..##.", PixelRows(large));
        var corner = PixelDraft(5, 5); corner.SelectBrush(ClassicPixelBrush.LargeCross);
        corner.Press(0, 0, ClassicPaintButtons.Left); corner.Release();
        Equal("###../###../##.../...../.....", PixelRows(corner));
        corner.SelectBrush(ClassicPixelBrush.SmallCross);
        corner.Press(4, 4, ClassicPaintButtons.Left); corner.Release();
        Equal("###../###../##.../....#/...##", PixelRows(corner));
        var erased = new ClassicPixelEditor(ClassicAssetKind.Technology, new(2, 1, 8, [40, 41]), default, new(0, 30));
        erased.Press(0, 0, ClassicPaintButtons.Left); erased.Release();
        Equal((byte)8, erased.Snapshot().Pixel(0, 0)); Equal((byte)41, erased.Snapshot().Pixel(1, 0));
    }

    private static void ClassicPixelColorTools()
    {
        var replace = new ClassicPixelEditor(ClassicAssetKind.Technology, new(4, 1, 8, [0, 8, 7, 40]), default, new(30, 0));
        replace.ReplaceColor();
        byte[] bytes = new byte[4]; replace.Snapshot().CopyPixels(bytes); BytesEqual(new byte[] { 30, 8, 7, 40 }, bytes);
        replace.Undo(); replace.Snapshot().CopyPixels(bytes); BytesEqual(new byte[] { 0, 8, 7, 40 }, bytes);
        var swap = new ClassicPixelEditor(ClassicAssetKind.Technology, new(4, 1, 7, [30, 40, 1, 7]), default, new(30, 40));
        swap.SwapColors(); swap.Snapshot().CopyPixels(bytes); BytesEqual(new byte[] { 40, 30, 40, 7 }, bytes);
        swap.Undo(); swap.Snapshot().CopyPixels(bytes); BytesEqual(new byte[] { 30, 40, 1, 7 }, bytes);
        var equal = new ClassicPixelEditor(ClassicAssetKind.Technology, new(2, 1, 7, [1, 30]), default, new(30, 30));
        equal.SwapColors(); Equal((byte)30, equal.Snapshot().Pixel(0, 0));
        var keyed = new ClassicPixelEditor(ClassicAssetKind.Technology, new(2, 1, 7, [254, 10]), default, new(30, 40));
        keyed.Press(0, 0, ClassicPaintButtons.Left); keyed.Release(); keyed.Undo();
        Equal((byte)30, keyed.Snapshot().Pixel(0, 0)); // undo key254 preserves current pixel
        keyed.Press(1, 0, ClassicPaintButtons.Left); keyed.Release(); keyed.Undo();
        Equal((byte)10, keyed.Snapshot().Pixel(1, 0)); keyed.Undo(); Equal((byte)30, keyed.Snapshot().Pixel(1, 0));
    }

    private static void ClassicPixelSwatches()
    {
        var colors = new ClassicPixelColors(); var editor = PixelDraft(colors: colors);
        Equal(((byte)10, (byte)41, (byte)0, (byte)0), (colors.Left, colors.Right, colors.PreviousLeft, colors.PreviousRight));
        editor.SelectTool(ClassicPixelTool.Dots); editor.SelectTool(ClassicPixelTool.Eyedropper);
        editor.SelectColor(20, BothPaintButtons);
        Equal(((byte)20, (byte)41, (byte)10, (byte)0), (colors.Left, colors.Right, colors.PreviousLeft, colors.PreviousRight));
        Equal(ClassicPixelTool.Dots, editor.Tool);
        editor.SelectColor(30, ClassicPaintButtons.Right); editor.PreviousLeft(BothPaintButtons);
        Equal(((byte)10, (byte)20, (byte)20, (byte)30), (colors.Left, colors.Right, colors.PreviousLeft, colors.PreviousRight));
        editor.PreviousRight(BothPaintButtons);
        Equal(((byte)30, (byte)30, (byte)10, (byte)20), (colors.Left, colors.Right, colors.PreviousLeft, colors.PreviousRight));
        editor.Transparent(BothPaintButtons);
        Equal(((byte)0, (byte)0, (byte)30, (byte)30), (colors.Left, colors.Right, colors.PreviousLeft, colors.PreviousRight));
        editor.Cancel();
        var later = PixelDraft(colors: colors); Equal((byte)0, later.Colors.Left); Equal((byte)30, later.Colors.PreviousLeft);
        var fresh = new ClassicPixelColors(); Equal((byte)10, fresh.Left); Equal((byte)41, fresh.Right);
    }

    private static void ClassicPixelMarkersAndBackdrop()
    {
        var target = new ClassicIndexedSprite(64, 48, 7, Enumerable.Repeat((byte)7, 64 * 48).ToArray());
        var editor = new ClassicPixelEditor(ClassicAssetKind.Unit, target, new(0, 47), new(), SolidAsset(9, 64, 48));
        Equal((byte)9, editor.Snapshot().Pixel(0, 0));
        editor.SelectTool(ClassicPixelTool.Marker); Equal(new ArtPoint(5, 14), editor.Marker);
        editor.Undo(); Equal(new ArtPoint(0, 47), editor.Marker); Equal(ClassicPixelTool.Marker, editor.Tool);
        editor.Undo(); Equal(new ArtPoint(5, 14), editor.Marker);
        editor.Press(50, 30, ClassicPaintButtons.Left); Equal(new ArtPoint(47, 14), editor.Marker);
        editor.Move(10, 8); Equal(new ArtPoint(47, 14), editor.Marker); Equal(false, editor.Painting);
        editor.Press(1, 3, ClassicPaintButtons.Left); Equal(new ArtPoint(5, 3), editor.Marker);
        Equal((byte)9, editor.Snapshot().Pixel(5, 3)); // guide never enters saved pixels
        editor.RefreshAccepted(SolidAsset(20, 64, 48));
        Equal(new ArtPoint(5, 3), editor.Marker); editor.Undo(); Equal(new ArtPoint(47, 14), editor.Marker);
        editor.SelectTool(ClassicPixelTool.Dots); editor.SelectColor(30, ClassicPaintButtons.Left);
        editor.Press(0, 0, ClassicPaintButtons.Left); editor.Release(); editor.Clear();
        Equal(ClassicPixelTool.Dots, editor.Tool); Equal((byte)9, editor.Snapshot().Pixel(0, 0));
        editor.Undo(); Equal((byte)30, editor.Snapshot().Pixel(0, 0));
        var cursor = new ClassicPixelEditor(ClassicAssetKind.Cursor, SolidAsset(7), new(12, 4), new(), tileBackdrop: SolidAsset(21));
        Equal((byte)21, cursor.Snapshot().Pixel(0, 0)); Equal(new ArtPoint(12, 4), cursor.Marker);
        Throws<ArgumentOutOfRangeException>(() => cursor.SelectTool(ClassicPixelTool.Marker));
        var coast = new ClassicPixelEditor(ClassicAssetKind.Coast, SolidAsset(7), default, new(), SolidAsset(20), SolidAsset(21));
        Equal((byte)7, coast.Snapshot().Pixel(0, 0));
    }

    private static void ClassicPixelImports()
    {
        var original = new ClassicIndexedSprite(2, 2, 8, [20, 21, 22, 23]);
        var single = new ClassicPixelEditor(ClassicAssetKind.Technology, original, default, new(30, 40));
        single.Press(0, 0, ClassicPaintButtons.Left); single.Release();
        single.ImportCell(SolidAssetSheet(9), 19);
        Equal((2, 2, (byte)7), (single.Width, single.Height, single.Key));
        Equal((byte)7, single.Snapshot().Pixel(0, 0));
        single.Undo(); Equal((byte)20, single.Snapshot().Pixel(0, 0)); Equal((byte)23, single.Snapshot().Pixel(1, 1));
        single.Undo(); Equal((byte)7, single.Snapshot().Pixel(0, 0));
        Equal((byte)20, original.Pixel(0, 0));
        var large = PixelDraft(40, 30); large.ImportCell(SolidAssetSheet(42), 0);
        Equal((40, 30), (large.Width, large.Height)); Equal((byte)42, large.Snapshot().Pixel(35, 19));
        Equal((byte)7, large.Snapshot().Pixel(36, 19)); Equal((byte)7, large.Snapshot().Pixel(39, 29));

        var family = ClassicAssetFamily.Load(ClassicAssetKind.Technology, SolidAssetSheet());
        family.Replace(ClassicAssetKind.Technology, 0, SolidAsset(13, 2, 2));
        var bulk = new ClassicPixelEditor(ClassicAssetKind.Technology, family.Sprite(ClassicAssetKind.Technology, 0), new(12, 3), new(30, 40));
        bulk.Press(0, 0, ClassicPaintButtons.Left); bulk.Release();
        family.ImportAll(ClassicAssetKind.Technology, SolidAssetSheet(42));
        bulk.RefreshAccepted(family.Sprite(ClassicAssetKind.Technology, 0));
        Equal((2, 2), (bulk.Width, bulk.Height)); Equal(new ArtPoint(12, 3), bulk.Marker);
        Equal((byte)42, bulk.Snapshot().Pixel(0, 0)); bulk.Cancel();
        Equal((byte)42, family.Sprite(ClassicAssetKind.Technology, 0).Pixel(0, 0));

        var keyed = PixelDraft(2, 1);
        keyed.RefreshAccepted(new(2, 1, 7, [7, 254])); keyed.ImportCell(SolidAssetSheet(55), 0); keyed.Undo();
        Equal((byte)55, keyed.Snapshot().Pixel(0, 0)); Equal((byte)254, keyed.Snapshot().Pixel(1, 0));
    }

    // S04 §10: independent original first/center controls distinguish capture from draft key.
    private static void ClassicPixelAcceptance()
    {
        foreach (byte incoming in new byte[] { 7, 13, 253 })
            foreach (byte first in new byte[] { 9, 10, 42 })
            {
                var source = new ClassicIndexedSprite(3, 2, incoming, [first, 9, 42, 10, 19, 201]);
                var accepted = ClassicPixelEditor.NormalizeAcceptance(source);
                Equal(first == 9 ? (byte)7 : first, accepted.Key);
                Equal((byte)7, accepted.Pixel(1, 0)); Equal((byte)42, accepted.Pixel(2, 0));
                Equal(incoming, source.Key); Equal((byte)9, source.Pixel(1, 0));
                var draft = new ClassicPixelEditor(ClassicAssetKind.Technology, source, default, new());
                byte prior = draft.Key;
                var prepared = draft.PrepareAcceptance();
                Equal(prepared.Pixel(0, 0), prepared.Key); Equal(prior, draft.Key); Equal(true, draft.IsOpen);
            }
    }

    private static void ClassicPixelAdmissionAndOwnership()
    {
        var colors = new ClassicPixelColors(); var editor = PixelDraft(colors: colors);
        Throws<ArgumentOutOfRangeException>(() => editor.Press(0, 0, 0));
        Throws<ArgumentOutOfRangeException>(() => editor.Press(0, 0, (ClassicPaintButtons)4));
        Throws<ArgumentOutOfRangeException>(() => editor.Press(-1, 0, ClassicPaintButtons.Left));
        Throws<ArgumentOutOfRangeException>(() => editor.Move(6, 0));
        Throws<ArgumentOutOfRangeException>(() => editor.SelectBrush((ClassicPixelBrush)3));
        Throws<ArgumentOutOfRangeException>(() => editor.SelectTool((ClassicPixelTool)4));
        Throws<ArgumentOutOfRangeException>(() => editor.ImportCell(SolidAssetSheet(), 20));
        Equal("....../....../....../......", PixelRows(editor)); Equal(false, editor.Painting);
        Throws<ArgumentNullException>(() => new ClassicPixelEditor(ClassicAssetKind.Unit, SolidAsset(7), default, colors));
        Throws<ArgumentNullException>(() => new ClassicPixelEditor(ClassicAssetKind.Terrain, SolidAsset(7), default, colors));
        Throws<ArgumentOutOfRangeException>(() => new ClassicPixelEditor(ClassicAssetKind.Technology, SolidAsset(7), new(64, 0), colors));
        var before = editor.Snapshot(); editor.Press(0, 0, ClassicPaintButtons.Left);
        Equal((byte)7, before.Pixel(0, 0)); editor.Cancel(); Equal(false, editor.Painting); Equal(false, editor.IsOpen);
        Throws<InvalidOperationException>(() => editor.Snapshot());
        Throws<InvalidOperationException>(() => editor.Undo());
        Throws<InvalidOperationException>(() => editor.RefreshAccepted(SolidAsset(42)));
        Throws<InvalidOperationException>(() => editor.SelectColor(42, ClassicPaintButtons.Left));
        Equal((byte)10, colors.Left);
    }
}
