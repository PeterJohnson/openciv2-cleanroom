using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>Owned, unsubmitted pixel child. Acceptance belongs to the host; closing
/// or losing its parent invalidates chooser callbacks and discards only this draft.</summary>
internal sealed class PixelAssetPanel : StackPanel
{
    private readonly object capability;
    private readonly IClassicAssetPicker picker;
    private readonly Func<RuleAssetInspection?> current;
    private readonly Action accepted, changed;
    private readonly StackPanel body = new() { Spacing = 6, IsVisible = false };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly PixelCanvas canvas = new();
    private readonly PixelCanvas miniature = new() { Preview = true, IsHitTestVisible = false };
    private readonly TextBlock colors = new() { TextWrapping = TextWrapping.Wrap };
    private readonly PixelPalette swatches = new();
    private readonly ComboBox tool = new(), brush = new(), cells = new();
    private readonly NumericUpDown color = new() { Minimum = 0, Maximum = 255, Increment = 1, Value = 10 };
    private readonly NumericUpDown x = new() { Minimum = 0, Increment = 1, Value = 0 }, y = new() { Minimum = 0, Increment = 1, Value = 0 };
    private readonly AssetPreviewControl importPreview = new();
    private readonly StackPanel importPanel = new() { IsVisible = false, Spacing = 4 };
    private readonly StackPanel bulkConfirmation = new() { IsVisible = false, Spacing = 4 };
    private readonly TextBlock bulkQuestion = new() { TextWrapping = TextWrapping.Wrap };
    private ClassicAssetSelection? importFile;
    private PixelAssetPreview? preview;
    private RuleAssetInspection? selection;
    private ClassicAssetImport? import;
    private OwnedList<uint>? palette;
    private CancellationTokenSource? picking;
    private int generation;
    internal bool Pending => preview?.Draft is { IsOpen: true };
    internal Dictionary<string, Control> Controls { get; } = [];
    internal PixelAssetPanel(object capability, IClassicAssetPicker picker, Func<RuleAssetInspection?> current,
        Action accepted, Action changed, string id)
    {
        this.capability = capability;
        this.picker = picker;
        this.current = current;
        this.accepted = accepted;
        this.changed = changed;
        Spacing = 6;
        Children.Add(Button("open", "Edit selected pixels…", Open));
        Register("palette", swatches);
        swatches.Selected = (slot, buttons) => Edit(d => { d.SelectColor(slot, buttons); color.Value = slot; });
        Register("body", body);
        Register("feedback", feedback);
        Register("canvas", canvas);
        Register("thumbnail", miniature);
        Register("tool", tool);
        Register("brush", brush);
        Register("color", color);
        Register("x", x);
        Register("y", y);
        Register("import-cell", cells);
        Register("import-preview", importPreview);
        Register("bulk-confirmation", bulkConfirmation);
        tool.ItemsSource = Enum.GetValues<ClassicPixelTool>();
        tool.SelectedIndex = 0;
        brush.ItemsSource = Enum.GetValues<ClassicPixelBrush>();
        brush.SelectedIndex = 0;
        tool.SelectionChanged += (_, _) => { if (Draft is { } d && tool.SelectedItem is ClassicPixelTool t) { d.SelectTool(t); Draw(); } };
        brush.SelectionChanged += (_, _) => { if (Draft is { } d && brush.SelectedItem is ClassicPixelBrush b) { d.SelectBrush(b); Draw(); } };
        body.Children.Add(Row(Label("Tool", tool), Label("Brush", brush),
            Button("undo", "Undo / redo", () => Edit(d => d.Undo())),
            Button("clear", "Clear", () => Edit(d => d.Clear())),
            Button("replace", "Replace right with left", () => Edit(d => d.ReplaceColor())),
            Button("swap", "Swap colors", () => Edit(d => d.SwapColors()))));
        body.Children.Add(Row(canvas, swatches, new StackPanel
        {
            Spacing = 6,
            Margin = new(10, 0, 0, 0),
            Children =
            {
                new TextBlock { Text = "Actual size" }, miniature, colors
            }
        }));
        body.Children.Add(new TextBlock { Text = "Choose a swatch with either mouse button, then paint with that button.", TextWrapping = TextWrapping.Wrap });
        body.Children.Add(Row(Label("Palette slot", color),
            Button("left-color", "Set left", () => SelectColor(ClassicPaintButtons.Left)),
            Button("right-color", "Set right", () => SelectColor(ClassicPaintButtons.Right)),
            Button("previous-left", "Previous left", () => Edit(d => d.PreviousLeft(ClassicPaintButtons.Left))),
            Button("previous-right", "Previous right", () => Edit(d => d.PreviousRight(ClassicPaintButtons.Right)))));
        body.Children.Add(Row(Label("Pixel X", x), Label("Pixel Y", y), Button("paint", "Paint pixel", () => Edit(d => { d.Press((int)(x.Value ?? 0), (int)(y.Value ?? 0), ClassicPaintButtons.Left); d.Release(); }))));
        var choose = Button("import", "Import images…", () => { });
        choose.Click += async (_, _) => await Choose();
        importPanel.Children.Add(cells);
        importPanel.Children.Add(importPreview);
        importPanel.Children.Add(Button("import-use", "Use selected image in draft", () =>
        {
            if (Draft is not { } d || import is not { } source || picking is not null || bulkConfirmation.IsVisible)
            {
                return;
            }

            palette = source.Palette;
            source.ApplySingle(d);
            ClearImport();
            Draw();
        }));
        importPanel.Children.Add(Button("import-all", "Import all images…", () =>
        {
            if (import is not { CanImportAll: true } source || !CanBulk || bulkConfirmation.IsVisible)
            {
                return;
            }

            int count = ClassicAssetLayout.BulkCells(source.Kind).Count();
            bulkQuestion.Text = $"Replace all {count} images in this group now? Cancel pixel changes or closing this editor will retain these accepted images. Save in native format to keep them.";
            bulkConfirmation.IsVisible = true;
            Draw();
        }));
        bulkConfirmation.Children.Add(bulkQuestion);
        bulkConfirmation.Children.Add(Button("bulk-confirm", "Replace group now", ImportAll));
        bulkConfirmation.Children.Add(Button("bulk-decline", "Keep current images", () => { bulkConfirmation.IsVisible = false; Draw(); }));
        importPanel.Children.Add(bulkConfirmation);
        importPanel.Children.Add(Button("import-cancel", "Cancel image import", ClearImport));
        cells.SelectionChanged += (_, _) => { if (import is { IsOpen: true } source && cells.SelectedIndex >= 0) { source.Select(cells.SelectedIndex); importPreview.Show(source, "source image"); } };
        body.Children.Add(importPanel);
        body.Children.Add(Row(choose, Button("apply", "Apply pixels and write sheet", Apply), Button("cancel", "Cancel pixel changes", () => { Clear(); changed(); })));
        Children.Add(body);
        Children.Add(feedback);
        canvas.Changed = Draw;
        canvas.Palette = swatches;
        DetachedFromVisualTree += (_, _) => Clear();
        void Register(string name, Control control)
        { Controls.Add(name, control); AutomationProperties.SetAutomationId(control, id + ".pixel." + name); AutomationProperties.SetName(control, name); }
        Button Button(string name, string caption, Action action)
        { var result = new Button { Content = caption, Margin = new(3, 0, 3, 0) }; Register(name, result); result.Click += (_, _) => action(); return result; }
    }
    private static StackPanel Label(string text, Control control) => new() { Spacing = 2, Children = { new TextBlock { Text = text }, control } };
    private static WrapPanel Row(params Control[] controls) { var panel = new WrapPanel(); foreach (var c in controls) { panel.Children.Add(c); } return panel; }
    private ClassicPixelEditor? Draft => preview?.Draft is { IsOpen: true } d ? d : null;
    internal void Refresh(bool available)
    {
        Controls["open"].IsVisible = !Pending;
        Controls["open"].IsEnabled = available && !Pending && capability is IPixelAssetEditor editor
            && capability is IPixelAssetPreviewSource && current() is { } value && editor.Inspect(value.Request) is not null;
    }
    private void Open()
    {
        if (!Controls["open"].IsEnabled || Pending || current() is not { } value || capability is not IPixelAssetPreviewSource source)
        {
            return;
        }

        var opened = source.OpenPixels(value);
        if (!opened.Receipt.Accepted || opened.Draft is null || opened.Palette is null || opened.SourceSha256 is null)
        {
            string sheet = ClassicAssetLayout.SheetName(value.Target.Kind);
            feedback.Text = $"Cannot open this image. Check the {sheet} and UNITS sheets in the scenario or game folder."
                + (sheet is "CITIES" or "UNITS" or "TERRAIN1" or "TERRAIN2" ? " Check EDITORPT.GIF in the game folder for the backdrop." : "");
            return;
        }
        preview = opened;
        selection = value;
        palette = opened.Palette;
        tool.ItemsSource = Enum.GetValues<ClassicPixelTool>().Where(t => t != ClassicPixelTool.Marker || value.Target.Kind == ClassicAssetKind.Unit).ToArray();
        tool.SelectedItem = opened.Draft.Tool;
        brush.SelectedItem = opened.Draft.Brush;
        x.Maximum = opened.Draft.Width - 1;
        y.Maximum = opened.Draft.Height - 1;
        x.Value = y.Value = 0;
        color.Value = opened.Draft.Colors.Left;
        body.IsVisible = true;
        feedback.Text = $"Unsubmitted pixel draft — {value.Name}. Apply writes {ClassicAssetLayout.SheetName(value.Target.Kind)}.BMP in {value.Files.Scenario}.";
        Draw();
        changed();
    }
    internal void Clear()
    {
        ++generation;
        picking?.Cancel();
        picking = null;
        ClearImport();
        if (Draft is { } d)
        {
            d.Cancel();
        }

        preview = null;
        selection = null;
        palette = null;
        body.IsVisible = false;
        canvas.Show(null, null);
        miniature.Show(null, null);
        feedback.Text = "";
    }
    private void SelectColor(ClassicPaintButtons button) => Edit(d => d.SelectColor((byte)(color.Value ?? 0), button));
    private void Edit(Action<ClassicPixelEditor> edit)
    { if (Draft is { } d && picking is null && import is null) { edit(d); Draw(); } }
    private bool CanBulk => capability is IRuleAssetImporter || capability is IUnitAssetImporter;
    private void Draw()
    {
        cells.IsEnabled = !bulkConfirmation.IsVisible;
        Controls["import-use"].IsEnabled = import is not null && !bulkConfirmation.IsVisible;
        Controls["import-all"].IsEnabled = import is { CanImportAll: true } && CanBulk && !bulkConfirmation.IsVisible;
        canvas.Show(Draft, palette);
        miniature.Show(Draft, palette);
        swatches.Show(palette);
        canvas.IsEnabled = swatches.IsEnabled = picking is null && import is null;
        if (Draft is { } d)
        {
            tool.SelectedItem = d.Tool;
            brush.SelectedItem = d.Brush;
            colors.Text = $"Left   {d.Colors.Left}\nRight   {d.Colors.Right}" +
                (d.Kind == ClassicAssetKind.Unit ? $"\nAnchor   {d.Marker.X}, {d.Marker.Y}" : "");
            AutomationProperties.SetName(canvas, $"Pixel canvas {d.Width} by {d.Height}; left color {d.Colors.Left}, right color {d.Colors.Right}; marker {d.Marker.X},{d.Marker.Y}");
        }
        foreach (var key in new[] { "tool", "brush", "color", "x", "y", "left-color", "right-color", "paint", "undo", "clear", "replace", "swap", "previous-left", "previous-right", "import", "apply" })
        {
            Controls[key].IsEnabled = picking is null && import is null;
        }
    }
    private void ClearImport() { if (import is { IsOpen: true }) { import.Cancel(); } import = null; importFile = null; bulkConfirmation.IsVisible = false; importPanel.IsVisible = false; cells.ItemsSource = null; importPreview.Show(null); Draw(); }
    private async Task Choose()
    {
        if (picking is not null || import is not null || Draft is not { } d || palette is null)
        {
            return;
        }

        d.BeginImport();
        int epoch = generation;
        using var cancel = new CancellationTokenSource();
        picking = cancel;
        Draw();
        try
        {
            var file = await picker.PickAsync(d.Kind, cancel.Token);
            if (cancel.IsCancellationRequested || epoch != generation || file is null)
            {
                return;
            }

            importFile = file;
            import = ClassicAssetImport.Open(d.Kind, file.Path, file.Bytes.ToArray(), palette.ToArray());
            cells.ItemsSource = Enumerable.Range(1, import.Count).Select(i => "Source image " + i).ToArray();
            cells.SelectedIndex = 0;
            importPanel.IsVisible = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            if (epoch == generation)
            {
                feedback.Text = "Cannot import this image: " + error.Message;
            }
        }
        finally { if (epoch == generation) { picking = null; Draw(); } }
    }
    private void ImportAll()
    {
        if (!bulkConfirmation.IsVisible || import is not { CanImportAll: true } || importFile is not { } file
            || selection is not { } selected || Draft is not { } draft || picking is not null)
        {
            return;
        }

        InputReceipt receipt;
        int count;
        if (capability is IRuleAssetImporter generic)
        {
            var result = generic.Apply(new(selected.Request, file.Path, file.Bytes, true));
            receipt = result.Receipt;
            count = result.Imported;
        }
        else if (capability is IUnitAssetImporter units)
        {
            var r = selected.Request;
            var result = units.Apply(new(r.Revision, r.Session, r.Row, file.Path, file.Bytes, true));
            receipt = result.Receipt;
            count = result.Imported;
        }
        else
        {
            return;
        }

        bulkConfirmation.IsVisible = false;
        if (!receipt.Accepted)
        { feedback.Text = "Group import was not accepted: " + receipt.Code; Draw(); return; }
        accepted();
        // Refresh the same outer draft, not the newly selected source cell. Preserve its
        // extent/key and both marker values; only the live target becomes the new undo.
        var next = current();
        var refreshed = next is not null && capability is IPixelAssetPreviewSource source ? source.OpenPixels(next) : null;
        if (!draft.IsOpen || next is null || next.Target != selected.Target || next.Request.Parent != selected.Request.Parent
            || next.Request.Session != selected.Request.Session || next.Request.Row != selected.Request.Row
            || refreshed is not { Receipt.Accepted: true, AcceptedSprite: not null, Palette: not null, SourceSha256: not null })
        {
            if (refreshed?.Draft is { IsOpen: true } abandoned)
            {
                abandoned.Cancel();
            }

            Clear();
            changed();
            feedback.Text = $"All {count} images imported and retained. Reopen the pixel editor to continue.";
            return;
        }
        refreshed.Draft?.Cancel();
        draft.RefreshAccepted(refreshed.AcceptedSprite);
        preview = refreshed with { Draft = draft };
        selection = next;
        palette = refreshed.Palette;
        ClearImport();
        changed();
        feedback.Text = $"All {count} images imported. The current pixel draft was refreshed; Cancel retains the accepted group. No sheet file was written.";
    }
    private void Apply()
    {
        if (picking is not null || import is not null || Draft is not { } d || selection is not { } selected
            || palette is null || capability is not IPixelAssetEditor editor)
        {
            return;
        }

        var sprite = d.Snapshot();
        byte[] pixels = new byte[sprite.Width * sprite.Height];
        sprite.CopyPixels(pixels);
        var result = editor.Apply(new(selected.Request, preview!.SourceSha256!, sprite.Width, sprite.Height, sprite.Key,
            new(pixels), palette, new(d.Marker.X, d.Marker.Y), true));
        if (!result.Receipt.Accepted)
        {
            feedback.Text = result.Receipt.Code is "stale_editor" or "stale_target" or "stale_pixels"
            ? "This selection changed. Cancel and reopen the pixel editor." : "Pixel changes were not accepted: " + result.Receipt.Code;
            return;
        }
        Clear();
        accepted();
        changed();
        feedback.Text = result.Exported == true ? "Pixels accepted and classic sheet written. Save in native format to retain them."
            : "Pixels accepted, but the classic sheet could not be written. Save in native format to retain them; retry sheet export separately.";
    }
}

