using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S04 technology definitions staged over the trusted owner port.</summary>
internal sealed class AdvanceRuleEditorPanel : StackPanel
{
    private readonly IAdvanceRuleEditor port;
    private readonly Action changed;
    private readonly RuleIconSource? iconSource;
    private readonly RuleIconControl icon = new();
    private readonly RuleAssetImportPanel? images;
    private readonly Button openImages;
    private readonly WrapPanel sessionActions;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock usage = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox rows = new();
    private readonly ComboBox first = new(), second = new();
    private readonly ComboBox epoch = new() { ItemsSource = new[] { "Ancient", "Renaissance", "Industrial", "Modern" } };
    private readonly ComboBox category = new() { ItemsSource = new[] { "Military", "Economic", "Social", "Academic", "Applied" } };
    private readonly TextBox name = new() { IsUndoEnabled = false };
    private readonly TextBox ai = new() { IsUndoEnabled = false }, civilized = new() { IsUndoEnabled = false };
    private readonly StackPanel editing = new() { Spacing = 8 };
    private readonly Button begin, stageFields, rename, finish;
    private AdvanceRuleInspection? inspection;
    private bool updating, fieldsDirty, nameDirty;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => inspection?.Open == true;
    internal AdvanceRuleEditorPanel(IAdvanceRuleEditor port, Action changed, IRuleAssetImporter? assetPort = null, IClassicAssetPicker? assetPicker = null, RuleIconSource? iconSource = null)
    {
        this.port = port;
        this.changed = changed;
        this.iconSource = iconSource;
        Spacing = 10;
        Register("state", state);
        Register("feedback", feedback);
        Register("usage", usage);
        begin = Button("begin", "Begin editing technology rules", Begin);
        Field("technology", "Technology", rows);
        Register("icon", icon);
        var help = new Expander
        {
            Header = "Technology help and dependencies",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            Content = new StackPanel
            {
                Spacing = 5,
                Children =
                {
                    new TextBlock
                    {
                        Text = "Choose None for an empty prerequisite. No makes the advance unavailable. Stage a name separately from its prerequisites, epoch and AI values. Select Apply all to check the complete tree and write the rules.",
                        TextWrapping = TextWrapping.Wrap
                    },
                    new TextBlock { Text = "Current game usage before applying the draft", FontWeight = FontWeight.Bold },
                    new ScrollViewer { Content = usage, MaxHeight = 130 }
                }
            }
        };
        Register("help", help);
        editing.Children.Add(new DockPanel { Children = { icon, help } });
        Field("name", "Name (up to 19 characters)", name);
        rename = Button("rename", "Stage name", Rename);
        editing.Children.Add(rename);
        Field("first", "First prerequisite", first);
        Field("second", "Second prerequisite", second);
        Field("epoch", "Epoch", epoch);
        Field("category", "Category", category);
        Field("ai", "AI value (−128 to 127)", ai);
        Field("civilized", "Civilized AI modifier (−128 to 127)", civilized);
        stageFields = Button("stage", "Stage fields", StageFields);
        editing.Children.Add(new WrapPanel { Children = { stageFields, Button("discard", "Discard row changes", Load) } });
        openImages = Button("images", "Import images…", () => { images?.Load(); Refresh(); });
        openImages.IsVisible = assetPort is IRuleAssetPreviewSource;
        editing.Children.Add(openImages);
        finish = Button("finish", "Apply all and export rules", Finish);
        sessionActions = new WrapPanel { Children = { finish, Button("cancel", "Cancel all rule changes", Cancel) } };
        editing.Children.Add(Button("reload", "Reload draft", Load));
        Children.Add(state);
        Children.Add(begin);
        Children.Add(editing);
        if (assetPort is IRuleAssetPreviewSource)
        {
            images = new(assetPort, assetPicker ?? new AvaloniaAssetPicker(() => TopLevel.GetTopLevel(this)),
                () => inspection is { Open: true } view ? new(RuleAssetParent.Advance, view.Revision, view.Session, rows.SelectedIndex) : null,
                () => { inspection = port.Inspect(); Refresh(); changed(); },
                () => { inspection = port.Inspect(); RebuildNames(Math.Max(rows.SelectedIndex, 0)); ShowRow(); }, "world-editor.rule-technology");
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
            bool discarded = fieldsDirty || nameDirty;
            ShowRow();
            feedback.Text = discarded ? "Unstaged row changes discarded. Staged changes are retained." : "";
        };
        name.TextChanged += (_, _) => Dirty();
        ai.TextChanged += (_, _) => Dirty();
        civilized.TextChanged += (_, _) => Dirty();
        foreach (var combo in new[] { first, second, epoch, category })
        { combo.SelectionChanged += (_, _) => Dirty(); }
        editing.IsVisible = false;
    }
    private void Register(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.rule-technology." + id); }
    private void Field(string id, string label, Control control)
    { Register(id, control); AutomationProperties.SetName(control, label); editing.Children.Add(RuleEditorField.Row(label, control)); }
    private Button Button(string id, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new(0, 0, 8, 4) };
        Register(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    private void Dirty() { if (!updating) { Refresh(); } }
    internal void Load()
    {
        if (images?.Open == true)
        { images.Close(); }
        int selected = Math.Max(0, rows.SelectedIndex);
        inspection = port.Inspect();
        RebuildNames(selected);
        ShowRow();
    }
    private void RebuildNames(int selected)
    {
        updating = true;
        rows.ItemsSource = inspection?.Rows.Select((r, i) => $"{i + 1}. {r.Name}" + (r.Enabled ? "" : " (disabled)")).ToArray() ?? [];
        rows.SelectedIndex = inspection is null ? -1 : Math.Min(selected, inspection.Rows.Count - 1);
        string[] choices = new[] { "No (unavailable)", "None" }.Concat(inspection?.Rows.Select((r, i) => $"{i + 1}. {r.Name}") ?? []).ToArray();
        int p1 = first.SelectedIndex, p2 = second.SelectedIndex;
        first.ItemsSource = choices;
        second.ItemsSource = choices;
        first.SelectedIndex = p1;
        second.SelectedIndex = p2;
        updating = false;
    }
    private void ShowRow(bool resetName = true, bool resetFields = true)
    {
        if (inspection is { Open: true } view && rows.SelectedIndex is >= 0 and < 100)
        {
            var row = view.Rows[rows.SelectedIndex];
            updating = true;
            if (resetName)
            { name.Text = row.Name; nameDirty = false; }
            if (resetFields)
            {
                first.SelectedIndex = row.Fields.First + 2;
                second.SelectedIndex = row.Fields.Second + 2;
                epoch.SelectedIndex = row.Fields.Epoch;
                category.SelectedIndex = row.Fields.Category;
                ai.Text = row.Fields.AiValue.ToString(CultureInfo.InvariantCulture);
                civilized.Text = row.Fields.CivilizedAiModifier.ToString(CultureInfo.InvariantCulture);
                fieldsDirty = false;
            }
            updating = false;
            var dependencies = port.Usage(rows.SelectedIndex);
            usage.Text = dependencies is null || dependencies.Count == 0 ? "No units or technologies require this technology."
                : string.Join("\n", dependencies.Select(d => (d.Unit ? "Unit: " : "Technology: ") + d.Name
                    + (d.OtherPrerequisite is null ? "" : " and " + d.OtherPrerequisite)));
        }
        else
        { fieldsDirty = nameDirty = false; usage.Text = ""; }
        Refresh();
    }
    internal void Refresh(bool available = true)
    {
        // TextChanged can arrive after programmatic updates. Compare the displayed values
        // with the accepted draft instead of treating every notification as user input.
        if (Open && rows.SelectedIndex >= 0 && rows.SelectedIndex < inspection!.Rows.Count)
        {
            var row = inspection.Rows[rows.SelectedIndex];
            nameDirty = name.Text != row.Name;
            fieldsDirty = first.SelectedIndex != row.Fields.First + 2 || second.SelectedIndex != row.Fields.Second + 2
                || epoch.SelectedIndex != row.Fields.Epoch || category.SelectedIndex != row.Fields.Category
                || ai.Text != row.Fields.AiValue.ToString(CultureInfo.InvariantCulture)
                || civilized.Text != row.Fields.CivilizedAiModifier.ToString(CultureInfo.InvariantCulture);
        }
        else
        { fieldsDirty = nameDirty = false; }
        var iconRow = Open && rows.SelectedIndex >= 0 && rows.SelectedIndex < inspection!.Rows.Count ? inspection.Rows[rows.SelectedIndex] : null;
        icon.Show(iconRow is null ? null : iconSource?.Technology(iconRow.Fields.Category, iconRow.Fields.Epoch), iconRow?.Name ?? "technology");
        begin.IsVisible = !Open;
        begin.IsEnabled = inspection is not null && available;
        sessionActions.IsVisible = Open;
        editing.IsVisible = Open && images?.Open != true;
        editing.IsEnabled = images?.Open != true;
        openImages.IsEnabled = Open && !fieldsDirty && !nameDirty;
        stageFields.IsEnabled = Open && fieldsDirty;
        rename.IsEnabled = Open && nameDirty;
        finish.IsEnabled = Open && !fieldsDirty && !nameDirty && images?.Open != true;
        state.Text = images?.Open == true ? "Rule changes remain staged. Close image import to return to the rule editor, or cancel all rule changes."
            : !Open ? "Edit technology definitions for this game. Begin to stage changes."
            : "Gameplay and saving are paused. Stage changes for any rows, then Apply all. Cancel all or closing the editor discards the session."
                + (inspection!.Files is { } files ? files.Scenario == files.Home
                    ? $"\nApplying writes RULES.BAK in {files.Home}; the home RULES.{files.Language} stays unchanged."
                    : $"\nApplying writes RULES.{files.Language} in {files.Scenario}; an existing file is backed up as RULES.BAK." : "");
    }
    private void Begin()
    {
        if (port.Inspect() is not { } view)
        { return; }
        var result = port.Apply(new(AdvanceRuleEditKind.Begin, view.Revision));
        Load();
        changed();
        feedback.Text = result.Receipt.Accepted ? "Rule session opened. Staged changes take effect only when you Apply all." : Message(result.Receipt.Code);
    }
    private void Rename()
    {
        if (inspection is not { Open: true } view)
        { return; }
        var result = port.Apply(new(AdvanceRuleEditKind.Rename, view.Revision, view.Session, rows.SelectedIndex, Name: name.Text ?? ""));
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
        if (inspection is not { Open: true } view)
        { return; }
        if (!int.TryParse(ai.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            || !int.TryParse(civilized.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int modifier))
        { feedback.Text = "Enter whole decimal numbers for both AI fields."; return; }
        var result = port.Apply(new(AdvanceRuleEditKind.Fields, view.Revision, view.Session, rows.SelectedIndex,
            new(first.SelectedIndex - 2, second.SelectedIndex - 2, epoch.SelectedIndex, category.SelectedIndex, value, modifier)));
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
        var result = port.Apply(new(AdvanceRuleEditKind.Finish, view.Revision, view.Session));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        Load();
        changed();
        feedback.Text = result.ClampNotice ? "Some AI values were limited to −128…127. Review them, then choose Apply all again."
            : (result.Exported == true ? "Rules applied and exported." : "Rules applied, but the file could not be written. Check the destination and classic text encoding. Accepted changes remain in the game.")
                + (result.HomeBackup ? " Home rules use RULES.BAK; the home rules file was not replaced." : "");
    }
    internal void Cancel()
    {
        if (port.Inspect() is { Open: true } view)
        {
            var result = port.Apply(new(AdvanceRuleEditKind.Cancel, view.Revision, view.Session));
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
        "invalid_rules" => "The prerequisite graph cannot be applied. Remove cycles through disabled technologies, then try again.",
        "invalid_choice" => "Check the selected values. Names must contain 1–19 characters.",
        _ => "Rule editing is unavailable. Complete the current operation and try again."
    };
}
