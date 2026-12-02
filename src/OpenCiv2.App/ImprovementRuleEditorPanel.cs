using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S04 improvement and wonder definitions staged over the trusted owner port.</summary>
internal sealed class ImprovementRuleEditorPanel : StackPanel
{
    private readonly IImprovementRuleEditor port;
    private readonly Action changed;
    private readonly RuleIconSource? iconSource;
    private readonly RuleIconControl icon = new();
    private readonly RuleAssetImportPanel? images;
    private readonly Button openImages;
    private readonly WrapPanel sessionActions;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock expiryNote = new() { Text = "Expiry is read-only for this wonder.", TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel expiryField = new() { Spacing = 8 };
    private readonly ComboBox rows = new();
    private readonly ComboBox prerequisite = new(), expiry = new();
    private readonly TextBox name = new() { IsUndoEnabled = false };
    private readonly TextBox cost = new() { IsUndoEnabled = false }, upkeep = new() { IsUndoEnabled = false };
    private readonly StackPanel editing = new() { Spacing = 8 };
    private readonly Button begin, stageFields, rename, finish;
    private ImprovementRuleInspection? inspection;
    private bool updating, fieldsDirty, nameDirty, canBegin;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => inspection?.Open == true;
    internal ImprovementRuleEditorPanel(IImprovementRuleEditor port, Action changed, IRuleAssetImporter? assetPort = null, IClassicAssetPicker? assetPicker = null, RuleIconSource? iconSource = null)
    {
        this.port = port;
        this.changed = changed;
        this.iconSource = iconSource;
        Spacing = 10;
        Register("state", state);
        Register("feedback", feedback);
        Register("expiry-note", expiryNote);
        Register("expiry-field", expiryField);
        begin = Button("begin", "Begin editing improvement and wonder rules", Begin);
        Field("improvement", "Improvement or wonder", rows);
        Register("icon", icon);
        editing.Children.Add(icon);
        Field("name", "Name (up to 24 characters)", name);
        rename = Button("rename", "Stage name", Rename);
        editing.Children.Add(rename);
        Field("cost", "Cost in shield rows (0–255)", cost);
        Field("upkeep", "Upkeep (0–255)", upkeep);
        Field("prerequisite", "Required technology", prerequisite);
        Register("expiry", expiry);
        AutomationProperties.SetName(expiry, "Obsolete after technology");
        expiryField.Children.Add(new TextBlock { Text = "Obsolete after technology" });
        expiryField.Children.Add(expiry);
        expiryField.Children.Add(expiryNote);
        editing.Children.Add(expiryField);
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
                () => inspection is { Open: true } view ? new(RuleAssetParent.Improvement, view.Revision, view.Session, rows.SelectedIndex) : null,
                () => { inspection = port.Inspect(); Refresh(); changed(); },
                () => { inspection = port.Inspect(); RebuildNames(Math.Max(rows.SelectedIndex, 0)); ShowRow(); }, "world-editor.rule-improvement");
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
        cost.TextChanged += (_, _) => Dirty();
        upkeep.TextChanged += (_, _) => Dirty();
        foreach (var combo in new[] { prerequisite, expiry })
        { combo.SelectionChanged += (_, _) => Dirty(); }
        editing.IsVisible = false;
    }
    private void Register(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.rule-improvement." + id); }
    private void Field(string id, string label, Control control)
    { Register(id, control); AutomationProperties.SetName(control, label); editing.Children.Add(new TextBlock { Text = label }); editing.Children.Add(control); }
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
        int selected = rows.SelectedIndex >= 0 ? rows.SelectedIndex : 1;
        inspection = port.Inspect();
        RebuildNames(selected);
        ShowRow();
    }
    private void RebuildNames(int selected)
    {
        updating = true;
        rows.ItemsSource = inspection?.Rows.Select((r, i) => $"{i + 1}. {r.Name}" + (r.Wonder ? " (wonder)" : "")).ToArray() ?? [];
        rows.SelectedIndex = inspection is null ? -1 : Math.Min(selected, inspection.Rows.Count - 1);
        string[] advances = inspection?.Advances.Select((name, i) => $"{i + 1}. {name}").ToArray() ?? [];
        int pre = prerequisite.SelectedIndex, end = expiry.SelectedIndex;
        prerequisite.ItemsSource = new[] { "No (unavailable)", "None" }.Concat(advances).ToArray();
        expiry.ItemsSource = new[] { "No", "None" }.Concat(advances).ToArray();
        prerequisite.SelectedIndex = pre;
        expiry.SelectedIndex = end;
        updating = false;
    }
    private void ShowRow(bool resetName = true, bool resetFields = true)
    {
        if (inspection is { Open: true } view && rows.SelectedIndex >= 0 && rows.SelectedIndex < view.Rows.Count)
        {
            var row = view.Rows[rows.SelectedIndex];
            updating = true;
            if (resetName)
            { name.Text = row.Name; nameDirty = false; }
            if (resetFields)
            {
                prerequisite.SelectedIndex = row.Fields.Prerequisite + 2;
                expiry.SelectedIndex = row.Fields.Expiry + 2;
                cost.Text = row.Fields.Cost.ToString(CultureInfo.InvariantCulture);
                upkeep.Text = row.Fields.Upkeep.ToString(CultureInfo.InvariantCulture);
                fieldsDirty = false;
            }
            updating = false;
            expiryField.IsVisible = row.Wonder;
            expiry.IsEnabled = row.EditableExpiry;
            expiryNote.IsVisible = !row.EditableExpiry;
        }
        else
        { fieldsDirty = nameDirty = false; expiryField.IsVisible = false; }
        Refresh();
    }
    internal void Refresh(bool? available = null)
    {
        if (available.HasValue)
        { canBegin = available.Value; }
        // TextChanged can arrive after programmatic updates. Compare the displayed values
        // with the accepted draft instead of treating every notification as user input.
        if (Open && rows.SelectedIndex >= 0 && rows.SelectedIndex < inspection!.Rows.Count)
        {
            var row = inspection.Rows[rows.SelectedIndex];
            nameDirty = name.Text != row.Name;
            fieldsDirty = prerequisite.SelectedIndex != row.Fields.Prerequisite + 2
                || (row.EditableExpiry && expiry.SelectedIndex != row.Fields.Expiry + 2)
                || cost.Text != row.Fields.Cost.ToString(CultureInfo.InvariantCulture)
                || upkeep.Text != row.Fields.Upkeep.ToString(CultureInfo.InvariantCulture);
        }
        else
        { fieldsDirty = nameDirty = false; }
        var iconRow = Open && rows.SelectedIndex >= 0 && rows.SelectedIndex < inspection!.Rows.Count ? inspection.Rows[rows.SelectedIndex] : null;
        icon.Show(iconRow is null ? null : iconSource?.Building(rows.SelectedIndex), iconRow?.Name ?? "improvement");
        begin.IsVisible = !Open;
        begin.IsEnabled = inspection is not null && canBegin;
        sessionActions.IsVisible = Open;
        editing.IsVisible = Open && images?.Open != true;
        editing.IsEnabled = images?.Open != true;
        openImages.IsEnabled = Open && !fieldsDirty && !nameDirty;
        stageFields.IsEnabled = Open && fieldsDirty;
        rename.IsEnabled = Open && nameDirty;
        finish.IsEnabled = Open && !fieldsDirty && !nameDirty && images?.Open != true;
        state.Text = images?.Open == true ? "Rule changes remain staged. Close image import to return to the rule editor, or cancel all rule changes."
            : !Open ? "Edit improvement and wonder definitions for this game. Begin to stage changes."
            : "Gameplay and saving are paused. Stage changes for any rows, then Apply all. Cancel all or closing the editor discards the session."
                + (inspection!.Files is { } files ? files.Scenario == files.Home
                    ? $"\nApplying writes RULES.BAK in {files.Home}; the home RULES.{files.Language} stays unchanged."
                    : $"\nApplying writes RULES.{files.Language} in {files.Scenario}; an existing file is backed up as RULES.BAK." : "");
    }
    private void Begin()
    {
        if (port.Inspect() is not { } view)
        { return; }
        var result = port.Apply(new(ImprovementRuleEditKind.Begin, view.Revision));
        Load();
        changed();
        feedback.Text = result.Receipt.Accepted ? "Rule session opened. Staged changes take effect only when you Apply all." : Message(result.Receipt.Code);
    }
    private void Rename()
    {
        if (inspection is not { Open: true } view)
        { return; }
        var result = port.Apply(new(ImprovementRuleEditKind.Rename, view.Revision, view.Session, rows.SelectedIndex, Name: name.Text ?? ""));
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
        if (!int.TryParse(cost.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            || !int.TryParse(upkeep.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int maintenance))
        { feedback.Text = "Enter whole decimal numbers for cost and upkeep."; return; }
        var result = port.Apply(new(ImprovementRuleEditKind.Fields, view.Revision, view.Session, rows.SelectedIndex,
            new(value, maintenance, prerequisite.SelectedIndex - 2,
                view.Rows[rows.SelectedIndex].EditableExpiry ? expiry.SelectedIndex - 2 : view.Rows[rows.SelectedIndex].Fields.Expiry)));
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
        var result = port.Apply(new(ImprovementRuleEditKind.Finish, view.Revision, view.Session));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        Load();
        changed();
        feedback.Text = result.ClampNotice ? "Cost or upkeep values were limited to 0…255. Review them, then choose Apply all again."
            : (result.Exported == true ? "Rules applied and exported." : "Rules applied, but the file could not be written. Check the destination and classic text encoding. Accepted changes remain in the game.")
                + (result.HomeBackup ? " Home rules use RULES.BAK; the home rules file was not replaced." : "");
    }
    internal void Cancel()
    {
        if (port.Inspect() is { Open: true } view)
        {
            var result = port.Apply(new(ImprovementRuleEditKind.Cancel, view.Revision, view.Session));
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
        "invalid_choice" => "Check the selected values. Names must contain 1–24 characters.",
        _ => "Rule editing is unavailable. Complete the current operation and try again."
    };
}
