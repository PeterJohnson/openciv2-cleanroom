using OpenCiv2.Base;
namespace OpenCiv2.Formats.Graphics;

[Flags]
public enum ClassicPaintButtons { Left = 1, Right = 2 }
public enum ClassicPixelTool { Line, Dots, Eyedropper, Marker }
public enum ClassicPixelBrush { Single, SmallCross, LargeCross }

/// <summary>S04 §10/Appendix A. Shared within one editor owner, never process-global.
/// Closing a pixel draft does not reset its chosen colors.</summary>
public sealed class ClassicPixelColors(byte left = 10, byte right = 41, byte previousLeft = 0, byte previousRight = 0)
{
    public byte Left { get; internal set; } = left;
    public byte Right { get; internal set; } = right;
    public byte PreviousLeft { get; internal set; } = previousLeft;
    public byte PreviousRight { get; internal set; } = previousRight;
}

/// <summary>S04 §§10–11: owned source-pixel draft, independent of live sprites/files.
/// Snapshot is for inspection/preview, not the OK conversion/publication operation.
/// P03 defines S04's encoded OK pair as logical palette9→7.</summary>
public sealed class ClassicPixelEditor
{
    private readonly byte[] pixels;
    private readonly ClassicIndexedSprite? backdrop;
    private ClassicIndexedSprite undo;
    private ArtPoint undoMarker, last = new(-1, -1);
    private byte paintColor;
    private ClassicPixelTool paintTool = ClassicPixelTool.Line;
    public ClassicAssetKind Kind { get; }
    public int Width { get; }
    public int Height { get; }
    public byte Key { get; private set; }
    public ClassicPixelColors Colors { get; }
    public ArtPoint Marker { get; private set; }
    public ClassicPixelTool Tool { get; private set; } = ClassicPixelTool.Line;
    public ClassicPixelBrush Brush { get; private set; }
    public bool Painting { get; private set; }
    public bool IsOpen { get; private set; } = true;

    public ClassicPixelEditor(ClassicAssetKind kind, ClassicIndexedSprite target, ArtPoint marker,
        ClassicPixelColors colors, ClassicIndexedSprite? unitBackdrop = null, ClassicIndexedSprite? tileBackdrop = null)
    {
        _ = ClassicAssetLayout.Count(kind);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(colors);
        if (marker.X is < 0 or >= 64 || marker.Y is < 0 or >= 48)
        { throw new ArgumentOutOfRangeException(nameof(marker)); }
        Kind = kind;
        Width = target.Width;
        Height = target.Height;
        Key = target.Key;
        Colors = colors;
        Marker = undoMarker = marker;
        backdrop = kind switch
        {
            ClassicAssetKind.City or ClassicAssetKind.CityMiscellaneous or ClassicAssetKind.Unit =>
                unitBackdrop ?? throw new ArgumentNullException(nameof(unitBackdrop)),
            ClassicAssetKind.Cursor or ClassicAssetKind.Terrain or ClassicAssetKind.TerrainOverlay or ClassicAssetKind.TerrainMiscellaneous =>
                tileBackdrop ?? throw new ArgumentNullException(nameof(tileBackdrop)),
            _ => null
        };
        pixels = new byte[Width * Height];
        DrawBackdrop();
        Draw(target);
        undo = Capture(254);
    }

    public ClassicIndexedSprite Snapshot() { RequireOpen(); return Capture(Key); }

    /// <summary>Prepare accepted content without publishing or closing this draft.
    /// The host must still validate current selection and separately publish/export it.</summary>
    public ClassicIndexedSprite PrepareAcceptance() => NormalizeAcceptance(Snapshot());

    public static ClassicIndexedSprite NormalizeAcceptance(ClassicIndexedSprite source)
    {
        ArgumentNullException.ThrowIfNull(source);
        byte[] values = new byte[source.Width * source.Height];
        source.CopyPixels(values);
        for (int i = 0; i < values.Length; ++i)
        {
            if (values[i] == 9)
            {
                values[i] = 7;
            }
        }
        // S04 OK uses P03 transparent capture after normalization.
        return new(source.Width, source.Height, values[0], values);
    }

