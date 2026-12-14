using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>S04 §11: selecting and previewing are inert; only confirmation publishes.
/// Bulk publication is independent of the surrounding rule draft.</summary>
internal sealed partial class RuleAssetImportPanel : StackPanel
{
    private readonly IRuleAssetImporter port;
    private readonly IClassicAssetPicker picker;
    private readonly AssetSheetExportPanel export;
    private readonly StackPanel selector = new() { Spacing = 6 };
    private readonly PixelAssetPanel pixels;
    private readonly Action changed, closed;
    private readonly Func<RuleAssetRequest?> current;
    private readonly ComboBox modes = new();
    private readonly ComboBox targets = new();
    private int cityRow;
    private readonly TextBlock question = new() { TextWrapping = TextWrapping.Wrap };
    private RuleAssetRequest? request;
    private sealed record Mode(string Caption, RuleAssetAction Action = RuleAssetAction.Icon, int Choice = 0)
    { public override string ToString() => Caption; }
    private string Retention => request?.Parent == RuleAssetParent.City ? "Closing the editor will retain these images." : "Cancel all rule changes will retain these images.";
    private string Caption => (modes.SelectedItem as Mode)?.Caption ?? "Images";
    private int BulkCount => inspection is { } view ? ClassicAssetLayout.BulkCells(view.Target.Kind).Count() : 0;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap }, feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel draft = new() { Spacing = 8 }, confirmation = new() { Spacing = 8, IsVisible = false };
    private readonly ComboBox cells = new();
    private readonly AssetPreviewControl preview = new();
    private RuleAssetInspection? inspection;
    private ClassicAssetSelection? selected;
    private ClassicAssetImport? import;
    private CancellationTokenSource? picking;
    private int generation;
    private readonly string id;
    private readonly Expander terrainHelp = new()
    {
        Header = "How terrain layers fit together",
        IsVisible = false,
        Content = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = "A resource sits on its base terrain. Forest, hills and mountains each have 16 connected variants. "
                + "Rivers use 16 junctions and four mouths. Coast groups combine four quarters. "
                + "Select a target above to see the current layer. Choose an image file only to preview a replacement."
        }
    };
    private readonly RuleIconSource? icons;
    private readonly RuleIconControl currentImage = new() { Width = 144, Height = 84, IsVisible = false };
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => IsVisible;
    internal RuleAssetImportPanel(IRuleAssetImporter port, IClassicAssetPicker picker, Func<RuleAssetRequest?> current, Action changed, Action closed, string id, RuleIconSource? icons = null)
    {
        this.id = id;
        this.icons = icons;
        this.current = current;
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
        Register("mode", modes);
        Register("target", targets);
        AutomationProperties.SetName(modes, "Image group");
        AutomationProperties.SetName(targets, "Image to edit");
        AutomationProperties.SetName(cells, "Preview source image");
        Children.Add(selector);
        selector.Children.Add(modes);
        selector.Children.Add(new TextBlock { Text = "Image to edit" });
        selector.Children.Add(targets);
        if (icons is not null)
        {
            Register("current-image", currentImage);
            selector.Children.Add(currentImage);
        }
        Register("terrain-help", terrainHelp);
        selector.Children.Add(terrainHelp);
        selector.Children.Add(state);
        selector.Children.Add(Button("choose", "Choose image…", Choose));
        draft.Children.Add(new TextBlock { Text = "Preview image", TextWrapping = TextWrapping.Wrap });
        draft.Children.Add(cells);
        draft.Children.Add(preview);
        draft.Children.Add(Button("import-all", "Import all images…", () => { if (import is { CanImportAll: true }) { confirmation.IsVisible = true; Refresh(); } return Task.CompletedTask; }));
        draft.Children.Add(Button("discard", "Discard selected image", () => { ClearSelection(); Refresh(); return Task.CompletedTask; }));
        confirmation.Children.Add(question);
        confirmation.Children.Add(Button("confirm", "Replace these images now", () => { Apply(); return Task.CompletedTask; }));
        confirmation.Children.Add(Button("decline", "Keep current images", () => { confirmation.IsVisible = false; Refresh(); return Task.CompletedTask; }));
        selector.Children.Add(draft);
        selector.Children.Add(confirmation);
        selector.Children.Add(Button("close", "Close image import", () => { Close(); return Task.CompletedTask; }));
        export = new(port, () => inspection, () =>
        {
            if (inspection is { } prior)
            {
                inspection = port.Inspect(prior.Request with { Revision = current()?.Revision ?? prior.Request.Revision });
            }

            changed();
            request = current();
            inspection = Resolve();
        }, Refresh, id);
        foreach (var item in export.Controls)
        {
            Controls.Add("export." + item.Key, item.Value);
        }

        selector.Children.Add(export);
        pixels = new(port, picker, () => inspection, () => { ClearSelection(); changed(); request = current(); inspection = Resolve(); }, Refresh, id + ".images");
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
            preview.Show(import, "source image");
        };
        modes.SelectionChanged += (_, _) =>
        {
            Reset();
            LoadTargets();
            inspection = Resolve();
            feedback.Text = "";
            Refresh();
        };
        targets.SelectionChanged += (_, _) =>
        {
            Reset();
            if (targets.SelectedItem is TargetChoice { Row: { } row })
            { cityRow = row; }
            inspection = Resolve();
            feedback.Text = "";
            Refresh();
        };
        DetachedFromVisualTree += (_, _) => { Reset(); inspection = null; IsVisible = false; };
    }
    private void Register(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, this.id + ".images." + id); }
    private Button Button(string id, string caption, Func<Task> action)
    {
        var button = new Button { Content = caption };
        Register(id, button);
        button.Click += async (_, _) => await action();
        return button;
    }
    internal void Load()
    {
        Reset();
        request = current();
        cityRow = request?.Row ?? 0;
        terrainHelp.IsExpanded = false;
        terrainHelp.IsVisible = request?.Parent == RuleAssetParent.Terrain;
        Mode[] choices = request?.Parent switch
        {
            RuleAssetParent.City => [new("City images"), new("Fortifications and airbases", RuleAssetAction.Miscellaneous), new("Civilization flags", RuleAssetAction.Miscellaneous, 2)],
            RuleAssetParent.Advance => [new("Technology icons")],
            RuleAssetParent.Improvement => [new("Improvement and wonder icons"), new("Explosions", RuleAssetAction.Miscellaneous, 1), new("Map cursor", RuleAssetAction.Miscellaneous)],
            RuleAssetParent.Terrain => [new("Terrain and resource textures"), new("Terrain details", RuleAssetAction.Miscellaneous),
                new("Rivers and river mouths", RuleAssetAction.River), new("Coastline", RuleAssetAction.Coast)],
            _ => []
        };
        modes.ItemsSource = request is null ? [] : choices.Where(m => port.Inspect(request with { Action = m.Action, Choice = m.Choice }) is not null).ToArray();
        modes.SelectedIndex = 0;
        LoadTargets();
        inspection = Resolve();
        IsVisible = request is not null;
        feedback.Text = "";
        Refresh();
    }
    private RuleAssetInspection? Resolve() => request is not null && modes.SelectedItem is Mode mode && targets.SelectedItem is TargetChoice target
        ? port.Inspect(TargetRequest(mode, target)) : null;
    internal void Clear() { Reset(); request = null; inspection = null; IsVisible = false; }
    internal void Close() { Clear(); closed(); }
    private void Reset() { pixels.Clear(); export.Clear(); ++generation; picking?.Cancel(); picking = null; ClearSelection(); }
    private void ClearSelection()
    { selected = null; import?.Cancel(); import = null; cells.ItemsSource = null; preview.Show(null); confirmation.IsVisible = false; draft.IsVisible = false; }
    private void Refresh()
    {
        if (icons is not null)
        {
            currentImage.Show(inspection is { } item ? icons.TargetImage(item.Target) : null, targets.SelectedItem?.ToString() ?? "City");
        }
        selector.IsVisible = !pixels.Pending;
        pixels.Refresh(picking is null && !confirmation.IsVisible && !export.Pending);
        export.Refresh(picking is null && !confirmation.IsVisible && !pixels.Pending);
        Controls["choose"].IsEnabled = inspection is not null && port is IRuleAssetPreviewSource && picking is null && !confirmation.IsVisible && !export.Pending && !pixels.Pending;
        draft.IsVisible = selected is not null;
        draft.IsEnabled = picking is null && !confirmation.IsVisible && !export.Pending && !pixels.Pending;
        Controls["import-all"].IsEnabled = import is { CanImportAll: true };
        modes.IsEnabled = picking is null && !confirmation.IsVisible && !export.Pending && !pixels.Pending;
        targets.IsEnabled = modes.IsEnabled;
        string sheet = inspection is null ? "" : ClassicAssetLayout.SheetName(inspection.Target.Kind);
        ((Button)Controls["choose"]).Content = inspection is null ? "Choose image…" : $"Choose {sheet} image…";
        ((Button)Controls["import-all"]).Content = $"Import all {BulkCount} images…";
        question.Text = $"Replace all {BulkCount} images in {Caption.ToLowerInvariant()} now? {Retention} Save in native format to keep them.";
        state.Text = inspection is null ? "Image import is unavailable for this selection. Close and reopen after refreshing the editor selection."
            : $"{Caption} — {inspection.Name}\n{targets.SelectedItem}. Choose a BMP or GIF for {sheet} to preview. "
                + (inspection.Target.Kind == ClassicAssetKind.Cursor ? "Use Edit pixels to import or change the cursor." : "Import all replaces the complete image group.");
    }
    private async Task Choose()
    {
        if (picking is not null || confirmation.IsVisible || export.Pending || pixels.Pending || inspection is not { } view || port is not IRuleAssetPreviewSource source)
        { return; }
        int epoch = generation;
        using var cancel = new CancellationTokenSource();
        picking = cancel;
        Refresh();
        try
        {
            var file = await picker.PickAsync(view.Target.Kind, cancel.Token);
            if (cancel.IsCancellationRequested || epoch != generation || file is null)
            { return; }
            var result = source.Preview(view, file);
            if (!result.Receipt.Accepted || result.Import is null)
            { feedback.Text = Message(result.Receipt.Code); return; }
            ClearSelection();
            selected = file;
            import = result.Import;
            var bulk = ClassicAssetLayout.BulkCells(import.Kind).ToHashSet();
            cells.ItemsSource = Enumerable.Range(0, import.Count).Select(i => "Source image " + (i + 1) + (bulk.Contains(i) ? "" : " (preview only)")).ToArray();
            cells.SelectedIndex = 0;
            preview.Show(import, "source image");
            feedback.Text = "Selected " + file.Path + ". Previewing does not change the game.";
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        { if (epoch == generation) { feedback.Text = "Cannot select this image: " + error.Message; } }
        finally { if (epoch == generation) { picking = null; Refresh(); } }
    }
    private void Apply()
    {
        if (picking is not null || !confirmation.IsVisible || import is not { CanImportAll: true } || inspection is not { } view || selected is not { } file)
        { return; }
        var request = view.Request;
        var result = port.Apply(new(request, file.Path, file.Bytes, true));
        confirmation.IsVisible = false;
        if (result.Receipt.Accepted)
        { ClearSelection(); changed(); this.request = current(); inspection = Resolve(); }
        Refresh();
        feedback.Text = result.Receipt.Accepted ? $"All {result.Imported} images imported. {Retention} Save in native format to keep them."
            : Message(result.Receipt.Code);
    }
    private static string Message(string code) => code switch
    {
        "stale_editor" or "stale_target" => "The editor selection changed. Close and reopen image import before continuing.",
        "asset_source_failed" => "The current source sheet could not be loaded. Check the scenario and home image files.",
        "asset_resource_limit" => "These images exceed the game's graphics storage limit.",
        "invalid_image" => "Select a supported indexed image for this group, at most 4 MiB.",
        _ => "Image import is unavailable."
    };
}
