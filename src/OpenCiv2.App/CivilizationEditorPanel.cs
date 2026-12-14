using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S03 civilization/turn drafts and retained government decisions through the trusted editor port.</summary>
internal sealed class CivilizationEditorPanel : StackPanel
{
    private readonly IWorldEditor editor;
    private readonly Action changed;
    private readonly Action<CommandId> follow;
    private readonly TextBlock subject = new() { Text = "Civilization or world date" };
    private readonly TextBlock inputLabel = new() { IsVisible = false, FontWeight = FontWeight.Bold };
    private readonly ListBox roster = new() { MaxHeight = 212, IsVisible = false };
    private DesktopWorldEditorAction? form;
    private CommandId? pendingChoice;
    private bool Rulers => form == DesktopWorldEditorAction.Civilization;
    private readonly Button research;
    private EditorCivilization[] counterparts = [];
    internal void SelectForm(DesktopWorldEditorAction? action)
    {
        form = action;
        bool specific = form is DesktopWorldEditorAction.Turn or DesktopWorldEditorAction.Money or DesktopWorldEditorAction.Government;
        subject.IsVisible = civilization.IsVisible = !specific && !Rulers;
        operation.IsVisible = !specific;
        roster.MaxHeight = Rulers ? 90 : 212;
        research.IsVisible = Rulers;
        Spacing = Rulers ? 6 : 12;
        roster.IsVisible = Rulers || specific && form != DesktopWorldEditorAction.Turn;
        inputLabel.IsVisible = form is DesktopWorldEditorAction.Money or DesktopWorldEditorAction.Turn;
        inputLabel.Text = form == DesktopWorldEditorAction.Turn ? "Turn number" : "Gold in treasury  ·  0 to 30,000";
        apply.IsVisible = form != DesktopWorldEditorAction.Government;
    }
    private readonly ComboBox civilization = new() { MinWidth = 320 };
    private readonly ComboBox operation = new() { MinWidth = 320 };
    private readonly ComboBox other = new() { MinWidth = 320 };
    private readonly TextBox value = new() { IsUndoEnabled = false };
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly WrapPanel treaties = new();
    private readonly CheckBox[] flags;
    private readonly Button apply, government;
    private readonly StackPanel nameFields = new() { Spacing = 8, IsVisible = false };
    private readonly TextBox leaderName = new() { IsUndoEnabled = false };
    private readonly TextBox pluralName = new() { IsUndoEnabled = false };
    private readonly TextBox adjectiveName = new() { IsUndoEnabled = false };
    private bool editingNames;
    private WorldEditorCivilizations? inspection;
    private CivilizationWorldEditKind[] operations = [];
    private bool updating;
    public Dictionary<string, Control> Controls { get; } = [];
    internal WorldEditorCivilizations? Inspection => inspection;