    public void SelectTool(ClassicPixelTool tool)
    {
        RequireOpen();
        if (!Enum.IsDefined(tool) || tool == ClassicPixelTool.Marker && Kind != ClassicAssetKind.Unit)
        { throw new ArgumentOutOfRangeException(nameof(tool)); }
        if (tool is ClassicPixelTool.Line or ClassicPixelTool.Dots)
        { paintTool = tool; }
        if (tool == ClassicPixelTool.Marker)
        { CaptureUndo(); Marker = ClampMarker(Marker); }
        Tool = tool;
    }

    public void SelectBrush(ClassicPixelBrush brush)
    {
        RequireOpen();
        if (!Enum.IsDefined(brush))
        { throw new ArgumentOutOfRangeException(nameof(brush)); }
        Tool = paintTool;
        Brush = brush;
    }

    public void SelectColor(byte color, ClassicPaintButtons buttons)
    {
        RequireOpen();
        RequireButtons(buttons);
        if (buttons.HasFlag(ClassicPaintButtons.Left))
        { SetLeft(color); }
        else
        { SetRight(color); }
        Tool = paintTool;
    }

    public void Transparent(ClassicPaintButtons buttons)
    {
        RequireOpen();
        RequireButtons(buttons);
        Tool = paintTool;
        if (buttons.HasFlag(ClassicPaintButtons.Left))
        { SetLeft(0); }
        if (buttons.HasFlag(ClassicPaintButtons.Right))
        { SetRight(0); }
    }

    public void PreviousLeft(ClassicPaintButtons buttons)
    {
        RequireOpen();
        RequireButtons(buttons);
        if (buttons.HasFlag(ClassicPaintButtons.Left))
        { (Colors.Left, Colors.PreviousLeft) = (Colors.PreviousLeft, Colors.Left); }
        if (buttons.HasFlag(ClassicPaintButtons.Right))
        { SetRight(Colors.PreviousLeft); }
    }

    public void PreviousRight(ClassicPaintButtons buttons)
    {
        RequireOpen();
        RequireButtons(buttons);
        if (buttons.HasFlag(ClassicPaintButtons.Left))
        { SetLeft(Colors.PreviousRight); }
        if (buttons.HasFlag(ClassicPaintButtons.Right))
        { (Colors.Right, Colors.PreviousRight) = (Colors.PreviousRight, Colors.Right); }
    }

    /// <summary>Source-image coordinates; GUI hit testing/scaling belong to the caller.
    /// A new stroke requires an actual button, excluding the original unproduced-color path.</summary>
    public void Press(int x, int y, ClassicPaintButtons buttons)
    {
        RequireOpen();
        RequirePoint(x, y);
        RequireButtons(buttons);
        if (Tool == ClassicPixelTool.Eyedropper)
        { SelectColor(pixels[y * Width + x], buttons); return; }
        CaptureUndo();
        if (Tool == ClassicPixelTool.Marker)
        { Marker = ClampMarker(new(x, y)); return; }
        Painting = true;
        last = new(x, y);
        paintColor = buttons.HasFlag(ClassicPaintButtons.Left) ? Colors.Left : Colors.Right;
        Plot(x, y);
    }

    public void Move(int x, int y)
    {
        RequireOpen();
        RequirePoint(x, y);
        if (!Painting)
        { return; }
        if (Tool == ClassicPixelTool.Line)
        {
            if (last.X < 0 || last.Y < 0)
            { last = new(x, y); }
            int dx = x - last.X, dy = y - last.Y;
            int fixedX = last.X * 256, fixedY = last.Y * 256;
            ArtPoint previous = new(-1, -1);
            while (true)
            {
                ArtPoint point = new(fixedX >> 8, fixedY >> 8);
                if (point == new ArtPoint(x, y))
                { break; }
                if (point != previous)
                { Plot(point.X, point.Y); }
                previous = point;
                fixedX += dx;
                fixedY += dy;
            }
        }
        else if (Tool == ClassicPixelTool.Dots)
        { Plot(x, y); }
        last = new(x, y);
    }

    /// <summary>Moving over a palette is a no-op; call this only outside both palette and canvas.</summary>
    public void LeaveCanvas() { RequireOpen(); last = new(-1, -1); }
    public void Release() { RequireOpen(); Painting = false; }

    public void Undo()
    {
        RequireOpen();
        var next = Capture(254);
        Draw(undo);
        undo = next;
        (Marker, undoMarker) = (undoMarker, Marker);
    }

    public void Clear()
    { RequireOpen(); Tool = paintTool; CaptureUndo(); DrawBackdrop(); }

