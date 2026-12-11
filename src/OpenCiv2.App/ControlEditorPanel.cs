using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S03 §§2–3 control drafts. Selection is pure; Apply retains its inspected revision.</summary>
internal sealed class ControlEditorPanel : StackPanel
{
    private readonly IWorldEditor editor;
    private readonly Action changed;
    private readonly ComboBox action = new() { ItemsSource = new[] { "Set human", "Reveal map", "Toggle reveal" }, SelectedIndex = 0 };
    private readonly ComboBox choice = new();
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button apply;
    private ControlWorldEdit[] choices = [];
    internal WorldEditorControl? Inspection { get; private set; }
    internal Dictionary<string, Control> Controls { get; } = [];

    internal ControlEditorPanel(IWorldEditor editor, Action changed)
    {
        this.editor = editor;
        this.changed = changed;
        Spacing = 10;
        Add("action", action);
        Add("choice", choice);
        Add("feedback", feedback);
        Children.Add(details);
        Children.Add(action);
        Children.Add(choice);
        apply = Button("apply", "Apply", Apply);
        Children.Add(new WrapPanel { Children = { apply, Button("cancel", "Cancel draft", Load), Button("reload", "Reload", Load) } });
        Children.Add(feedback);
        action.SelectionChanged += (_, _) => { feedback.Text = ""; ChooseAction(); };
        choice.SelectionChanged += (_, _) => apply.IsEnabled = Inspection is not null && (action.SelectedIndex == 2 || choice.SelectedIndex >= 0);
    }
    private void Add(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.control." + id); }
    private Button Button(string id, string label, Action callback)
    { var button = new Button { Content = label, Margin = new(0, 0, 8, 0) }; Add(id, button); button.Click += (_, _) => callback(); return button; }
    internal void Clear()
    { Inspection = null; choices = []; choice.ItemsSource = null; details.Text = feedback.Text = ""; apply.IsEnabled = false; }
    internal void Load()
    {
        Inspection = editor.InspectControl();
        feedback.Text = "";
        details.Text = Inspection is { } current
            ? $"Local civilization: {Label(current.Civilizations.Single(c => c.Slot.Value == current.LocalHuman))} · {(current.Revealed ? "Full map" : "Normal map knowledge")}"
            : "Control editing is unavailable until the current operation finishes.";
        ChooseAction();
    }
    internal void SelectReveal(bool reveal) => action.SelectedIndex = reveal ? 1 : 0;
    private void ChooseAction()
    {
        choices = [];
        choice.ItemsSource = null;
        choice.IsVisible = action.SelectedIndex != 2;
        if (Inspection is not { } current)
        { apply.IsEnabled = false; return; }
        if (action.SelectedIndex == 0)
        {
            var humans = current.Civilizations.Where(c => c.Alive && c.Slot.Value != 0).ToArray();
            choices = [.. humans.Select(c => new ControlWorldEdit(ControlWorldEditKind.SetHuman, current.Revision, c.Slot)), new(ControlWorldEditKind.NoHuman, current.Revision)];
            choice.ItemsSource = humans.Select(Label).Append("No human").ToArray();
            choice.SelectedIndex = -1;
        }
        else if (action.SelectedIndex == 1)
        {
            choices = [.. current.Civilizations.Select(c => new ControlWorldEdit(ControlWorldEditKind.CivilizationView, current.Revision, c.Slot)),
                new(ControlWorldEditKind.RevealAll, current.Revision), new(ControlWorldEditKind.NormalView, current.Revision)];
            choice.ItemsSource = current.Civilizations.Select(Label).Concat(["Reveal all", "Normal view"]).ToArray();
            choice.SelectedIndex = current.Civilizations.Count + (current.DefaultRevealAll ? 0 : 1);
        }
        apply.IsEnabled = action.SelectedIndex == 2 || choice.SelectedIndex >= 0;
    }
    private static string Label(EditorControlCivilization civilization) => !string.IsNullOrWhiteSpace(civilization.Name)
        ? civilization.Name : civilization.Slot.Value == 0 ? "Barbarians" : $"Civilization {civilization.Slot.Value}";
    private void Apply()
    {
        if (Inspection is not { } current)
        { return; }
        ControlWorldEdit edit;
        if (action.SelectedIndex == 2)
        { edit = new(ControlWorldEditKind.ToggleReveal, current.Revision); }
        else if (choice.SelectedIndex >= 0 && choice.SelectedIndex < choices.Length)
        { edit = choices[choice.SelectedIndex]; }
        else
        { return; }
        var result = editor.ApplyControl(edit);
        if (result.Accepted)
        {
            changed();
            Load();
            feedback.Text = "Change applied. Cancelling another draft keeps this change.";
        }
        else
        { feedback.Text = result.Code == "stale_target" ? "The game changed. Reload before applying this draft." : "This edit is unavailable. Reload and check your selection."; }
    }
}
