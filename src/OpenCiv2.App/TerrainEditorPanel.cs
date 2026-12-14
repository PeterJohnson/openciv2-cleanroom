using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;
namespace OpenCiv2.App;

/// <summary>S03 §4 owned terrain drafts. Explicit Apply commits; repeat carries its feature choices in the request.</summary>
internal sealed class TerrainEditorPanel : StackPanel
{
    private readonly IWorldEditor editor;
    private readonly Action changed;
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox chain = new() { MinWidth = 240 };
    private readonly ComboBox terrain = new() { MinWidth = 240 };
    private readonly WrapPanel features = new();
    private readonly Grid preview = new() { Width = 96, Height = 48 };
    private readonly RuleIconSource? icons;
    internal string Current => details.Text ?? "";
    internal EditorTerrainFeatures? Applied => inspection?.Features;
    internal void ResetFeatures() => lastFeatures = null;
    internal bool TryRepeat(MapPoint point)
    {
        if (lastFeatures is null || editor.InspectTerrain(point) is not { Ocean: false } current)
        { return false; }
        position = point;
        return Commit(new(TerrainWorldEditKind.Features, current.Revision, point, null, (int)lastFeatures.Value));
    }
    private readonly Button apply, prepare, replace, repeat;
    private readonly Dictionary<EditorTerrainFeatures, CheckBox> checks = [];
    private WorldEditorTerrain? inspection;
    private EditorTerrainFeatures? lastFeatures;
    private MapPoint position;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal TerrainEditorPanel(IWorldEditor editor, Action changed, RuleIconSource? icons = null)
    {
        this.editor = editor;
        this.icons = icons;
        terrain.SelectionChanged += (_, _) =>
        {
            preview.Children.Clear();
            if (terrain.SelectedIndex < 0 || icons is null)
            { return; }
            foreach (var layer in icons.Terrain(terrain.SelectedIndex))
            {
                var icon = new RuleIconControl { Width = 96, Height = 48 };
                icon.Show(layer, terrain.SelectedItem?.ToString() ?? "Terrain");
                preview.Children.Add(icon);
            }
        };
        this.changed = changed;
        Spacing = 6;
        Add("chain", chain);
        Add("terrain", terrain);
        Add("feedback", feedback);
        Children.Add(details);
        Children.Add(new TextBlock { Text = "Irrigation terrain choice (applied before features or full terrain replacement)", TextWrapping = TextWrapping.Wrap });
        Children.Add(chain);
        foreach (var choice in Enum.GetValues<EditorTerrainFeatures>().Where(c => c != EditorTerrainFeatures.None))
        {
            var check = new CheckBox { Content = choice.ToString(), MinWidth = 125 };
            checks.Add(choice, check);
            Add(choice.ToString().ToLowerInvariant(), check);
            features.Children.Add(check);
        }
        Children.Add(features);
        apply = Button("apply", "Apply features", () => Apply(TerrainWorldEditKind.Features));
        prepare = Button("prepare", "Apply terrain choice only", () => Apply(TerrainWorldEditKind.Prepare));
        repeat = Button("repeat", "Repeat last features", Repeat);
        Children.Add(new WrapPanel { Children = { apply, prepare, repeat } });
        Children.Add(new TextBlock { Text = "Full terrain replacement keeps features and exploration. Choosing the original terrain keeps an applied irrigation choice.", TextWrapping = TextWrapping.Wrap });
        DockPanel.SetDock(preview, Dock.Right);
        Children.Add(new DockPanel { Children = { preview, terrain } });
        replace = Button("replace", "Replace terrain", () => Apply(TerrainWorldEditKind.Terrain));
        Children.Add(new WrapPanel { Children = { replace, Button("cancel", "Cancel draft", () => Load(position)), Button("reload", "Reload tile", () => Load(position)) } });
        Children.Add(feedback);
    }
    private void Add(string id, Control control) { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.terrain." + id); }
    private Button Button(string id, string label, Action action)
    { var button = new Button { Content = label, Margin = new(0, 0, 8, 0) }; Add(id, button); button.Click += (_, _) => action(); return button; }
    internal void Clear()
    { inspection = null; chain.ItemsSource = terrain.ItemsSource = null; details.Text = feedback.Text = ""; }
    internal void Load(MapPoint point)
    {
        position = point;
        inspection = editor.InspectTerrain(point);
        feedback.Text = "";
        chain.ItemsSource = inspection?.Chain.Select(t => t.Name).ToArray() ?? [];
        terrain.ItemsSource = inspection?.Types.Select(t => t.Name).ToArray() ?? [];
        chain.SelectedIndex = inspection is { Chain.Count: > 0 } ? 0 : -1;
        terrain.SelectedIndex = inspection?.OriginalTerrain ?? -1;
        foreach (var (choice, check) in checks)
        {
            check.IsChecked = inspection?.Features.HasFlag(choice) == true;
        }

        bool land = inspection is { Ocean: false };
        chain.IsEnabled = features.IsEnabled = apply.IsEnabled = prepare.IsEnabled = land;
        replace.IsEnabled = inspection is not null;
        repeat.IsEnabled = land && lastFeatures is not null;
        repeat.IsVisible = lastFeatures is not null;
        details.Text = inspection is null ? "Terrain editing is unavailable here. City tiles and invalid irrigation chains cannot be edited."
            : $"Tile {point.X}, {point.Y} · {inspection.Types[inspection.OriginalTerrain].Name}";
    }
    private EditorTerrainFeatures Selected() => checks.Aggregate(EditorTerrainFeatures.None, (value, item) => item.Value.IsChecked == true ? value | item.Key : value);
    private void Apply(TerrainWorldEditKind kind)
    {
        if (inspection is not { } current)
        {
            return;
        }

        int? selected = current.Ocean ? null : current.Chain[chain.SelectedIndex].Value;
        int value = kind == TerrainWorldEditKind.Features ? (int)Selected() : kind == TerrainWorldEditKind.Terrain ? terrain.SelectedIndex : 0;
        Commit(new(kind, current.Revision, position, selected, value));
    }
    private void Repeat()
    {
        if (inspection is not { Ocean: false } current || lastFeatures is not { } saved)
        {
            return;
        }

        Commit(new(TerrainWorldEditKind.Features, current.Revision, position, null, (int)saved));
    }
    private bool Commit(TerrainWorldEdit edit)
    {
        var result = editor.ApplyTerrain(edit);
        if (result.Accepted)
        {
            if (edit.Kind == TerrainWorldEditKind.Features)
            {
                lastFeatures = (EditorTerrainFeatures)edit.Value;
            }

            Load(position);
            changed();
            feedback.Text = $"Applied at {position.X}, {position.Y}. Cancel keeps this change.";
        }
        else
        {
            feedback.Text = result.Code == "stale_target" ? "The game changed. Reload before applying this draft." : "This terrain edit is unavailable. Reload and check the tile.";
        }
        return result.Accepted;
    }
}