    public CivilizationEditorPanel(IWorldEditor editor, Action changed, Action<CommandId> follow)
    {
        this.editor = editor;
        this.changed = changed;
        this.follow = follow;
        Spacing = 12;
        Add("civilization", civilization);
        Add("operation", operation);
        Add("other", other);
        Add("value", value);
        Add("feedback", feedback);
        Add("details", details);
        Add("leader-name", leaderName);
        Add("plural-name", pluralName);
        Add("adjective-name", adjectiveName);
        leaderName.TextChanging += (_, _) => feedback.Text = "";
        pluralName.TextChanging += (_, _) => feedback.Text = "";
        adjectiveName.TextChanging += (_, _) => feedback.Text = "";
        nameFields.Children.Add(new TextBlock { Text = "Leader name (up to 23 characters)" });
        nameFields.Children.Add(leaderName);
        nameFields.Children.Add(new TextBlock { Text = "Civilization plural (up to 23 characters)" });
        nameFields.Children.Add(pluralName);
        nameFields.Children.Add(new TextBlock { Text = "Civilization adjective (up to 23 characters)" });
        nameFields.Children.Add(adjectiveName);
        flags = new[] { "Contact", "Ceasefire", "Peace", "Alliance", "War", "Vendetta", "Embassy" }.Select((label, index) =>
        {
            var checkbox = new CheckBox { Content = label, Margin = new(0, 0, 12, 0) };
            Add("treaty-" + index, checkbox);
            treaties.Children.Add(checkbox);
            return checkbox;
        }).ToArray();
        apply = Button("apply", "Apply", Apply);
        government = Button("government", "Force government…", ChooseGovernment);
        research = Button("research", "Choose research…", ChooseResearch);
        Children.Add(subject);
        Add("roster", roster);
        Children.Add(roster);
        roster.SelectionChanged += (_, _) =>
        {
            if (roster.IsVisible && !updating && roster.SelectedIndex >= 0)
            { civilization.SelectedIndex = roster.SelectedIndex + 1; }
        };
        Children.Add(civilization);
        Children.Add(details);
        Children.Add(government);
        Children.Add(new WrapPanel { Children = { operation, research } });
        Children.Add(other);
        Children.Add(inputLabel);
        Children.Add(value);
        Children.Add(treaties);
        Children.Add(nameFields);
        Children.Add(new WrapPanel { Children = { apply, Button("cancel-draft", "Cancel draft", Load), Button("reload", "Reload", Load) } });
        Children.Add(feedback);
        civilization.SelectionChanged += (_, _) => { if (!updating) { ChooseCivilization(); } };
        operation.SelectionChanged += (_, _) => { if (!updating) { ChooseOperation(); } };
        other.SelectionChanged += (_, _) => { if (!updating) { FillValues(); } };
    }
    private void Add(string id, Control control)
    {
        Controls.Add(id, control);
        AutomationProperties.SetAutomationId(control, "world-editor.civilization." + id);
    }
    private Button Button(string id, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new(0, 0, 8, 0) };
        Add(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    internal void Clear()
    {
        inspection = null;
        pendingChoice = null;
        government.IsVisible = false;
        ClearNames();
        updating = true;
        civilization.ItemsSource = null;
        roster.ItemsSource = null;
        counterparts = [];
        other.ItemsSource = null;
        operation.ItemsSource = null;
        updating = false;
        value.Text = "";
        details.Text = feedback.Text = "";
        operations = [];
        foreach (var flag in flags)
        { flag.IsChecked = false; }
    }
    internal void Load()
    {
        int selected = civilization.SelectedIndex;
        inspection = editor.InspectCivilizations();
        updating = true;
        civilization.ItemsSource = inspection is null ? [] : new[] { "World turn and date" }
            .Concat(inspection.Civilizations.Select(c => c.Adjective + " · " + c.Leader)).ToArray();
        civilization.SelectedIndex = inspection is null ? -1 : Math.Clamp(selected, 0, inspection.Civilizations.Count);
        if (roster.IsVisible && inspection is not null)
        {
            roster.ItemsSource = inspection.Civilizations.Select(c => new ListBoxItem
            {
                MinHeight = 28,
                Padding = new(10, 3),
                Content = $"{c.Slot.Value}  ·  {c.Adjective}  ·  {c.Leader}"
            }).ToArray();
            roster.SelectedIndex = civilization.SelectedIndex - 1;
        }
        updating = false;
        ChooseCivilization();
        feedback.Text = "";
    }
    internal void SelectClassicAction(DesktopWorldEditorAction action)
    {
        int localHuman = editor.InspectControl()?.LocalHuman ?? -1;
        int human = inspection?.Civilizations.ToList().FindIndex(c => c.Slot.Value == localHuman) ?? -1;
        civilization.SelectedIndex = action == DesktopWorldEditorAction.Turn ? 0
            : human >= 0 ? human + 1 : -1;
        if (roster.IsVisible)
        { roster.SelectedIndex = human; }
        ChooseCivilization();
        if (action == DesktopWorldEditorAction.Government)
        { government.Focus(); }
        else if (Rulers)
        { roster.Focus(); }
        else
        { value.Focus(); }
    }
    private EditorCivilization? Selected => inspection is not null && civilization.SelectedIndex > 0
        && civilization.SelectedIndex <= inspection.Civilizations.Count ? inspection.Civilizations[civilization.SelectedIndex - 1] : null;
    private EditorCivilization? Other => other.SelectedIndex >= 0
        && other.SelectedIndex < counterparts.Length ? counterparts[other.SelectedIndex] : null;
    private CivilizationWorldEditKind? Kind => operation.SelectedIndex >= 0 && operation.SelectedIndex < operations.Length
        ? operations[operation.SelectedIndex] : null;
    private void ChooseCivilization()
    {
        operations = inspection is null || civilization.SelectedIndex < 0 ? [] : Selected is null ? [CivilizationWorldEditKind.Turn]
            : Enum.GetValues<CivilizationWorldEditKind>().Where(k => k is not (CivilizationWorldEditKind.Turn or CivilizationWorldEditKind.Names)).ToArray();
        updating = true;
        if (Rulers)
        {
            operations = operations.Where(kind => kind is not (CivilizationWorldEditKind.Treasury or CivilizationWorldEditKind.Turn)).ToArray();
        }
        operation.ItemsSource = operations.Select(k => Rulers ? Group(k) + " · " + Label(k) : Label(k)).ToArray();
        operation.SelectedIndex = operations.Length == 0 ? -1 : 0;
        updating = false;
        ChooseOperation();
    }
    private static string Group(CivilizationWorldEditKind kind) => kind switch
    {
        CivilizationWorldEditKind.Gender or CivilizationWorldEditKind.PrepareNames => "Identity",
        CivilizationWorldEditKind.ResearchProgress or CivilizationWorldEditKind.ClearResearch or CivilizationWorldEditKind.CopyKnowledge => "Science",
        _ => "Diplomacy"
    };
    private static string Label(CivilizationWorldEditKind kind) => kind switch
    {
        CivilizationWorldEditKind.Treasury => "Set treasury",
        CivilizationWorldEditKind.Treaties => "Set treaties",
        CivilizationWorldEditKind.LastContact => "Set last contact turn",
        CivilizationWorldEditKind.Attitude => "Set attitude",
        CivilizationWorldEditKind.Reputation => "Set reputation",
        CivilizationWorldEditKind.ClearAudienceRequests => "Clear audience requests",
        CivilizationWorldEditKind.ResetContactClocks => "Reset all contact clocks to this turn",
        CivilizationWorldEditKind.ResearchProgress => "Set research progress",
        CivilizationWorldEditKind.ClearResearch => "Clear research choice",
        CivilizationWorldEditKind.CopyKnowledge => "Copy knowledge",
        CivilizationWorldEditKind.Gender => "Toggle leader gender",
        CivilizationWorldEditKind.Turn => "Set world turn",
        CivilizationWorldEditKind.PrepareNames => "Edit names",
        _ => "Unknown edit"
    };
    private void ChooseOperation()
    {
        ClearNames();
        var kind = Kind;
        other.IsVisible = kind is CivilizationWorldEditKind.Treaties or CivilizationWorldEditKind.LastContact
            or CivilizationWorldEditKind.Attitude or CivilizationWorldEditKind.CopyKnowledge;
        value.IsVisible = kind is CivilizationWorldEditKind.Treasury or CivilizationWorldEditKind.LastContact or CivilizationWorldEditKind.Attitude
            or CivilizationWorldEditKind.Reputation or CivilizationWorldEditKind.ResearchProgress or CivilizationWorldEditKind.Turn;
        treaties.IsVisible = kind == CivilizationWorldEditKind.Treaties;
        updating = true;
        counterparts = inspection?.Civilizations.Where(c => !Rulers || c.Slot != Selected?.Slot).ToArray() ?? [];
        other.ItemsSource = counterparts.Select(c => c.Adjective + " · " + c.Leader).ToArray();
        other.SelectedIndex = counterparts.Length > 0 ? 0 : -1;
        updating = false;
        FillValues();
    }
    private void FillValues()
    {
        var selected = Selected;
        var relation = selected?.Relations.FirstOrDefault(r => r.Other == Other?.Slot);
        details.Text = inspection is null ? "Editing is unavailable." : selected is null
            ? $"Turn {inspection.Turn}  ·  Calendar year {inspection.Year}\nEnter a turn number to recalculate the date."
            : $"Government: {selected.Government} · {(selected.Human ? "Human" : "AI")}\n"
                + $"{(selected.Female ? "Female" : "Male")} leader · treasury {selected.Treasury} · reputation {selected.Reputation}\n"
                + $"Research: {selected.Research} · {selected.ResearchProgress}/{selected.ResearchCost} · {selected.KnownAdvances} known advances";
        government.IsVisible = !Rulers && selected is not null && form != DesktopWorldEditorAction.Money;
        research.IsEnabled = selected is not null && pendingChoice is null;
        if (Rulers && selected is not null)
        {
            details.Text = $"{selected.Leader} · {selected.Adjective} · {(selected.Female ? "Female" : "Male")} · {selected.Government} · Reputation {selected.Reputation}\n"
                + $"{selected.Research} · {selected.ResearchProgress}/{selected.ResearchCost} · {selected.KnownAdvances} advances";
            if (other.IsVisible && relation is not null && Other is { } target)
            {
                details.Text += $"\n{selected.Leader} → {target.Leader} · Attitude {relation.Attitude} · Last contact {relation.LastContact} · Turn {inspection!.Turn}";
            }
        }
        if (form == DesktopWorldEditorAction.Government)
        { value.IsVisible = false; }
        government.IsEnabled = selected is not null && pendingChoice is null;
        if (government.IsVisible && selected is { Human: false })
        { details.Text += "\nGovernment selection leaves AI civilizations unchanged."; }
        int number = Kind switch
        {
            CivilizationWorldEditKind.Treasury => selected?.Treasury ?? 0,
            CivilizationWorldEditKind.LastContact => relation?.LastContact ?? 0,
            CivilizationWorldEditKind.Attitude => relation?.Attitude ?? 0,
            CivilizationWorldEditKind.Reputation => selected?.Reputation ?? 0,
            CivilizationWorldEditKind.ResearchProgress => selected?.ResearchProgress ?? 0,
            CivilizationWorldEditKind.Turn => inspection?.Turn ?? 0,
            _ => 0
        };
        value.Text = number.ToString(CultureInfo.InvariantCulture);
        var choices = relation?.Treaties;
        bool[] values = [choices?.Contact ?? false, choices?.Ceasefire ?? false, choices?.Peace ?? false,
            choices?.Alliance ?? false, choices?.War ?? false, choices?.Vendetta ?? false, choices?.Embassy ?? false];
        for (int i = 0; i < flags.Length; ++i)
        { flags[i].IsChecked = values[i]; }
        apply.IsEnabled = inspection is not null && Kind is not null && (!other.IsVisible || Other is not null);
        feedback.Text = "";
        apply.Content = form switch
        {
            DesktopWorldEditorAction.Turn => "Set turn",
            DesktopWorldEditorAction.Money => "Set treasury",
            _ => Kind == CivilizationWorldEditKind.PrepareNames ? "Edit names…" : "Apply"
        };
        if (Kind == CivilizationWorldEditKind.PrepareNames)
        { details.Text += "\nStarting a name edit keeps inherited names locally and resets tribe titles to government defaults. Cancel keeps these changes."; }
    }
    private void ChooseResearch()
    {
        if (!Rulers || inspection is null || Selected is not { } selected || pendingChoice is not null)
        { return; }
        var update = editor.SubmitResearchChoice(new(inspection.Revision, selected.Slot));
        if (update.Status == CommandStatus.Rejected)
        {
            feedback.Text = "Research selection is unavailable. Reload and check the ruler.";
            return;
        }
        pendingChoice = update.Correlation.Command;
        research.IsEnabled = false;
        feedback.Text = "Opening research choices…";
        follow(pendingChoice.Value);
    }
    private void ChooseGovernment()
    {
        if (inspection is null || Selected is not { } selected || pendingChoice is not null)
        { return; }
        var update = editor.SubmitGovernmentSelection(new(inspection.Revision, selected.Slot));
        if (update.Status == CommandStatus.Rejected)
        {
            feedback.Text = update.Code == "stale_target" ? "The game changed. Reload before applying this draft."
                : "Government selection is unavailable. Reload and check your selection.";
            return;
        }
        pendingChoice = update.Correlation.Command;
        government.IsEnabled = false;
        feedback.Text = "Opening government choices…";
        follow(pendingChoice.Value);
    }
    internal void Refresh(CommandUpdate? update)
    {
        if (pendingChoice is null || update is null || update.Correlation.Command != pendingChoice)
        { return; }
        if (!update.Status.Terminal())
        {
            feedback.Text = update.Interaction is null ? Rulers ? "Opening research choices…" : "Opening government choices…"
                : "Answer the game’s question to continue the edit.";
            return;
        }
        pendingChoice = null;
        changed();
        if (Rulers)
        {
            feedback.Text = update.Status switch
            {
                CommandStatus.Completed => "Research choice applied.",
                CommandStatus.Cancelled => "Research choice cancelled.",
                _ => "Research selection stopped. Check the current research."
            };
            return;
        }
        feedback.Text = update.Status == CommandStatus.Completed
            ? Selected is { Human: false } ? "AI government unchanged." : "Government selection applied."
            : update.Status == CommandStatus.Cancelled ? "Government selection cancelled."
            : update.Code == "preferences_output_failed" ? "Government changed, but rate preferences could not be saved. Applied rates are retained."
            : "Government selection stopped. Any changes already applied are retained.";
    }
    private void ClearNames()
    {
        editingNames = false;
        nameFields.IsVisible = false;
        leaderName.Text = pluralName.Text = adjectiveName.Text = "";
    }
    private void Apply()
    {
        if (inspection is null || Kind is not { } kind)
        { return; }
        int number = 0;
        if (value.IsVisible && !int.TryParse(value.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        { feedback.Text = "Enter a whole number between -2147483648 and 2147483647."; return; }
        if (other.IsVisible && Other is null)
        { feedback.Text = "Select a civilization."; return; }
        EditorTreatyChoices? choices = treaties.IsVisible ? new(flags[0].IsChecked == true, flags[1].IsChecked == true,
            flags[2].IsChecked == true, flags[3].IsChecked == true, flags[4].IsChecked == true, flags[5].IsChecked == true, flags[6].IsChecked == true) : null;
        CivilizationNameValues? names = editingNames ? new(leaderName.Text ?? "", pluralName.Text ?? "", adjectiveName.Text ?? "") : null;
        if (names is not null && new[] { names.Leader, names.Plural, names.Adjective }.Any(s => s.Contains('\0') || s.EnumerateRunes().Count() > 23))
        { feedback.Text = "Each name must contain at most 23 characters and no NUL character."; return; }
        bool beginNames = kind == CivilizationWorldEditKind.PrepareNames && !editingNames;
        var counterpart = other.IsVisible ? Other?.Slot : null;
        var result = editor.ApplyCivilization(new(editingNames ? CivilizationWorldEditKind.Names : kind,
            inspection.Revision, Selected?.Slot, number, counterpart, choices, names));
        if (result.Accepted)
        {
            changed();
            if (Rulers)
            {
                operation.SelectedIndex = Array.IndexOf(operations, kind);
                if (counterpart is { } target)
                { other.SelectedIndex = Array.FindIndex(counterparts, c => c.Slot == target); }
            }
            if (beginNames)
            {
                operation.SelectedIndex = Array.IndexOf(operations, CivilizationWorldEditKind.PrepareNames);
                var currentNames = Selected!.Names;
                leaderName.Text = currentNames.Leader;
                pluralName.Text = currentNames.Plural;
                adjectiveName.Text = currentNames.Adjective;
                editingNames = true;
                nameFields.IsVisible = true;
                apply.Content = "Apply names";
            }
        }
        feedback.Text = result.Accepted ? "Change applied." : result.Code switch
        {
            "stale_target" => "The game changed. Reload before applying this draft.",
            "editor_busy" => "Wait for the current game operation to finish, then reload.",
            _ => "This edit is unavailable. Reload and check your selection."
        };
        if (beginNames && result.Accepted)
        { feedback.Text = "Name editing prepared. Apply accepts the text; Cancel keeps the inherited names and title reset."; }
    }
}