    public void ReplaceColor()
    { RequireOpen(); Tool = paintTool; CaptureUndo(); Replace(Colors.Right, Colors.Left); }

    public void SwapColors()
    {
        RequireOpen();
        Tool = paintTool;
        CaptureUndo();
        Replace(Colors.Left, 1);
        Replace(Colors.Right, Colors.Left);
        Replace(1, Colors.Right);
    }

    /// <summary>S04 §10 tool8: invoke before opening a file chooser, even when the chooser
    /// cancels or decoding fails. Entering import restores the remembered paint tool.</summary>
    public void BeginImport() { RequireOpen(); Tool = paintTool; }

    /// <summary>S04 §11: single import changes the working pixels/key, but preserves
    /// the initial editor extent and existing undo. It does not publish a live sprite.</summary>
    public void ImportCell(ClassicAssetSheet source, int cell)
    {
        RequireOpen();
        ArgumentNullException.ThrowIfNull(source);
        var picked = source.Extract(Kind, cell);
        Tool = paintTool;
        Key = picked.Key;
        DrawBackdrop();
        Draw(picked);
    }

    /// <summary>Refresh after a separately accepted bulk import. Preserve original extent,
    /// current key and both marker values; undo becomes the live target with its own key.</summary>
    public void RefreshAccepted(ClassicIndexedSprite target)
    {
        RequireOpen();
        ArgumentNullException.ThrowIfNull(target);
        Tool = paintTool;
        DrawBackdrop();
        Draw(target);
        undo = target;
    }

    public void Cancel() { RequireOpen(); Painting = false; IsOpen = false; }

    private void SetLeft(byte color) { Colors.PreviousLeft = Colors.Left; Colors.Left = color; }
    private void SetRight(byte color) { Colors.PreviousRight = Colors.Right; Colors.Right = color; }
    private void CaptureUndo() { undo = Capture(254); undoMarker = Marker; }
    private ClassicIndexedSprite Capture(byte key) => new(Width, Height, key, pixels);
    private static ArtPoint ClampMarker(ArtPoint marker) => new(Math.Clamp(marker.X, 5, 47), Math.Clamp(marker.Y, 0, 14));
    private void DrawBackdrop() { pixels.AsSpan().Fill(Key); if (backdrop is not null) { Draw(backdrop); } }
    private void Draw(ClassicIndexedSprite sprite)
    {
        for (int y = 0; y < Math.Min(Height, sprite.Height); y++)
        {
            for (int x = 0; x < Math.Min(Width, sprite.Width); x++)
            {
                byte color = sprite.Pixel(x, y);
                if (color != sprite.Key)
                { pixels[y * Width + x] = color; }
            }
        }
    }
    private void Replace(byte from, byte to)
    { for (int i = 0; i < pixels.Length; i++) { if (pixels[i] == from) { pixels[i] = to; } } }
    private void Plot(int x, int y)
    {
        byte color = paintColor == 0 ? Key : paintColor;
        switch (Brush)
        {
            case ClassicPixelBrush.Single:
                Fill(x, y, 1, 1);
                break;
            case ClassicPixelBrush.SmallCross:
                Fill(x - 1, y, 3, 1);
                Fill(x, y - 1, 1, 3);
                break;
            case ClassicPixelBrush.LargeCross:
                Fill(x - 1, y, 4, 2);
                Fill(x, y - 1, 2, 4);
                break;
        }
        void Fill(int left, int top, int width, int height)
        {
            for (int row = Math.Max(0, top); row < Math.Min(Height, top + height); row++)
            {
                for (int column = Math.Max(0, left); column < Math.Min(Width, left + width); column++)
                { pixels[row * Width + column] = color; }
            }
        }
    }
    private void RequireOpen() { if (!IsOpen) { throw new InvalidOperationException("Pixel draft is closed"); } }
    private void RequirePoint(int x, int y)
    { if (x < 0 || x >= Width || y < 0 || y >= Height) { throw new ArgumentOutOfRangeException(nameof(x)); } }
    private static void RequireButtons(ClassicPaintButtons buttons)
    {
        if (buttons == 0 || (buttons & ~(ClassicPaintButtons.Left | ClassicPaintButtons.Right)) != 0)
        { throw new ArgumentOutOfRangeException(nameof(buttons)); }
    }
}
