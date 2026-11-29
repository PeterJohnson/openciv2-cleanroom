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
    private readonly ComboBox advance = new() { MinWidth = 320 };
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button single, all, research;
    private EditorCivilization[] civilizations = [];
    private WorldEditorTechnologies? inspection;
    private CommandId? pending;
    private int acceptedAdvance;
    private bool updating, choosingResearch;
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
        Children.Add(new TextBlock { Text = "Civilization" });
        Children.Add(civilization);
        Children.Add(details);
        Children.Add(research);
        Children.Add(new TextBlock { Text = "* Known · − Missing prerequisites", TextWrapping = TextWrapping.Wrap });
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
    internal void Clear()
    {
        inspection = null;
        pending = null;
        choosingResearch = false;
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
    private void ChooseCivilization()
    {
        inspection = civilization.SelectedIndex >= 0 && civilization.SelectedIndex < civilizations.Length
            ? editor.InspectTechnologies(civilizations[civilization.SelectedIndex].Slot) : null;
        updating = true;
        advance.ItemsSource = inspection?.Advances.Select(a => (a.Known ? "* " : a.MissingPrerequisites ? "− " : "") + a.Name).ToArray() ?? [];
        int index = inspection?.Advances.ToList().FindIndex(a => a.Advance == acceptedAdvance) ?? -1;
        advance.SelectedIndex = inspection?.Advances.Count > 0 ? Math.Max(0, index) : -1;
        updating = false;
        var selectedCivilization = inspection is null ? null : civilizations.Single(c => c.Slot == inspection.Civilization);
        details.Text = selectedCivilization is null ? "No civilization is available."
            : $"Research: {selectedCivilization.Research} · {selectedCivilization.ResearchProgress}/{selectedCivilization.ResearchCost}"
                + $"\nFuture technologies: {inspection!.FutureTechs}";
        feedback.Text = "";
        UpdateActions();
    }
    private EditorTechnology? Selected => inspection is not null && advance.SelectedIndex >= 0 && advance.SelectedIndex < inspection.Advances.Count
        ? inspection.Advances[advance.SelectedIndex] : null;
    private void UpdateActions()
    {
        single.Content = Selected?.Known == true ? "Remove selected technology" : "Give selected technology";
        all.Content = inspection is { FutureTechs: not 0 } ? "Remove all technologies" : "Give all technologies";
        single.IsEnabled = all.IsEnabled = Selected is not null && pending is null;
        research.IsEnabled = inspection is not null && pending is null;
    }
    private void Apply(bool applyAll)
    {
        if (inspection is null || Selected is not { } selected || pending is not null)
        { return; }
        Submit(editor.SubmitTechnology(new(inspection.Revision, inspection.Civilization, selected.Advance, applyAll)), false);
    }
    private void ChooseResearch()
    {
        if (inspection is null || pending is not null)
        { return; }
        Submit(editor.SubmitResearchChoice(new(inspection.Revision, inspection.Civilization)), true);
    }
    private void Submit(CommandUpdate update, bool researchChoice)
    {
        if (update.Status == CommandStatus.Rejected)
        {
            feedback.Text = update.Code == "stale_target" ? "The world changed. Reload before applying this draft." : "Edit rejected: " + update.Code;
            return;
        }
        if (!researchChoice && Selected is { } selected)
        { acceptedAdvance = selected.Advance; }
        choosingResearch = researchChoice;
        pending = update.Correlation.Command;
        feedback.Text = choosingResearch ? "Opening research choices…" : "Applying technology edit…";
        UpdateActions();
        follow(pending.Value);
    }
    internal void Refresh(CommandUpdate? update)
    {
        if (pending is null || update is null || update.Correlation.Command != pending)
        { return; }
        if (!update.Status.Terminal())
        {
            feedback.Text = update.Interaction is null ? choosingResearch ? "Opening research choices…" : "Applying technology edit…"
                : "Answer the game’s question to continue the edit.";
            return;
        }
        pending = null;
        Load();
        string action = choosingResearch ? "Research choice" : "Technology edit";
        feedback.Text = update.Status == CommandStatus.Completed ? action + " applied."
            : update.Status == CommandStatus.Cancelled ? action + " cancelled."
            : action + " stopped: " + update.Code + ". Any changes already applied are retained.";
        changed();
    }
}
