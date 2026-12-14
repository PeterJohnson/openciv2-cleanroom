using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S03 §7 scenario parameter drafts. Painting and draft changes never publish game state.</summary>
internal sealed class ScenarioEditorPanel : StackPanel
{
    private readonly IWorldEditor editor;
    private readonly Action changed;
    private readonly ComboBox operation = new() { MinWidth = 320 };
    private readonly ComboBox civilization = new() { MinWidth = 320 };
    private readonly TextBox value = new() { IsUndoEnabled = false };
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock hint = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ListBox settings = new() { Height = 360, Width = 272, IsVisible = false, Margin = new(0, 0, 12, 0) };
    private readonly TextBlock title = new() { FontWeight = FontWeight.Bold, FontSize = 17, IsVisible = false };
    internal bool ParametersOnly
    {
        get => settings.IsVisible;
        set
        {
            settings.IsVisible = title.IsVisible = value;
            operation.IsVisible = !value;
            foreach (var control in Children.Skip(1))
            { control.IsVisible = !value; }
        }
    }
    private readonly Button apply;
    private WorldEditorScenario? inspection;
    private bool updating;
    private static readonly (ScenarioWorldEditKind Kind, string Label)[] Operations =
    [
        (ScenarioWorldEditKind.Name, "Scenario name"),
        (ScenarioWorldEditKind.TechnologyParadigm, "Research cost multiplier (tenths)"),
        (ScenarioWorldEditKind.YearIncrement, "Calendar increment"),
        (ScenarioWorldEditKind.StartYear, "Starting year"),
        (ScenarioWorldEditKind.MaximumTurns, "Maximum turns"),
        (ScenarioWorldEditKind.RevolutionRestriction, "Toggle revolution restriction"),
        (ScenarioWorldEditKind.ObjectiveVictory, "Toggle objective victory"),
        (ScenarioWorldEditKind.WonderObjectives, "Toggle wonders as objectives"),
        (ScenarioWorldEditKind.ObjectiveCivilization, "Objective civilization"),
        (ScenarioWorldEditKind.DecisiveVictory, "Decisive victory threshold"),
        (ScenarioWorldEditKind.MarginalVictory, "Marginal victory threshold"),
        (ScenarioWorldEditKind.MarginalDefeat, "Marginal defeat threshold"),
        (ScenarioWorldEditKind.DecisiveDefeat, "Decisive defeat threshold"),
        (ScenarioWorldEditKind.GovernmentLock, "Toggle government lock"),
        (ScenarioWorldEditKind.NoConquestTechnology, "Toggle no conquest technology"),
        (ScenarioWorldEditKind.NoPollution, "Toggle no pollution"),
        (ScenarioWorldEditKind.HistoricalAi, "Toggle historical WWII AI"),
        (ScenarioWorldEditKind.AssignUnowned, "Assign unowned tiles to barbarians"),
        (ScenarioWorldEditKind.ClearEmptyOwners, "Clear owners on empty tiles"),
        (ScenarioWorldEditKind.Reveal, "Reveal map permanently"),
        (ScenarioWorldEditKind.Cover, "Cover map")
    ];
    internal Dictionary<string, Control> Controls { get; } = [];
    public ScenarioEditorPanel(IWorldEditor editor, Action changed)
    {
        this.editor = editor;
        this.changed = changed;
        Spacing = 12;
        Add("operation", operation);
        Add("civilization", civilization);
        Add("value", value);
        Add("details", details);
        Add("hint", hint);
        Add("feedback", feedback);
        apply = Button("apply", "Apply", Apply);
        Add("list", settings);
        settings.ItemsSource = Operations.Select(o => new ListBoxItem
        {
            MinHeight = 30,
            Padding = new(7, 4),
            Content = o.Label
        }).ToArray();
        settings.SelectionChanged += (_, _) =>
        {
            if (settings.IsVisible && !updating && settings.SelectedIndex >= 0)
            { operation.SelectedIndex = settings.SelectedIndex; }
        };
        DockPanel.SetDock(settings, Dock.Left);
        var buttons = new WrapPanel
        {
            Children = { apply, Button("cancel-draft", "Cancel draft", () => Load(false)),
            Button("reload", "Reload", () => Load(true)) }
        };
        Children.Add(new DockPanel
        {
            Children = { settings, new StackPanel { Spacing = 7, Children = { details, operation, title, hint, value, civilization, buttons, feedback } } }
        });
        operation.SelectionChanged += (_, _) => { if (!updating) { Fill(); } };
        value.TextChanging += (_, _) => feedback.Text = "";
        civilization.SelectionChanged += (_, _) => feedback.Text = "";
    }
    private void Add(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.scenario." + id); }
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
        updating = true;
        operation.ItemsSource = null;
        civilization.ItemsSource = null;
        updating = false;
        value.Text = details.Text = hint.Text = feedback.Text = "";
        apply.IsEnabled = false;
    }
    internal void Load(bool prepare = true)
    {
        inspection = editor.InspectScenario();
        if (prepare && inspection is not null)
        {
            var result = editor.ApplyScenario(new(ScenarioWorldEditKind.Refresh, inspection.Revision));
            if (!result.Accepted)
            { Clear(); return; }
            inspection = editor.InspectScenario();
            changed();
        }
        int selected = operation.SelectedIndex;
        updating = true;
        operation.ItemsSource = inspection is null ? [] : Operations.Select(o => o.Label).ToArray();
        operation.SelectedIndex = inspection is null ? -1 : Math.Clamp(selected, 0, Operations.Length - 1);
        settings.SelectedIndex = operation.SelectedIndex;
        civilization.ItemsSource = inspection?.Civilizations.Select(c => c.Name).ToArray() ?? [];
        updating = false;
        Fill();
    }
    private void Fill()
    {
        apply.IsEnabled = inspection is not null && operation.SelectedIndex >= 0;
        if (inspection is not { } state || operation.SelectedIndex < 0)
        {
            return;
        }

        var kind = Operations[operation.SelectedIndex].Kind;
        title.Text = Operations[operation.SelectedIndex].Label;
        var flags = state.Options;
        string objective = state.Civilizations.FirstOrDefault(c => c.Slot.Value == state.ObjectiveCivilization)?.Name
            ?? $"Unknown ({state.ObjectiveCivilization})";
        string name = string.IsNullOrWhiteSpace(state.Name) ? "Untitled" : state.Name;
        details.Text = $"{name} · {(state.Active ? "Scenario active" : "Scenario inactive")}\nTurn {state.Turn} · Year {state.Year}\n"
            + $"Start {state.StartYear} · Increment {state.YearIncrement} · Limit {state.MaximumTurns}\n"
            + $"Research cost {state.TechnologyParadigm}/10\n"
            + $"Objectives for {objective}: {state.OwnedObjectives} / {state.TotalObjectives} total\n"
            + $"Victory thresholds: decisive {state.VictoryThresholds[0]}, marginal {state.VictoryThresholds[1]}\n"
            + $"Defeat thresholds: marginal {state.VictoryThresholds[2]}, decisive {state.VictoryThresholds[3]}\n"
            + $"Objective victory: {On(flags.ObjectiveVictory)} · Wonders as objectives: {On(flags.WonderObjectives)}\n"
            + $"Revolution restriction: {On(flags.RevolutionRestriction)} · Government lock: {On(flags.GovernmentLock)}\n"
            + $"No conquest technology: {On(flags.NoConquestTechnology)} · No pollution: {On(flags.NoPollution)}\n"
            + $"Historical WWII AI: {On(flags.HistoricalAi)} · Permanent reveal: {On(flags.WholeMapReveal)}";
        civilization.IsVisible = kind == ScenarioWorldEditKind.ObjectiveCivilization;
        civilization.SelectedIndex = state.ObjectiveCivilization is >= 0 and < 8 ? state.ObjectiveCivilization : -1;
        bool number = kind is >= ScenarioWorldEditKind.TechnologyParadigm and <= ScenarioWorldEditKind.MaximumTurns
            or >= ScenarioWorldEditKind.DecisiveVictory and <= ScenarioWorldEditKind.DecisiveDefeat;
        value.IsVisible = number || kind == ScenarioWorldEditKind.Name;
        value.Text = kind switch
        {
            ScenarioWorldEditKind.Name => state.Name,
            ScenarioWorldEditKind.TechnologyParadigm => state.TechnologyParadigm.ToString(CultureInfo.InvariantCulture),
            ScenarioWorldEditKind.YearIncrement => state.YearIncrement.ToString(CultureInfo.InvariantCulture),
            ScenarioWorldEditKind.StartYear => state.StartYear.ToString(CultureInfo.InvariantCulture),
            ScenarioWorldEditKind.MaximumTurns => state.MaximumTurns.ToString(CultureInfo.InvariantCulture),
            >= ScenarioWorldEditKind.DecisiveVictory and <= ScenarioWorldEditKind.DecisiveDefeat => state.VictoryThresholds[(int)kind - (int)ScenarioWorldEditKind.DecisiveVictory].ToString(CultureInfo.InvariantCulture),
            _ => ""
        };
        hint.Text = kind switch
        {
            ScenarioWorldEditKind.Name => "Up to 24 characters.",
            ScenarioWorldEditKind.TechnologyParadigm => "10 gives normal research cost. Applied when scenario rules are active.",
            ScenarioWorldEditKind.Reveal => "Shows every tile and city, updating remembered features and city sizes.",
            ScenarioWorldEditKind.Cover => "Hides empty tiles; occupied tiles remain visible to their owner. Remembered features and cities are retained.",
            ScenarioWorldEditKind.AssignUnowned => "Assigns tiles with no owner to civilization 0; fertility is retained.",
            ScenarioWorldEditKind.ClearEmptyOwners => "Clears ownership where no unit or city feature is present; fertility is retained.",
            ScenarioWorldEditKind.MaximumTurns => "0 uses the normal end date.",
            ScenarioWorldEditKind.YearIncrement => "Negative increments use monthly dates.",
            >= ScenarioWorldEditKind.DecisiveVictory and <= ScenarioWorldEditKind.DecisiveDefeat => "Threshold order is preserved as entered.",
            _ => "Changes take effect when the owning game rule next uses this setting."
        };
        feedback.Text = "";
        static string On(bool value) => value ? "On" : "Off";
    }
    private void Apply()
    {
        if (inspection is null || operation.SelectedIndex < 0)
        {
            return;
        }

        var kind = Operations[operation.SelectedIndex].Kind;
        int number = 0;
        if (kind != ScenarioWorldEditKind.Name && value.IsVisible
            && !int.TryParse(value.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
        { feedback.Text = "Enter a whole number."; return; }
        if (civilization.IsVisible)
        {
            if (civilization.SelectedIndex < 0)
            { feedback.Text = "Choose an objective civilization."; return; }
            number = civilization.SelectedIndex;
        }
        var result = editor.ApplyScenario(new(kind, inspection.Revision, number, kind == ScenarioWorldEditKind.Name ? value.Text ?? "" : null));
        if (!result.Accepted)
        {
            feedback.Text = result.Code == "stale_target" ? "The game changed. Reload before applying this draft."
                : "The edit was not applied. Check the value and reload if the game changed.";
            return;
        }
        Load(false);
        changed();
        feedback.Text = "Applied.";
    }
}
