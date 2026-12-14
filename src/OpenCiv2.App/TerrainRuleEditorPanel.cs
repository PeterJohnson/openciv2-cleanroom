using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S04 §6 terrain definitions; visibility changes retain all staged control values.</summary>
internal sealed class TerrainRuleEditorPanel : StackPanel
{
    private sealed record Choice(int Value, string Label, bool Imported = false)
    { public override string ToString() => Label; }
    private readonly ITerrainRuleEditor port;
    private readonly RuleIconSource? icons;
    private readonly Grid tileArt = new();
    private readonly RuleIconControl relief = new() { Width = 104, Height = 55 };
    private readonly RuleIconControl resource = new() { Width = 104, Height = 55 };
    private readonly RuleIconControl art = new() { Width = 104, Height = 55, IsVisible = false };
    private readonly Action changed;
    private readonly RuleAssetImportPanel? images;
    private readonly Button openImages;
    private readonly WrapPanel sessionActions;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap }, feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox rows = new();
    private readonly TextBox name = new() { IsUndoEnabled = false };
    private readonly string[] numericNames = ["movement", "defense", "food", "shields", "trade", "irrigation-bonus", "irrigation-time", "mining-bonus", "mining-time"];
    private readonly TextBox[] numbers = Enumerable.Range(0, 9).Select(_ => new TextBox { IsUndoEnabled = false }).ToArray();
    private readonly StackPanel[] numberFields = Enumerable.Range(0, 9).Select(_ => new StackPanel { Spacing = 8 }).ToArray();
    private readonly ComboBox[] choices = Enumerable.Range(0, 5).Select(_ => new ComboBox()).ToArray();
    private readonly StackPanel[] choiceFields = Enumerable.Range(0, 5).Select(_ => new StackPanel { Spacing = 8 }).ToArray();
    private readonly StackPanel editing = new() { Spacing = 8 };
    private readonly Button begin, stage, rename, finish;
    private TerrainRuleInspection? inspection;
    private int[] selectable = [];
    private bool updating, fieldsDirty, nameDirty, canBegin;
    private int Row => rows.SelectedIndex >= 0 && rows.SelectedIndex < selectable.Length ? selectable[rows.SelectedIndex] : -1;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => inspection?.Open == true;
    internal TerrainRuleEditorPanel(ITerrainRuleEditor port, Action changed, IRuleAssetImporter? assetPort = null, IClassicAssetPicker? assetPicker = null, RuleIconSource? icons = null)
    {
        this.port = port;
        this.icons = icons;
        Register("art", art);
        this.changed = changed;
        Spacing = 10;
        Register("state", state);
        Register("feedback", feedback);
        begin = Button("begin", "Begin editing terrain rules", Begin);
        Field("terrain", "Terrain or resource", rows, editing);
        tileArt.Children.Add(art);
        tileArt.Children.Add(relief);
        tileArt.Children.Add(resource);
        openImages = Button("images", "Textures and overlays…", () => { images?.Load(); Refresh(); });
        openImages.IsVisible = assetPort is IRuleAssetPreviewSource;
        editing.Children.Add(new WrapPanel { Children = { tileArt, openImages } });
        Field("name", "Name (up to 14 characters)", name, editing);
        rename = Button("rename", "Stage name", Rename);
        editing.Children.Add(rename);
        string[] labels = ["Movement cost", "Defense factor", "Food", "Shields", "Trade", "Irrigation food bonus", "Irrigation turns", "Mining shield bonus", "Mining turns"];
        for (int i = 0; i < numbers.Length; ++i)
        {
            Field(numericNames[i], labels[i] + " (0–127)", numbers[i], numberFields[i]);
            Register(numericNames[i] + "-field", numberFields[i]);
            numbers[i].TextChanged += (_, _) => Dirty();
        }
        string[] ids = ["irrigation", "irrigation-government", "mining", "mining-government", "transformation"];
        string[] choiceLabels = ["Irrigation result", "AI irrigation government threshold", "Mining result", "AI mining government threshold", "Transformation result"];
        for (int i = 0; i < choices.Length; ++i)
        {
            Field(ids[i], choiceLabels[i], choices[i], choiceFields[i]);
            Register(ids[i] + "-field", choiceFields[i]);
            choices[i].SelectionChanged += (_, _) => Dirty();
        }
        foreach (var field in numberFields.Take(5))
        { editing.Children.Add(field); }
        for (int branch = 0; branch < 2; ++branch)
        {
            editing.Children.Add(choiceFields[branch * 2]);
            editing.Children.Add(numberFields[5 + branch * 2]);
            editing.Children.Add(numberFields[6 + branch * 2]);
            editing.Children.Add(choiceFields[branch * 2 + 1]);
        }
        editing.Children.Add(choiceFields[4]);
        stage = Button("stage", "Stage fields", StageFields);
        editing.Children.Add(new WrapPanel { Children = { stage, Button("discard", "Discard row changes", Load) } });
        finish = Button("finish", "Apply all and export rules", Finish);
        sessionActions = new WrapPanel { Children = { finish, Button("cancel", "Cancel all rule changes", Cancel) } };
        editing.Children.Add(Button("reload", "Reload draft", Load));
        Children.Add(state);
        Children.Add(begin);
        Children.Add(editing);
        if (assetPort is IRuleAssetPreviewSource)
        {
            images = new(assetPort, assetPicker ?? new AvaloniaAssetPicker(() => TopLevel.GetTopLevel(this)),
                () => inspection is { Open: true } view ? new(RuleAssetParent.Terrain, view.Revision, view.Session, Row) : null,
                () => { inspection = port.Inspect(); Refresh(); changed(); },
                () => { inspection = port.Inspect(); RebuildNames(Math.Max(rows.SelectedIndex, 0)); ShowRow(); }, "world-editor.rule-terrain", icons);
            foreach (var item in images.Controls)
            { Controls.Add("images." + item.Key, item.Value); }
            Children.Add(images);
        }
        Children.Add(sessionActions);
        Children.Add(feedback);
        rows.SelectionChanged += (_, _) =>
        {
            if (updating)
            { return; }
            bool dirty = fieldsDirty || nameDirty;
            ShowRow();
            feedback.Text = dirty ? "Unstaged row changes discarded. Staged changes are retained." : "";
        };
        name.TextChanged += (_, _) => Dirty();
        editing.IsVisible = false;
    }
    private void Register(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.rule-terrain." + id); }
    private void Field(string id, string label, Control control, StackPanel parent)
    { Register(id, control); AutomationProperties.SetName(control, label); parent.Children.Add(RuleEditorField.Row(label, control)); }
    private Button Button(string id, string label, Action action)
    { var button = new Button { Content = label, Margin = new(0, 0, 8, 4) }; Register(id, button); button.Click += (_, _) => action(); return button; }
    private static int[] Scalars(TerrainRuleValues f) => [f.Movement, f.Defense, f.Food, f.Shields, f.Trade, f.IrrigationBonus, f.IrrigationTime, f.MiningBonus, f.MiningTime];
    private static int[] References(TerrainRuleValues f) => [f.IrrigationResult, f.IrrigationGovernment, f.MiningResult, f.MiningGovernment, f.Transformation];
    private static string Display(string value) => string.IsNullOrWhiteSpace(value) ? "(unnamed)" : value;
    private void Dirty() { if (!updating) { Refresh(); } }
    internal void Load()
    {
        if (images?.Open == true)
        { images.Close(); }
        int selected = Math.Max(rows.SelectedIndex, 0);
        inspection = port.Inspect();
        RebuildNames(selected);
        ShowRow();
    }
    private void RebuildNames(int selected)
    {
        updating = true;
        selectable = inspection?.Rows.Select((r, i) => (r, i)).Where(v => v.r.Selectable).Select(v => v.i).ToArray() ?? [];
        rows.ItemsSource = selectable.Select(i => $"{i + 1}. {Display(inspection!.Rows[i].Name)}" + (inspection.Rows[i].BaseTerrain ? "" : " (resource)")).ToArray();
        rows.SelectedIndex = selectable.Length == 0 ? -1 : Math.Min(selected, selectable.Length - 1);
        if (Row >= 0)
        { RebuildChoices(choices.Select(c => (c.SelectedItem as Choice)?.Value).ToArray()); }
        updating = false;
    }
    private void RebuildChoices(int?[] selected)
    {
        var retained = References(inspection!.Rows[Row].Fields);
        for (int i = 0; i < choices.Length; ++i)
        {
            bool government = i is 1 or 3;
            var items = government ? inspection.Governments.Select((n, g) => new Choice(g, $"{g + 1}. {Display(n)}")).ToList()
                : inspection.Rows.Take(RuleLimits.BaseTerrains).Select((r, t) => new Choice(t, $"{t + 1}. {Display(r.Name)}")).ToList();
            if (!government)
            {
                items.Insert(0, new(-1, "No result"));
                if (i != 4)
                { items.Insert(0, new(-2, "Improve in place")); }
            }
            if (!items.Any(c => c.Value == retained[i]))
            { items.Add(new(retained[i], retained[i] == -2 ? "Improve in place (retained)" : $"Retained value: {retained[i]}", true)); }
            choices[i].ItemsSource = items;
            choices[i].SelectedIndex = items.FindIndex(c => c.Value == selected[i]);
        }
    }
    private void ShowRow(bool resetName = true, bool resetFields = true)
    {
        if (Open && Row >= 0)
        {
            var row = inspection!.Rows[Row];
            updating = true;
            if (resetName)
            { name.Text = row.Name; }
            if (resetFields)
            {
                RebuildChoices(References(row.Fields).Select(v => (int?)v).ToArray());
                var values = Scalars(row.Fields);
                for (int i = 0; i < numbers.Length; ++i)
                { numbers[i].Text = values[i].ToString(CultureInfo.InvariantCulture); }
            }
            updating = false;
        }
        Refresh();
    }
    internal void Refresh(bool? available = null)
    {
        var layers = Open ? icons?.Terrain(Row) : null;
        string tile = rows.SelectedItem?.ToString() ?? "Terrain";
        art.Show(layers?.ElementAtOrDefault(0), tile);
        relief.Show(layers?.ElementAtOrDefault(1), tile);
        resource.Show(layers?.ElementAtOrDefault(2), tile);
        if (available.HasValue)
        { canBegin = available.Value; }
        if (Open && Row >= 0)
        {
            var row = inspection!.Rows[Row];
            var values = Scalars(row.Fields);
            var refs = References(row.Fields);
            nameDirty = name.Text != row.Name;
            fieldsDirty = numbers.Where((n, i) => n.Text != values[i].ToString(CultureInfo.InvariantCulture)).Any()
                || choices.Where((c, i) => (c.SelectedItem as Choice)?.Value != refs[i]).Any();
            choiceFields[4].IsVisible = row.BaseTerrain;
            for (int branch = 0; branch < 2; ++branch)
            {
                int? result = (choices[branch * 2].SelectedItem as Choice)?.Value;
                choiceFields[branch * 2].IsVisible = row.BaseTerrain;
                numberFields[5 + branch * 2].IsVisible = row.BaseTerrain && result == -2;
                numberFields[6 + branch * 2].IsVisible = row.BaseTerrain && result != -1;
                choiceFields[branch * 2 + 1].IsVisible = row.BaseTerrain && result != -1;
            }
        }
        else
        { fieldsDirty = nameDirty = false; }
        begin.IsVisible = !Open;
        begin.IsEnabled = inspection is not null && canBegin;
        sessionActions.IsVisible = Open;
        editing.IsVisible = Open && images?.Open != true;
        editing.IsEnabled = images?.Open != true;
        openImages.IsEnabled = Open && !fieldsDirty && !nameDirty;
        stage.IsEnabled = Open && fieldsDirty;
        rename.IsEnabled = Open && nameDirty;
        finish.IsEnabled = Open && !fieldsDirty && !nameDirty && images?.Open != true;
        state.Text = images?.Open == true ? "Rule changes remain staged. Close image import to return to the rule editor, or cancel all rule changes."
            : !Open ? "Edit terrain and resource definitions for this game. Begin to stage changes."
            : "Gameplay and saving are paused. Stage row changes, then Apply all. Cancel all or closing the editor discards the session."
                + (inspection!.Files is { } files ? files.Scenario == files.Home
                    ? $"\nApplying writes RULES.BAK in {files.Home}; the home RULES.{files.Language} stays unchanged."
                    : $"\nApplying writes RULES.{files.Language} in {files.Scenario}; an existing file is backed up as RULES.BAK." : "");
    }
    private void Begin()
    {
        if (port.Inspect() is not { } view)
        { return; }
        var result = port.Apply(new(TerrainRuleEditKind.Begin, view.Revision));
        Load();
        changed();
        feedback.Text = result.Receipt.Accepted ? "Rule session opened. Staged changes take effect only when you Apply all." : Message(result.Receipt.Code);
    }
    private void Rename()
    {
        if (inspection is not { Open: true } view || Row < 0)
        { return; }
        var result = port.Apply(new(TerrainRuleEditKind.Rename, view.Revision, view.Session, Row, Name: name.Text ?? ""));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        inspection = port.Inspect();
        RebuildNames(rows.SelectedIndex);
        ShowRow(resetFields: false);
        changed();
        feedback.Text = "Name staged. Apply all publishes it; Cancel all discards it.";
    }
    private void StageFields()
    {
        if (inspection is not { Open: true } view || Row < 0)
        { return; }
        int[] values = new int[numbers.Length];
        for (int i = 0; i < numbers.Length; ++i)
        {
            if (!int.TryParse(numbers[i].Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
            { feedback.Text = "Enter whole decimal numbers for all numeric fields."; return; }
        }
        if (choices.Any(c => c.SelectedItem is not Choice { Imported: false }))
        { feedback.Text = "Choose a listed result and government for each selector before staging fields. Applying without staging fields preserves retained values."; return; }
        var r = choices.Select(c => ((Choice)c.SelectedItem!).Value).ToArray();
        var fields = new TerrainRuleValues(values[0], values[1], values[2], values[3], values[4], r[0], values[5], values[6], r[1], r[2], values[7], values[8], r[3], r[4]);
        var result = port.Apply(new(TerrainRuleEditKind.Fields, view.Revision, view.Session, Row, fields));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        inspection = port.Inspect();
        ShowRow(resetName: false);
        changed();
        feedback.Text = "Fields staged. Apply all publishes them; Cancel all discards them.";
    }
    private void Finish()
    {
        if (inspection is not { Open: true } view || fieldsDirty || nameDirty || images?.Open == true)
        { return; }
        var result = port.Apply(new(TerrainRuleEditKind.Finish, view.Revision, view.Session));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        Load();
        changed();
        feedback.Text = result.ClampNotice ? "Numeric values were limited to 0…127. Review them, then choose Apply all again."
            : (result.Exported == true ? "Rules applied and exported." : "Rules applied, but the file could not be written. Check the destination and classic text encoding. Accepted changes remain in the game.")
                + (result.HomeBackup ? " Home rules use RULES.BAK; the home rules file was not replaced." : "");
    }
    internal void Cancel()
    {
        if (port.Inspect() is { Open: true } view)
        {
            var result = port.Apply(new(TerrainRuleEditKind.Cancel, view.Revision, view.Session));
            if (!result.Receipt.Accepted)
            { feedback.Text = Message(result.Receipt.Code); return; }
        }
        Load();
        changed();
        feedback.Text = "Rule changes cancelled." + (images is null ? "" : " Imported images remain.");
    }
    private static string Message(string code) => code switch
    {
        "stale_target" or "stale_editor" => "The rule session changed. Reload the draft before continuing.",
        "invalid_rules" => "These rule values cannot be edited here. Reload the draft and check the selected values.",
        "invalid_choice" => "Check the selected values. Names must contain 1–14 characters.",
        _ => "Rule editing is unavailable. Complete the current operation and try again."
    };
}
