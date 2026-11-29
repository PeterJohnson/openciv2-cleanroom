using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S03 technology drafts; accepted actions follow the real retained grant command.</summary>
internal sealed class TechnologyEditorPanel : StackPanel
{
    private readonly IWorldEditor editor;
    private readonly Action<CommandId> follow;
    private readonly Action changed;
    private readonly ComboBox civilization = new() { MinWidth = 320 };
    private readonly ComboBox advance = new() { MinWidth = 320 };
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button single, all;
    private EditorCivilization[] civilizations = [];
    private WorldEditorTechnologies? inspection;
    private CommandId? pending;
    private int acceptedAdvance;
    private bool updating;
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
        Children.Add(new TextBlock { Text = "Civilization" });
        Children.Add(civilization);
        Children.Add(details);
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
        details.Text = inspection is null ? "No technologies are available." : $"Future technologies: {inspection.FutureTechs}";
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
    }
    private void Apply(bool applyAll)
    {
        if (inspection is null || Selected is not { } selected || pending is not null)
        { return; }
        var update = editor.SubmitTechnology(new(inspection.Revision, inspection.Civilization, selected.Advance, applyAll));
        if (update.Status == CommandStatus.Rejected)
        {
            feedback.Text = update.Code == "stale_target" ? "The world changed. Reload before applying this draft." : "Edit rejected: " + update.Code;
            return;
        }
        acceptedAdvance = selected.Advance;
        pending = update.Correlation.Command;
        feedback.Text = "Applying technology edit…";
        UpdateActions();
        follow(pending.Value);
    }
    internal void Refresh(CommandUpdate? update)
    {
        if (pending is null || update is null || update.Correlation.Command != pending)
        { return; }
        if (!update.Status.Terminal())
        {
            feedback.Text = update.Interaction is null ? "Applying technology edit…" : "Answer the game’s question to continue the edit.";
            return;
        }
        pending = null;
        Load();
        feedback.Text = update.Status == CommandStatus.Completed ? "Technology edit applied."
            : update.Status == CommandStatus.Cancelled ? "Technology edit cancelled."
            : "Technology edit stopped: " + update.Code + ". Any changes already applied are retained.";
        changed();
    }
}
