using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>S04 §11: selecting and previewing are inert; only confirmation publishes.
/// Bulk and pixel publication are independent of the outer rule draft.</summary>
internal sealed class UnitAssetImportPanel : StackPanel
{
    private readonly IUnitAssetImporter port;
    private readonly IClassicAssetPicker picker;
    private readonly AssetSheetExportPanel export;
    private readonly StackPanel selector = new() { Spacing = 6 };
    private readonly PixelAssetPanel pixels;
    private readonly Action changed, closed;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap }, feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel draft = new() { Spacing = 8 }, confirmation = new() { Spacing = 8, IsVisible = false };
    private readonly ComboBox cells = new();
    private readonly AssetPreviewControl preview = new();
    private RuleAssetInspection? inspection;
    private ClassicAssetSelection? selected;
    private ClassicAssetImport? import;
    private CancellationTokenSource? picking;
    private int generation;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => IsVisible;
    internal UnitAssetImportPanel(IUnitAssetImporter port, IClassicAssetPicker picker, Action changed, Action closed)
    {
        this.port = port;
        this.picker = picker;
        this.changed = changed;
        this.closed = closed;
        Spacing = 8;
        IsVisible = false;
        Register("state", state);
        Register("feedback", feedback);
        Register("draft", draft);
        Register("confirmation", confirmation);
        Register("cell", cells);
        Register("preview", preview);
        AutomationProperties.SetName(cells, "Preview unit image");
        Children.Add(selector);
        selector.Children.Add(state);
        selector.Children.Add(Button("choose", "Choose UNITS image…", Choose));
        draft.Children.Add(new TextBlock { Text = "Preview image", TextWrapping = TextWrapping.Wrap });
        draft.Children.Add(cells);
        draft.Children.Add(preview);
        draft.Children.Add(Button("import-all", "Import all 63 unit images…", () => { confirmation.IsVisible = true; Refresh(); return Task.CompletedTask; }));
        draft.Children.Add(Button("discard", "Discard selected image", () => { ClearSelection(); Refresh(); return Task.CompletedTask; }));
        confirmation.Children.Add(new TextBlock { Text = "Replace all 63 unit images now? This takes effect immediately and survives Cancel all rule changes. Save in native format to retain the imported images.", TextWrapping = TextWrapping.Wrap });
        confirmation.Children.Add(Button("confirm", "Replace all 63 images now", () => { Apply(); return Task.CompletedTask; }));
        confirmation.Children.Add(Button("decline", "Keep current images", () => { confirmation.IsVisible = false; Refresh(); return Task.CompletedTask; }));
        selector.Children.Add(draft);
        selector.Children.Add(confirmation);
        selector.Children.Add(Button("close", "Close image import", () => { Close(); return Task.CompletedTask; }));
        export = new(port, () => inspection, () =>
        {
            if (inspection is { } prior)
            {
                inspection = port.Inspect(prior.Request.Row);
            }

            changed();
        }, Refresh, "world-editor.rule-unit.images");
        foreach (var item in export.Controls)
        {
            Controls.Add("export." + item.Key, item.Value);
        }

        selector.Children.Add(export);
        pixels = new(port, picker, () => inspection, () => { if (inspection is { } prior) { inspection = port.Inspect(prior.Request.Row); } ClearSelection(); changed(); }, Refresh, "world-editor.rule-unit.images");
        foreach (var item in pixels.Controls)
        {
            Controls.Add("pixel." + item.Key, item.Value);
        }

        Children.Add(pixels);
        Children.Add(feedback);
        cells.SelectionChanged += (_, _) =>
        {
            if (import is null || cells.SelectedIndex < 0)
            { return; }
            import.Select(cells.SelectedIndex);
            preview.Show(import);
        };
        DetachedFromVisualTree += (_, _) => { Reset(); inspection = null; IsVisible = false; };
    }
    private void Register(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.rule-unit.images." + id); }
    private Button Button(string id, string caption, Func<Task> action)
    {
        var button = new Button { Content = caption };
        Register(id, button);
        button.Click += async (_, _) => await action();
        return button;
    }
    internal void Load(int row)
    { Reset(); inspection = port.Inspect(row); IsVisible = inspection is not null; feedback.Text = ""; Refresh(); }
    internal void Close() { Reset(); inspection = null; IsVisible = false; closed(); }
    private void Reset() { pixels.Clear(); export.Clear(); ++generation; picking?.Cancel(); picking = null; ClearSelection(); }
    private void ClearSelection()
    { selected = null; import?.Cancel(); import = null; cells.ItemsSource = null; preview.Show(null); confirmation.IsVisible = false; draft.IsVisible = false; }
    private void Refresh()
    {
        selector.IsVisible = !pixels.Pending;
        pixels.Refresh(picking is null && !confirmation.IsVisible && !export.Pending);
        export.Refresh(picking is null && !confirmation.IsVisible && !pixels.Pending);
        Controls["choose"].IsEnabled = inspection is not null && port is IUnitAssetPreviewSource && picking is null && !confirmation.IsVisible && !export.Pending && !pixels.Pending;
        draft.IsVisible = selected is not null;
        draft.IsEnabled = picking is null && !confirmation.IsVisible && !export.Pending && !pixels.Pending;
        state.Text = inspection is null ? "Unit image import is unavailable."
            : $"Unit images — {inspection.Name}\nChoose a UNITS BMP or GIF to preview. Import all replaces every unit image, including the extra unit sprite.";
    }
    private async Task Choose()
    {
        if (picking is not null || confirmation.IsVisible || export.Pending || pixels.Pending || inspection is not { } view || port is not IUnitAssetPreviewSource source)
        { return; }
        int epoch = generation;
        using var cancel = new CancellationTokenSource();
        picking = cancel;
        Refresh();
        try
        {
            var file = await picker.PickAsync(ClassicAssetKind.Unit, cancel.Token);
            if (cancel.IsCancellationRequested || epoch != generation || file is null)
            { return; }
            var result = source.Preview(view, file);
            if (!result.Receipt.Accepted || result.Import is null)
            { feedback.Text = Message(result.Receipt.Code); return; }
            ClearSelection();
            selected = file;
            import = result.Import;
            cells.ItemsSource = Enumerable.Range(1, import.Count).Select(i => "Unit image " + i).ToArray();
            cells.SelectedIndex = 0;
            preview.Show(import);
            feedback.Text = "Selected " + file.Path + ". Previewing does not change the game.";
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { if (epoch == generation) { feedback.Text = "Cannot select this image: " + error.Message; } }
        finally { if (epoch == generation) { picking = null; Refresh(); } }
    }
    private void Apply()
    {
        if (picking is not null || !confirmation.IsVisible || inspection is not { } view || selected is not { } file)
        { return; }
        var request = view.Request;
        var result = port.Apply(new(request.Revision, request.Session, request.Row, file.Path, file.Bytes, true));
        confirmation.IsVisible = false;
        if (result.Receipt.Accepted)
        { inspection = port.Inspect(request.Row); ClearSelection(); changed(); }
        Refresh();
        feedback.Text = result.Receipt.Accepted ? "All 63 unit images imported. Cancel all rule changes will retain them. Save in native format to keep them."
            : Message(result.Receipt.Code);
    }
    private static string Message(string code) => code switch
    {
        "stale_editor" or "stale_target" => "The unit draft changed. Close and reopen image import before continuing.",
        "asset_source_failed" => "The current UNITS sheet could not be loaded. Check the scenario and home image files.",
        "asset_resource_limit" => "These images exceed the game's graphics storage limit.",
        "invalid_image" => "Select a supported indexed UNITS BMP or GIF, at most 4 MiB.",
        _ => "Unit image import is unavailable."
    };
}

/// <summary>Small exact indexed preview. Draw integral pixel runs and retain the
/// source transparency key; checkerboard colors are presentation only.</summary>
internal sealed class AssetPreviewControl : Control
{
    private ClassicIndexedSprite? sprite;
    private IBrush[] palette = [];
    internal AssetPreviewControl() { Width = 256; Height = 192; HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left; }
    internal void Show(ClassicAssetImport? import, string label = "unit image")
    {
        sprite = import?.Preview;
        palette = import?.Palette.Select(rgb => (IBrush)new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)((rgb >> 8) & 255), (byte)(rgb & 255)))).ToArray() ?? [];
        AutomationProperties.SetName(this, import is null ? "No image selected" : "Preview of " + label + " " + (import.SelectedCell + 1));
        InvalidateVisual();
    }
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        for (int y = 0; y < 12; ++y)
        {
            for (int x = 0; x < 16; ++x)
            { context.FillRectangle((x + y) % 2 == 0 ? Brushes.White : Brushes.LightGray, new Rect(x * 16, y * 16, 16, 16)); }
        }

        if (sprite is null)
        { return; }
        for (int y = 0; y < sprite.Height; ++y)
        {
            for (int x = 0; x < sprite.Width;)
            {
                byte color = sprite.Pixel(x, y);
                int end = x + 1;
                while (end < sprite.Width && sprite.Pixel(end, y) == color)
                { ++end; }
                if (color != sprite.Key)
                { context.FillRectangle(palette[color], new Rect(x * 4, y * 4, (end - x) * 4, 4)); }
                x = end;
            }
        }
    }
}