internal sealed class PixelCanvas : Control
{
    private ClassicPixelEditor? draft;
    private IBrush[] colors = [];
    internal bool Preview { get; init; }
    private int scale = 4;
    internal Action? Changed { get; set; }
    internal Control? Palette { get; set; }
    internal void Show(ClassicPixelEditor? value, OwnedList<uint>? palette)
    {
        draft = value;
        scale = Preview ? 1 : value is null || value.Width <= 64 ? 4 : value.Width <= 128 ? 2 : 1;
        Width = (value?.Width ?? 64) * scale;
        Height = (value?.Height ?? 48) * scale;
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left;
        colors = palette?.Select(rgb => (IBrush)new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)((rgb >> 8) & 255), (byte)(rgb & 255)))).ToArray() ?? [];
        InvalidateVisual();
    }
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        context.FillRectangle(Brushes.LightGray, new Rect(Bounds.Size));
        if (draft is not { IsOpen: true } d || colors.Length != 256)
        {
            return;
        }

        var sprite = d.Snapshot();
        for (int y = 0; y < sprite.Height; y++)
        {
            for (int x = 0; x < sprite.Width; x++)
            { byte c = sprite.Pixel(x, y); context.FillRectangle(c == sprite.Key ? ((x + y) % 2 == 0 ? Brushes.White : Brushes.LightGray) : colors[c], new Rect(x * scale, y * scale, scale, scale)); }
        }

        if (!Preview && d.Kind == ClassicAssetKind.Unit)
        { var marker = d.Marker; context.DrawRectangle(null, new Pen(Brushes.Red, 1), new Rect(marker.X * scale, marker.Y * scale, scale, scale)); }
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (draft is not { IsOpen: true } d)
        {
            return;
        }

        var point = e.GetCurrentPoint(this);
        var buttons = (point.Properties.IsLeftButtonPressed ? ClassicPaintButtons.Left : 0)
            | (point.Properties.IsRightButtonPressed ? ClassicPaintButtons.Right : 0);
        if (buttons == 0 || !Inside(point.Position, out int x, out int y))
        {
            return;
        }

        d.Press(x, y, buttons);
        e.Pointer.Capture(this);
        e.Handled = true;
        Changed?.Invoke();
    }
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (draft is not { IsOpen: true, Painting: true } d)
        {
            return;
        }

        if (Inside(e.GetPosition(this), out int x, out int y))
        {
            d.Move(x, y);
        }
        else if (Palette is null || !new Rect(Palette.Bounds.Size).Contains(e.GetPosition(Palette)))
        {
            d.LeaveCanvas();
        }

        Changed?.Invoke();
    }
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    { base.OnPointerReleased(e); if (draft is { IsOpen: true } d) { d.Release(); } e.Pointer.Capture(null); }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (draft is { IsOpen: true } d)
        {
            d.Release();
        }
    }
    private bool Inside(Point p, out int x, out int y)
    { x = (int)Math.Floor(p.X / scale); y = (int)Math.Floor(p.Y / scale); return draft is { } d && x >= 0 && x < d.Width && y >= 0 && y < d.Height; }
}

