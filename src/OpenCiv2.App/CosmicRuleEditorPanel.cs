using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S04 §7 resource-default edits, exported without changing live cosmic parameters.</summary>
internal sealed class CosmicRuleEditorPanel : StackPanel
{
    private readonly ICosmicRuleEditor port;
    private readonly Action changed;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap }, feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox rows = new();
    private readonly TextBox value = new() { IsUndoEnabled = false };
    private readonly StackPanel editing = new() { Spacing = 8 }, fields = new() { Spacing = 8 };
    private readonly Button begin, stage, finish;
    private CosmicRuleInspection? inspection;
    private CosmicRuleRow[] offered = [];
    private bool updating, dirty, canBegin;
    private CosmicRuleRow? Row => rows.SelectedIndex >= 0 && rows.SelectedIndex < offered.Length ? offered[rows.SelectedIndex] : null;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => inspection?.Open == true;
    internal CosmicRuleEditorPanel(ICosmicRuleEditor port, Action changed)
    {
        this.port = port;
        this.changed = changed;
        Spacing = 10;
        Register("state", state);
        Register("feedback", feedback);
        Register("details", details);
        Register("fields", fields);
        begin = Button("begin", "Load cosmic defaults", Begin);
        Field("parameter", "Parameter", rows);
        fields.Children.Add(details);
        var help = new Expander
        {
            Header = "Effects help",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            Content = new TextBlock
            {
                Text = "The initial draft uses the selected rules file. Stage value limits the entry to its allowed range. Discard restores the last staged number. Export writes the draft for a later game. The saved game keeps its own values.",
                TextWrapping = TextWrapping.Wrap
            }
        };
        Register("help", help);
        fields.Children.Add(help);
        Field("value", "Draft value", value);
        stage = Button("stage", "Stage value", Stage);
        fields.Children.Add(new WrapPanel { Children = { stage, Button("discard", "Discard unstaged value", ShowRow) } });
        editing.Children.Add(fields);
        finish = Button("finish", "Export cosmic draft", Finish);
        editing.Children.Add(new WrapPanel { Children = { finish, Button("cancel", "Cancel draft", Cancel) } });
        editing.Children.Add(Button("reload", "Reload draft", () => { Load(); feedback.Text = "Draft reloaded. Unstaged input discarded."; }));
        Children.Add(state);
        Children.Add(begin);
        Children.Add(editing);
        Children.Add(feedback);
        rows.SelectionChanged += (_, _) =>
        {
            if (updating)
            { return; }
            bool discarded = dirty;
            ShowRow();
            feedback.Text = discarded ? "Unstaged value discarded. Staged values are retained." : "";
        };
        value.TextChanged += (_, _) => { if (!updating) { Refresh(); } };
        editing.IsVisible = false;
    }
    private void Register(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.rule-cosmic." + id); }
    private void Field(string id, string label, Control control)
    { Register(id, control); AutomationProperties.SetName(control, label); fields.Children.Add(RuleEditorField.Row(label, control)); }
    private Button Button(string id, string label, Action action)
    { var button = new Button { Content = label, Margin = new(0, 0, 8, 4) }; Register(id, button); button.Click += (_, _) => action(); return button; }
    internal void Load()
    {
        var selected = Row?.Parameter;
        inspection = port.Inspect();
        updating = true;
        offered = inspection?.Rows.Where(r => r.Description is not null).ToArray() ?? [];
        rows.ItemsSource = offered.Select((r, i) => $"{i + 1}. {r.Description}").ToArray();
        int index = Array.FindIndex(offered, r => r.Parameter == selected);
        rows.SelectedIndex = offered.Length == 0 ? -1 : Math.Max(index, 0);
        updating = false;
        ShowRow();
    }
    private void ShowRow()
    {
        updating = true;
        value.Text = Row?.Value.ToString(CultureInfo.InvariantCulture) ?? "";
        updating = false;
        Refresh();
    }
    internal void Refresh(bool? available = null)
    {
        if (available.HasValue)
        { canBegin = available.Value; }
        dirty = Open && Row is { } row && value.Text != row.Value.ToString(CultureInfo.InvariantCulture);
        begin.IsVisible = !Open;
        begin.IsEnabled = inspection is not null && canBegin;
        editing.IsVisible = Open;
        fields.IsVisible = Row is not null;
        stage.IsEnabled = Open && dirty;
        finish.IsEnabled = Open && !dirty;
        details.Text = Row is { } selected ? $"{selected.Description}\nCurrent game: {selected.Saved}. Staged draft: {selected.Value}. Allowed range: {selected.Minimum}–{selected.Maximum}." : "";
        state.Text = !Open ? "Load cosmic defaults from RULES and parameter descriptions from DEBUG. Exporting a draft leaves the current game's parameters unchanged."
            : "Gameplay and saving are paused. Stage values, then export the draft. Exported values take effect when those rules are loaded. The current game stays unchanged."
                + (offered.Length == 0 ? "\nThe description resource offers no editable rows. You can export the loaded defaults or cancel." : "")
                + (inspection!.Files is { } files ? files.Scenario == files.Home
                    ? $"\nExport writes RULES.BAK in {files.Home}; home RULES.{files.Language} remains unchanged."
                    : $"\nExport writes RULES.{files.Language} in {files.Scenario}; an existing file is backed up as RULES.BAK." : "");
    }
    private void Begin()
    {
        if (port.Inspect() is not { } view)
        { return; }
        var result = port.Apply(new(CosmicRuleEditKind.Begin, view.Revision));
        Load();
        changed();
        feedback.Text = result.Receipt.Accepted ? "Resource defaults loaded. Compare them with the current game before editing." : Message(result.Receipt.Code);
    }
    private void Stage()
    {
        if (inspection is not { Open: true } view || Row is not { } row)
        { return; }
        if (!int.TryParse(value.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
        { feedback.Text = "Enter a whole decimal number between -2147483648 and 2147483647."; return; }
        var result = port.Apply(new(CosmicRuleEditKind.Value, view.Revision, view.Session, row.Parameter, number));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        Load();
        changed();
        feedback.Text = Row!.Value != number ? $"Value limited to {Row.Minimum}–{Row.Maximum} and staged as {Row.Value}." : "Value staged for export. Current game parameters are unchanged.";
    }
    private void Finish()
    {
        if (inspection is not { Open: true } view || dirty)
        { return; }
        var result = port.Apply(new(CosmicRuleEditKind.Finish, view.Revision, view.Session));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        Load();
        changed();
        feedback.Text = (result.Exported == true ? "Cosmic rules exported. Current game parameters are unchanged."
            : "Cosmic rules could not be exported. Current game parameters are unchanged. Check the source RULES file and destination, then load a new draft to retry.")
            + (result.HomeBackup ? " Home output uses RULES.BAK; the home rules file was not replaced." : "");
    }
    internal void Cancel()
    {
        if (port.Inspect() is { Open: true } view)
        {
            var result = port.Apply(new(CosmicRuleEditKind.Cancel, view.Revision, view.Session));
            if (!result.Receipt.Accepted)
            { feedback.Text = Message(result.Receipt.Code); return; }
        }
        Load();
        changed();
        feedback.Text = "Cosmic draft cancelled. Current game parameters are unchanged.";
    }
    private static string Message(string code) => code switch
    {
        "rule_input_failed" => "Could not load RULES/COSMIC or DEBUG/EDITCOSMIC. Check the selected content files, then retry. Gameplay and saving are available again.",
        "stale_target" or "stale_editor" => "The cosmic draft changed. Reload the draft before continuing.",
        "invalid_choice" => "This parameter is not offered by the description resource. Reload the draft and select an available row.",
        _ => "Cosmic editing is unavailable. Complete the current operation and try again."
    };
}
