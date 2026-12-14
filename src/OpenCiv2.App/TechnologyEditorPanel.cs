using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S03 technology and research drafts; accepted actions follow the actual retained command.</summary>
internal sealed class TechnologyEditorPanel : StackPanel
{
    private readonly IWorldEditor editor;
    private readonly Action<CommandId> follow;
    private readonly Action changed;
    private readonly ComboBox civilization = new() { MinWidth = 320 };
    private readonly ListBox knowledge = new() { Height = 180, IsVisible = false, Focusable = true };
    private readonly TextBlock key = new() { Text = "* Known · − Missing prerequisites", TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock summary = new()
    {
        FontWeight = FontWeight.Bold,
        TextWrapping = TextWrapping.Wrap,
        IsVisible = false
    };
    private readonly ComboBox advance = new() { MinWidth = 320 };
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button single, all, research, completeResearch;
    private EditorCivilization[] civilizations = [];
    private WorldEditorTechnologies? inspection;
    private CommandId? pending;
    private int acceptedAdvance;
    private bool updating;
    private EditAction action;
    private enum EditAction { Technology, ResearchChoice, ResearchCompletion }
    internal WorldEditorTechnologies? Inspection => inspection;
    public Dictionary<string, Control> Controls { get; } = [];

    internal TechnologyEditorPanel(IWorldEditor editor, Action<CommandId> follow, Action changed)
    {
        this.editor = editor;
        this.follow = follow;
        this.changed = changed;
        Spacing = 12;
        Add("civilization", civilization);
        Add("advance", advance);
        Add("details", details);
        Add("feedback", feedback);
        single = Button("apply", "Give selected technology", () => Apply(false));
        all = Button("all", "Give all technologies", () => Apply(true));
        research = Button("research", "Choose research…", ChooseResearch);
        completeResearch = Button("complete-research", "Complete current research…", CompleteResearch);
        Children.Add(new TextBlock { Text = "Civilization" });
        Children.Add(civilization);
        Children.Add(details);
        Children.Add(new WrapPanel { Children = { research, completeResearch } });
        Children.Add(key);
        Add("knowledge", knowledge);
        Children.Add(knowledge);
        Children.Add(summary);
        knowledge.SelectionChanged += (_, _) =>
        {
            if (!updating && knowledge.IsVisible)
            { advance.SelectedIndex = knowledge.SelectedIndex; }
        };
        Children.Add(advance);
        Children.Add(new WrapPanel { Children = { single, all } });
        Children.Add(new WrapPanel { Children = { Button("cancel-draft", "Cancel draft", Load), Button("reload", "Reload", Load) } });
        Children.Add(feedback);
        civilization.SelectionChanged += (_, _) => { if (!updating) { ChooseCivilization(); } };
        advance.SelectionChanged += (_, _) => { if (!updating) { feedback.Text = ""; UpdateActions(); } };
    }

    private void Add(string id, Control control)
    {
        Controls.Add(id, control);
        AutomationProperties.SetAutomationId(control, "world-editor.technology." + id);
    }
    private Button Button(string id, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new(0, 0, 8, 0) };
        Add(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    internal void SelectForm(DesktopWorldEditorAction? form)
    {
        bool completion = form == DesktopWorldEditorAction.CompleteResearch;
        bool editing = form == DesktopWorldEditorAction.Technologies;
        Spacing = completion || editing ? 5 : 12;
        knowledge.IsVisible = summary.IsVisible = editing;
        key.IsVisible = advance.IsVisible = !completion && !editing;
        single.IsVisible = all.IsVisible = !completion;
        research.IsVisible = completeResearch.IsVisible = !editing;
        Controls["cancel-draft"].IsVisible = Controls["reload"].IsVisible = !completion && !editing;
        civilization.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
    }
    internal void Clear()
    {
        inspection = null;
        knowledge.ItemsSource = null;
        summary.Text = "";
        pending = null;
        action = EditAction.Technology;
        civilizations = [];
        updating = true;
        civilization.ItemsSource = advance.ItemsSource = null;
        updating = false;
        details.Text = feedback.Text = "";
        UpdateActions();
    }
    internal void Load()
    {
        var selected = civilization.SelectedIndex >= 0 && civilization.SelectedIndex < civilizations.Length
            ? civilizations[civilization.SelectedIndex].Slot : (CivilizationSlot?)null;
        civilizations = editor.InspectCivilizations()?.Civilizations.ToArray() ?? [];
        updating = true;
        civilization.ItemsSource = civilizations.Select(c => c.Adjective + " · " + c.Leader).ToArray();
        int index = Array.FindIndex(civilizations, c => c.Slot == selected);
        civilization.SelectedIndex = civilizations.Length == 0 ? -1 : Math.Max(0, index);
        updating = false;
        ChooseCivilization();
    }
    internal void SelectClassicAction(bool completion)
    {
        int localHuman = editor.InspectControl()?.LocalHuman ?? -1;
        civilization.SelectedIndex = Array.FindIndex(civilizations, c => c.Slot.Value == localHuman);
        if (completion)
        { completeResearch.Focus(); }
        else if (knowledge.IsVisible)
        { knowledge.Focus(); }
        else
        { advance.Focus(); }
    }
    private void ChooseCivilization()
    {
        inspection = civilization.SelectedIndex >= 0 && civilization.SelectedIndex < civilizations.Length
            ? editor.InspectTechnologies(civilizations[civilization.SelectedIndex].Slot) : null;
        updating = true;
        advance.ItemsSource = inspection?.Advances.Select(a => (a.Known ? "* " : a.MissingPrerequisites ? "− " : "") + a.Name).ToArray() ?? [];
        int index = inspection?.Advances.ToList().FindIndex(a => a.Advance == acceptedAdvance) ?? -1;
        advance.SelectedIndex = inspection?.Advances.Count > 0 ? Math.Max(0, index) : -1;
        if (knowledge.IsVisible)
        {
            knowledge.ItemsSource = inspection?.Advances.Select(Entry).ToArray();
            knowledge.SelectedIndex = advance.SelectedIndex;
            if (knowledge.SelectedIndex >= 0)
            { knowledge.ScrollIntoView(knowledge.SelectedIndex); }
        }
        updating = false;
        var selectedCivilization = inspection is null ? null : civilizations.Single(c => c.Slot == inspection.Civilization);
        details.Text = selectedCivilization is null ? "No civilization is available."
            : $"Research: {selectedCivilization.Research} · {selectedCivilization.ResearchProgress}/{selectedCivilization.ResearchCost}"
                + $"\nFuture technologies: {inspection!.FutureTechs}";
        feedback.Text = "";
        Controls["reload"].IsVisible = Controls["cancel-draft"].IsVisible;
        UpdateActions();
    }
    private EditorTechnology? Selected => inspection is not null && advance.SelectedIndex >= 0 && advance.SelectedIndex < inspection.Advances.Count
        ? inspection.Advances[advance.SelectedIndex] : null;
    private static ListBoxItem Entry(EditorTechnology item)
    {
        string state = item.Known ? "Known" : item.MissingPrerequisites ? "Missing prerequisites" : "Unknown";
        var status = new TextBlock
        {
            Text = state,
            FontWeight = item.Known ? FontWeight.Bold : FontWeight.Normal,
            Width = 180,
            TextAlignment = TextAlignment.Right
        };
        DockPanel.SetDock(status, Dock.Right);
        var label = new TextBlock { Text = item.Name, TextTrimming = TextTrimming.CharacterEllipsis };
        var row = new ListBoxItem
        {
            Padding = new(10, 4),
            MinHeight = 30,
            HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
            Content = new DockPanel { Children = { status, label } }
        };
        AutomationProperties.SetName(row, item.Name + ", " + state);
        return row;
    }
    internal EditorTechnology? Selection => Selected;
    private void UpdateActions()
    {
        summary.Text = Selected is { } technology ? technology.Name : "No technology selected";
        single.Content = Selected?.Known == true ? "Remove selected technology" : "Give selected technology";
        all.Content = inspection is { FutureTechs: not 0 } ? "Remove all technologies" : "Give all technologies";
        single.IsEnabled = all.IsEnabled = Selected is not null && pending is null;
        research.IsEnabled = completeResearch.IsEnabled = inspection is not null && pending is null;
    }
    private void Apply(bool applyAll)
    {
        if (inspection is null || Selected is not { } selected || pending is not null)
        { return; }
        Submit(editor.SubmitTechnology(new(inspection.Revision, inspection.Civilization, selected.Advance, applyAll)), EditAction.Technology);
    }
    private void ChooseResearch()
    {
        if (inspection is null || pending is not null)
        { return; }
        Submit(editor.SubmitResearchChoice(new(inspection.Revision, inspection.Civilization)), EditAction.ResearchChoice);
    }
    private void CompleteResearch()
    {
        if (inspection is null || pending is not null)
        { return; }
        Submit(editor.SubmitResearchCompletion(new(inspection.Revision, inspection.Civilization)), EditAction.ResearchCompletion);
    }
    private string PendingText => action switch
    {
        EditAction.ResearchChoice => "Opening research choices…",
        EditAction.ResearchCompletion => "Completing research…",
        _ => "Applying technology edit…"
    };
    private void Submit(CommandUpdate update, EditAction submittedAction)
    {
        if (update.Status == CommandStatus.Rejected)
        {
            Controls["reload"].IsVisible = true;
            feedback.Text = update.Code == "stale_target" ? "The world changed. Reload before applying this draft." : "Edit rejected: " + update.Code;
            return;
        }
        if (submittedAction == EditAction.Technology && Selected is { } selected)
        { acceptedAdvance = selected.Advance; }
        action = submittedAction;
        pending = update.Correlation.Command;
        feedback.Text = PendingText;
        UpdateActions();
        follow(pending.Value);
    }
    internal void Refresh(CommandUpdate? update)
    {
        if (pending is null || update is null || update.Correlation.Command != pending)
        { return; }
        if (!update.Status.Terminal())
        {
            feedback.Text = update.Interaction is null ? PendingText
                : "Answer the game’s question to continue the edit.";
            return;
        }
        pending = null;
        Load();
        string label = action switch
        {
            EditAction.ResearchChoice => "Research choice",
            EditAction.ResearchCompletion => "Research completion",
            _ => "Technology edit"
        };
        feedback.Text = update.Status == CommandStatus.Completed ? label + " applied."
            : update.Status == CommandStatus.Cancelled ? label + " cancelled."
            : label + " stopped: " + update.Code + ". Any changes already applied are retained.";
        changed();
    }
}