/// <summary>Logical palette slots; left/right selection remains owned by the pixel draft.</summary>
internal sealed class PixelPalette : Control
{
    private IBrush[] colors = [];
    internal Action<byte, ClassicPaintButtons>? Selected { get; set; }
    internal PixelPalette() { Width = Height = 192; Margin = new Thickness(8, 0, 0, 0); }
    internal void Show(OwnedList<uint>? palette)
    {
        colors = palette?.Select(rgb => (IBrush)new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)((rgb >> 8) & 255), (byte)(rgb & 255)))).ToArray() ?? [];
        InvalidateVisual();
    }
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        for (int i = 0; i < colors.Length; i++)
        {
            context.FillRectangle(colors[i], new Rect(i % 16 * 12, i / 16 * 12, 12, 12));
        }
    }
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        int x = (int)Math.Floor(point.Position.X / 12), y = (int)Math.Floor(point.Position.Y / 12);
        var buttons = (point.Properties.IsLeftButtonPressed ? ClassicPaintButtons.Left : 0) | (point.Properties.IsRightButtonPressed ? ClassicPaintButtons.Right : 0);
        if (x is < 0 or >= 16 || y is < 0 or >= 16 || buttons == 0 || colors.Length != 256)
        {
            return;
        }

        Selected?.Invoke((byte)(y * 16 + x), buttons);
        e.Handled = true;
    }
}
