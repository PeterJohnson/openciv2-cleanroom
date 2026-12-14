using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S04 §7 tribe parameters and government/title/commodity drafts.</summary>
internal sealed class TribeRuleEditorPanel : StackPanel
{
    private sealed record Choice(int Value, string Label, bool Imported = false)
    { public override string ToString() => Label; }
    private readonly ITribeRuleEditor port;
    private readonly RuleIconSource? icons;
    private readonly RuleIconControl art = new() { Width = 104, Height = 55, IsVisible = false };
    private readonly Action changed;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap }, feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock leaders = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock cityNames = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Expander cities = new() { Header = "City names" };
    private readonly ComboBox section = new() { ItemsSource = new[] { "Tribes", "Governments and titles", "Commodities" }, SelectedIndex = 0 };
    private readonly ComboBox[] rows = Enumerable.Range(0, 3).Select(_ => new ComboBox()).ToArray();
    private readonly ComboBox[] choices = Enumerable.Range(0, 4).Select(_ => new ComboBox()).ToArray();
    private readonly TextBox[] names = Enumerable.Range(0, 4).Select(_ => new TextBox { IsUndoEnabled = false }).ToArray();
    private readonly StackPanel[] groups = Enumerable.Range(0, 3).Select(_ => new StackPanel { Spacing = 8 }).ToArray();
    private readonly StackPanel editing = new() { Spacing = 10 };
    private readonly Button begin, stage, finish;
    private readonly Button[] rename = new Button[4];
    private TribeRuleInspection? inspection;
    private bool updating, canBegin, fieldsDirty;
    private readonly bool[] nameDirty = new bool[4];
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => inspection?.Open == true;
    internal TribeRuleEditorPanel(ITribeRuleEditor port, Action changed, RuleIconSource? icons = null)
    {
        this.port = port;
        this.icons = icons;
        Register("art", art);
        this.changed = changed;
        Spacing = 10;
        Register("state", state);
        Register("feedback", feedback);
        begin = Button("begin", "Begin editing tribe rules", Begin);
        Field("section", "Rule group", section, editing);
        editing.Children.Add(art);
        Field("tribe", "Tribe (plural · adjective)", rows[0], groups[0]);
        Register("leaders", leaders);
        Register("cities", cities);
        Register("city-list", cityNames);
        groups[0].Children.Add(leaders);
        cities.Content = new ScrollViewer { MaxHeight = 138, Content = cityNames };
        groups[0].Children.Add(cities);
        string[] ids = ["city-style", "attack", "expansion", "civilization"];
        string[] labels = ["City style", "Aggression", "Expansion", "Civilization"];
        for (int i = 0; i < choices.Length; ++i)
        { Field(ids[i], labels[i], choices[i], groups[0]); choices[i].SelectionChanged += (_, _) => Dirty(); }
        stage = Button("stage", "Stage tribe fields", StageFields);
        groups[0].Children.Add(stage);
        Field("government", "Government", rows[1], groups[1]);
        Field("commodity", "Commodity", rows[2], groups[2]);
        string[] nameIds = ["government-name", "male-title", "female-title", "commodity-name"];
        string[] nameLabels = ["Government name", "Male title", "Female title", "Commodity name"];
        for (int i = 0; i < names.Length; ++i)
        {
            int index = i;
            var parent = groups[i == 3 ? 2 : 1];
            Field(nameIds[i], nameLabels[i] + (i == 3 ? " (up to 9 characters)" : " (up to 14 characters)"), names[i], parent);
            rename[i] = Button("rename-" + nameIds[i], "Stage " + nameLabels[i].ToLowerInvariant(), () => Rename(index));
            parent.Children.Add(rename[i]);
            names[i].TextChanged += (_, _) => Dirty();
        }
        for (int i = 0; i < groups.Length; ++i)
        {
            int group = i;
            groups[i].Children.Add(Button("discard-" + i, "Discard unstaged group changes", () => ShowGroup(group)));
            editing.Children.Add(groups[i]);
            rows[i].SelectionChanged += (_, _) =>
            {
                if (updating)
                { return; }
                bool dirty = group == 0 ? fieldsDirty : nameDirty.Skip(group == 1 ? 0 : 3).Take(group == 1 ? 3 : 1).Any(v => v);
                ShowGroup(group);
                feedback.Text = dirty ? "Unstaged row changes discarded. Staged changes are retained." : "";
            };
        }
        finish = Button("finish", "Apply all and export rules", Finish);
        editing.Children.Add(new WrapPanel { Children = { finish, Button("cancel", "Cancel all rule changes", Cancel) } });
        editing.Children.Add(Button("reload", "Reload draft", Load));
        Children.Add(state);
        Children.Add(begin);
        Children.Add(editing);
        Children.Add(feedback);
        section.SelectionChanged += (_, _) => Refresh();
        editing.IsVisible = false;
    }
    private void Register(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.rule-tribe." + id); }
    private void Field(string id, string label, Control control, StackPanel parent)
    { Register(id, control); AutomationProperties.SetName(control, label); parent.Children.Add(RuleEditorField.Row(label, control)); }
    private Button Button(string id, string label, Action action)
    { var button = new Button { Content = label, Margin = new(0, 0, 8, 4) }; Register(id, button); button.Click += (_, _) => action(); return button; }
    private static string Display(string value) => string.IsNullOrWhiteSpace(value) ? "(unnamed)" : value;
    private static int[] Values(TribeRuleValues v) => [v.CityStyle, v.Attack, v.Expansion, v.Civilization];
    private string[] DraftNames()
    {
        var government = inspection!.Governments[rows[1].SelectedIndex];
        return [government.Name, government.MaleTitle, government.FemaleTitle, inspection.Commodities[rows[2].SelectedIndex].Name];
    }
    private void Dirty() { if (!updating) { Refresh(); } }
    internal void Load()
    {
        inspection = port.Inspect();
        RebuildRows();
        for (int i = 0; i < groups.Length; ++i)
        { ShowGroup(i); }
    }
    private void RebuildRows()
    {
        updating = true;
        string[][] items = inspection is null ? [[], [], []] :
        [inspection.Rows.Select((r, i) => $"{i + 1}. {Display(r.Plural)} · {Display(r.Adjective)}").ToArray(),
         inspection.Governments.Select((r, i) => $"{i + 1}. {Display(r.Name)}").ToArray(),
         inspection.Commodities.Select((r, i) => $"{i + 1}. {Display(r.Name)}").ToArray()];
        for (int i = 0; i < rows.Length; ++i)
        { int selected = Math.Max(rows[i].SelectedIndex, 0); rows[i].ItemsSource = items[i]; rows[i].SelectedIndex = items[i].Length == 0 ? -1 : Math.Min(selected, items[i].Length - 1); }
        updating = false;
    }
    private void ShowNames(TribeRuleRow row, TribeRuleInspection view)
    {
        leaders.IsVisible = cities.IsVisible = row.Names is not null;
        if (row.Names is not { } names)
        { return; }
        var same = view.Rows.Select((r, i) => (r, i)).Where(item =>
            string.Equals(item.r.Plural, row.Plural, StringComparison.OrdinalIgnoreCase)).Select(item => item.i + 1).ToArray();
        leaders.Text = $"Leaders   {Display(names.Male)}  ·  {Display(names.Female)}"
            + (names.CurrentLeader is { } current ? $"     Current   {Display(current)}" : "")
            + (same.Length > 1 ? $"\nSame plural on rows {string.Join(", ", same)}." : "");
        cities.Header = $"City names  ·  {Display(names.CityKey)}  ({names.Cities.Count})";
        cityNames.Text = (names.CurrentLeader is null ? "" : "Use Edit King → Identity → Edit names to change the current people and leader. The city list stays with the rule plural.\n")
            + (names.MatchingLists > 1 ? $"{names.MatchingLists} matching lists. The first takes priority.\n" : "")
            + (names.MatchingLists == 0 ? "No matching city list in this game." : string.Join("  ·  ", names.Cities));
        ((ScrollViewer)cities.Content!).ScrollToHome();
    }
    private void ShowGroup(int group)
    {
        if (Open)
        {
            updating = true;
            if (group == 0)
            {
                var row = inspection!.Rows[rows[0].SelectedIndex];
                ShowNames(row, inspection);
                var values = Values(row.Fields);
                string[][] labels = [["Style 1", "Style 2", "Style 3", "Style 4"], ["Peaceful", "Neutral", "Aggressive"], ["Perfectionist", "Neutral", "Expansionist"], ["Militaristic", "Neutral", "Civilized"]];
                for (int i = 0; i < choices.Length; ++i)
                {
                    var items = labels[i].Select((label, value) => new Choice(value, label)).ToList();
                    if (!items.Any(c => c.Value == values[i]))
                    { items.Add(new(values[i], $"Retained value: {values[i]}", true)); }
                    choices[i].ItemsSource = items;
                    choices[i].SelectedIndex = items.FindIndex(c => c.Value == values[i]);
                }
            }
            else
            {
                var values = DraftNames();
                for (int i = group == 1 ? 0 : 3; i < (group == 1 ? 3 : 4); ++i)
                { names[i].Text = values[i]; }
            }
            updating = false;
        }
        Refresh();
    }
    internal void Refresh(bool? available = null)
    {
        var image = !Open ? null : section.SelectedIndex switch
        {
            0 when choices[0].SelectedItem is Choice { Value: >= 0 and < 4 } style => icons?.City(style.Value),
            1 when rows[1].SelectedIndex >= 0 => icons?.Government(rows[1].SelectedIndex),
            _ => null
        };
        art.Show(image, section.SelectedIndex == 0 ? "City style" : "Government");
        if (available.HasValue)
        { canBegin = available.Value; }
        fieldsDirty = false;
        Array.Clear(nameDirty);
        if (Open)
        {
            var values = Values(inspection!.Rows[rows[0].SelectedIndex].Fields);
            fieldsDirty = choices.Where((c, i) => (c.SelectedItem as Choice)?.Value != values[i]).Any();
            var draft = DraftNames();
            for (int i = 0; i < names.Length; ++i)
            { nameDirty[i] = names[i].Text != draft[i]; }
        }
        for (int i = 0; i < groups.Length; ++i)
        { groups[i].IsVisible = section.SelectedIndex == i; }
        for (int i = 0; i < rename.Length; ++i)
        { rename[i].IsEnabled = Open && nameDirty[i]; }
        begin.IsVisible = !Open;
        begin.IsEnabled = inspection is not null && canBegin;
        editing.IsVisible = Open;
        stage.IsEnabled = Open && fieldsDirty;
        finish.IsEnabled = Open && !fieldsDirty && !nameDirty.Any(v => v);
        state.Text = !Open ? "Edit tribe styles and personalities, government titles and trade commodity names. Begin to stage changes."
            : "Gameplay and saving are paused. Stage changes, then Apply all. Cancel all or closing the editor discards the session."
                + (fieldsDirty || nameDirty.Any(v => v) ? "\nUnstaged changes remain in: " + string.Join(", ", new[] { fieldsDirty ? "Tribes" : null, nameDirty.Take(3).Any(v => v) ? "Governments and titles" : null, nameDirty[3] ? "Commodities" : null }.Where(v => v is not null)) + "." : "")
                + (inspection!.Files is { } files ? files.Scenario == files.Home
                    ? $"\nApplying writes RULES.BAK in {files.Home}; home RULES.{files.Language} and CITY.{files.Language} stay unchanged."
                    : $"\nApplying updates an existing CITY.{files.Language} and writes RULES.{files.Language} in {files.Scenario}." : "");
    }
    private void Begin()
    {
        if (port.Inspect() is not { } view)
        { return; }
        var result = port.Apply(new(TribeRuleEditKind.Begin, view.Revision));
        Load();
        changed();
        feedback.Text = result.Receipt.Accepted ? "Rule session opened. Staged changes take effect only when you Apply all." : Message(result.Receipt.Code);
    }
    private void StageFields()
    {
        if (inspection is not { Open: true } view)
        { return; }
        if (choices.Any(c => c.SelectedItem is not Choice { Imported: false }))
        { feedback.Text = "Choose listed values before staging tribe fields. Applying without staging these fields preserves retained values."; return; }
        var v = choices.Select(c => ((Choice)c.SelectedItem!).Value).ToArray();
        var result = port.Apply(new(TribeRuleEditKind.Fields, view.Revision, view.Session, rows[0].SelectedIndex, new(v[0], v[1], v[2], v[3])));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        inspection = port.Inspect();
        ShowGroup(0);
        changed();
        feedback.Text = "Tribe fields staged. Apply all publishes them; Cancel all discards them.";
    }
    private void Rename(int index)
    {
        if (inspection is not { Open: true } view)
        { return; }
        var kind = index == 0 ? TribeRuleEditKind.RenameGovernment : index == 3 ? TribeRuleEditKind.RenameCommodity : TribeRuleEditKind.RenameTitle;
        int row = index == 3 ? rows[2].SelectedIndex : index == 0 ? rows[1].SelectedIndex : rows[1].SelectedIndex * 2 + index - 1;
        var result = port.Apply(new(kind, view.Revision, view.Session, row, Name: names[index].Text ?? ""));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        inspection = port.Inspect();
        RebuildRows();
        updating = true;
        names[index].Text = DraftNames()[index];
        updating = false;
        Refresh();
        changed();
        feedback.Text = "Name staged. Apply all publishes it; Cancel all discards it.";
    }
    private void Finish()
    {
        if (inspection is not { Open: true } view || fieldsDirty || nameDirty.Any(v => v))
        { return; }
        var result = port.Apply(new(TribeRuleEditKind.Finish, view.Revision, view.Session));
        if (!result.Receipt.Accepted)
        { feedback.Text = Message(result.Receipt.Code); return; }
        Load();
        changed();
        feedback.Text = (result.Exported == true ? "Rules applied and exported." : "Rules applied, but RULES output failed. Check the destination and classic text encoding. Accepted changes remain in the game.")
            + (result.HomeBackup ? " Home rules use RULES.BAK; the home rules file was not replaced." : "")
            + "\n" + (result.CityOutput switch
            {
                CityNameOutput.HomeSkipped => "Home CITY file left unchanged.",
                CityNameOutput.Absent => "No CITY file was present; none was created.",
                CityNameOutput.Written => "CITY headers updated.",
                CityNameOutput.Failed => "CITY output failed. Accepted rule changes remain in the game.",
                _ => "CITY output was not attempted."
            });
    }
    internal void Cancel()
    {
        if (port.Inspect() is { Open: true } view)
        {
            var result = port.Apply(new(TribeRuleEditKind.Cancel, view.Revision, view.Session));
            if (!result.Receipt.Accepted)
            { feedback.Text = Message(result.Receipt.Code); return; }
        }
        Load();
        changed();
        feedback.Text = "Rule changes cancelled.";
    }
    private static string Message(string code) => code switch
    {
        "stale_target" or "stale_editor" => "The rule session changed. Reload the draft before continuing.",
        "invalid_choice" => "Choose a listed value. Government names and titles need 1–14 characters; commodities need 1–9 characters.",
        "invalid_rules" => "These rule values cannot be edited here. Reload the draft and check the selected values.",
        _ => "Rule editing is unavailable. Complete the current operation and try again."
    };
}
