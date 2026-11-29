using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S03 §4 creation choices over the trusted port. Preferences live with this game view;
/// pending contact decisions belong to the session, including when this panel closes.</summary>
internal sealed class UnitCreationEditorPanel : StackPanel
{
    private readonly IWorldEditor editor;
    private readonly Action<CommandId> follow;
    private readonly Action changed;
    private readonly ComboBox owner = new() { MinWidth = 260 };
    private readonly ComboBox type = new() { MinWidth = 260 };
    private readonly CheckBox veteran = new() { Content = "Veteran" };
    private readonly CheckBox obsolete = new() { Content = "Show obsolete units" };
    private readonly CheckBox prerequisites = new() { Content = "Ignore technology prerequisites" };
    private readonly TextBlock details = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button create;
    private WorldEditorUnitCreation? inspection;
    private CivilizationSlot? retainedOwner;
    private int? localHuman;
    private int lastType = -1;
    private MapPoint position;
    private CommandId? pending;
    private bool updating;
    internal WorldEditorUnitCreation? Inspection => inspection;
    public Dictionary<string, Control> Controls { get; } = [];
    internal UnitCreationEditorPanel(IWorldEditor editor, Action<CommandId> follow, Action changed)
    {
        this.editor = editor;
        this.follow = follow;
        this.changed = changed;
        Spacing = 12;
        Add("owner", owner);
        Add("type", type);
        Add("veteran", veteran);
        Add("obsolete", obsolete);
        Add("prerequisites", prerequisites);
        Add("details", details);
        Add("feedback", feedback);
        create = Button("create", "Create unit", Create);
        Children.Add(details);
        Children.Add(new TextBlock { Text = "Owner" });
        Children.Add(owner);
        Children.Add(new TextBlock { Text = "Unit type" });
        Children.Add(type);
        Children.Add(veteran);
        Children.Add(obsolete);
        Children.Add(prerequisites);
        Children.Add(new WrapPanel { Children = { create, Button("cancel", "Cancel draft", () => { lastType = -1; Load(position); }), Button("reload", "Reload", () => Load(position)) } });
        Children.Add(feedback);
        owner.SelectionChanged += (_, _) =>
        {
            if (updating || inspection is null || owner.SelectedIndex < 0 || owner.SelectedIndex >= inspection.Owners.Count)
            { return; }
            retainedOwner = inspection.Owners[owner.SelectedIndex].Slot;
            Load(position);
        };
        type.SelectionChanged += (_, _) =>
        {
            if (updating)
            { return; }
            if (Selected is { } selected)
            { lastType = selected.Type; }
            feedback.Text = "";
            UpdateActions();
        };
        veteran.IsCheckedChanged += (_, _) => RebuildTypes();
        obsolete.IsCheckedChanged += (_, _) => RebuildTypes();
        prerequisites.IsCheckedChanged += (_, _) => RebuildTypes();
    }
    private void Add(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.creation." + id); }
    private Button Button(string id, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new(0, 0, 8, 0) };
        Add(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    private void RebuildTypes()
    { if (!updating) { lastType = -1; Load(position); } }
    internal void Clear()
    {
        inspection = null;
        updating = true;
        owner.ItemsSource = type.ItemsSource = null;
        updating = false;
        details.Text = feedback.Text = "";
        UpdateActions();
    }
    internal void Load(MapPoint point)
    {
        position = point;
        var initial = editor.InspectUnitCreation(retainedOwner ?? new(0), obsolete.IsChecked == true, prerequisites.IsChecked == true);
        if (initial is null)
        { Clear(); return; }
        if (initial.LocalHuman != localHuman)
        {
            localHuman = initial.LocalHuman;
            retainedOwner = initial.LocalHuman is >= 0 and < EntityLimits.Civilizations ? new((byte)initial.LocalHuman) : null;
        }
        inspection = retainedOwner is { } selectedOwner
            ? editor.InspectUnitCreation(selectedOwner, obsolete.IsChecked == true, prerequisites.IsChecked == true) : null;
        if (inspection is null)
        { Clear(); return; }
        // A settled owner cannot still have this command pending; closing a panel never cancels it.
        pending = null;
        updating = true;
        owner.ItemsSource = inspection.Owners.Select(c => string.IsNullOrWhiteSpace(c.Name) ? $"Civilization {c.Slot.Value}" : c.Name).ToArray();
        owner.SelectedIndex = inspection.Owners.ToList().FindIndex(c => c.Slot == retainedOwner);
        type.ItemsSource = inspection.Types.Select(t => (veteran.IsChecked == true ? "Veteran " : "")
            + (string.IsNullOrWhiteSpace(t.Name) ? $"Unit type {t.Type}" : t.Name)).ToArray();
        if (lastType < 0 && inspection.Types.Count > 0)
        { lastType = inspection.Types[0].Type; }
        type.SelectedIndex = inspection.Types.ToList().FindIndex(t => t.Type == lastType);
        updating = false;
        details.Text = $"Create a unit at ({position.X}, {position.Y})."
            + (owner.SelectedIndex < 0 ? $" Retained owner: civilization {inspection.Owner.Value}. Choose an owner to change it." : "");
        feedback.Text = inspection.Types.Count == 0 ? "No unit types are available with these settings."
            : Selected is null ? "The previous unit type is unavailable. Choose another type or change the filters." : "";
        UpdateActions();
    }
    private EditorUnitCreationType? Selected => inspection is not null && type.SelectedIndex >= 0 && type.SelectedIndex < inspection.Types.Count
        ? inspection.Types[type.SelectedIndex] : null;
    private void UpdateActions() => create.IsEnabled = inspection is not null && Selected is not null && pending is null;
    private void Create()
    {
        if (inspection is null || Selected is not { } selected || pending is not null)
        { return; }
        var update = editor.SubmitUnitCreation(new(inspection.Revision, inspection.Owner, selected.Type, position,
            veteran.IsChecked == true, obsolete.IsChecked == true, prerequisites.IsChecked == true));
        if (update.Status == CommandStatus.Rejected)
        {
            feedback.Text = update.Code == "stale_target" ? "The world changed. Reload before creating this unit." : "Creation rejected: " + update.Code;
            return;
        }
        lastType = selected.Type;
        pending = update.Correlation.Command;
        feedback.Text = "Creating unit…";
        UpdateActions();
        follow(pending.Value);
    }
    internal void Refresh(CommandUpdate? update)
    {
        if (pending is null || update is null || update.Correlation.Command != pending)
        { return; }
        if (!update.Status.Terminal())
        { feedback.Text = update.Interaction is null ? "Creating unit…" : "Answer the game’s question to finish creating the unit."; return; }
        pending = null;
        Load(position);
        feedback.Text = update.Status == CommandStatus.Completed ? update.Code == "unit_capacity" ? "No unit was created: unit capacity reached." : "Unit created."
            : update.Status == CommandStatus.Cancelled ? "Unit creation cancelled."
            : update.Code == "created_unit_unavailable" ? "The created unit is no longer available."
            : "Creation stopped: " + update.Code + ". Any changes already applied are retained.";
        changed();
    }
}
