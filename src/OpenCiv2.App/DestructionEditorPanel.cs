using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S03 §3 explicit destruction drafts over the trusted editor port.
/// Accepted work and private lifecycle decisions remain owned by Session.</summary>
internal sealed class DestructionEditorPanel : StackPanel
{
    private readonly IWorldEditor editor;
    private readonly Action<CommandId> follow;
    private readonly Action changed;
    private readonly ListBox roster = new() { MaxHeight = 196, IsVisible = false };
    internal string? Warning => draft is null ? null : question.Text;
    private readonly ComboBox civilization = new() { MinWidth = 260 };
    private readonly TextBlock location = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock question = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel confirmation = new() { Spacing = 8, IsVisible = false };
    private readonly Button units, nation, reload, confirm;
    private readonly TextBlock subject = new() { Text = "Civilization" };
    internal void SelectForm(DesktopWorldEditorAction? action)
    {
        roster.IsVisible = action == DesktopWorldEditorAction.DestroyCivilization;
        subject.IsVisible = nation.IsVisible = action != DesktopWorldEditorAction.DestroyUnits;
        civilization.IsVisible = nation.IsVisible && !roster.IsVisible;
        units.IsVisible = location.IsVisible = action != DesktopWorldEditorAction.DestroyCivilization;
        reload.IsVisible = units.IsVisible && nation.IsVisible;
        civilization.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
    }
    private MapPoint position;
    private DestructionWorldEdit? draft;
    private CommandId? pending;
    internal WorldEditorCivilizations? Inspection { get; private set; }
    public Dictionary<string, Control> Controls { get; } = [];

    internal DestructionEditorPanel(IWorldEditor editor, Action<CommandId> follow, Action changed)
    {
        this.editor = editor;
        this.follow = follow;
        this.changed = changed;
        Spacing = 12;
        Add("civilization", civilization);
        Add("location", location);
        Add("question", question);
        Add("feedback", feedback);
        units = Button("units", "Destroy units at cursor…", () => Prepare(null));
        nation = Button("nation", "Destroy civilization…", () => { if (Selected is { } selected) { Prepare(selected); } });
        reload = Button("reload", "Reload", () => Load(position));
        confirm = Button("confirm", "Confirm destruction", Submit);
        confirmation.Children.Add(question);
        confirmation.Children.Add(new WrapPanel { Children = { confirm, Button("cancel", "Cancel", Cancel) } });
        Children.Add(location);
        Children.Add(units);
        Children.Add(subject);
        Children.Add(civilization);
        Add("roster", roster);
        Children.Add(roster);
        roster.SelectionChanged += (_, _) =>
        {
            if (roster.IsVisible && draft is null && pending is null)
            { civilization.SelectedIndex = roster.SelectedIndex; }
        };
        Children.Add(nation);
        Children.Add(confirmation);
        Children.Add(reload);
        Children.Add(feedback);
        civilization.SelectionChanged += (_, _) => { draft = null; feedback.Text = ""; UpdateActions(); };
    }
    private void Add(string id, Control control)
    { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.destruction." + id); }
    private Button Button(string id, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new(0, 0, 8, 0) };
        Add(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    private EditorCivilization? Selected => Inspection is { } view && civilization.SelectedIndex >= 0 && civilization.SelectedIndex < view.Civilizations.Count
        ? view.Civilizations[civilization.SelectedIndex] : null;
    internal void Clear()
    {
        Inspection = null;
        draft = null;
        roster.ItemsSource = civilization.ItemsSource = null;
        location.Text = question.Text = feedback.Text = "";
        UpdateActions();
    }
    internal void Load(MapPoint point)
    {
        position = point;
        draft = null;
        Inspection = editor.InspectCivilizations();
        if (Inspection is null)
        { Clear(); return; }
        pending = null;
        civilization.ItemsSource = Inspection.Civilizations.Select(c => $"{c.Adjective} — {c.Leader}").ToArray();
        roster.ItemsSource = roster.IsVisible ? civilization.ItemsSource : null;
        roster.SelectedIndex = civilization.SelectedIndex = -1;
        location.Text = $"Cursor: ({position.X}, {position.Y}). Remove the entire unit stack at this location, including transported units.";
        question.Text = feedback.Text = "";
        UpdateActions();
    }
    private void UpdateActions()
    {
        bool ready = Inspection is not null && pending is null;
        confirmation.IsVisible = draft is not null;
        units.IsEnabled = ready && draft is null;
        nation.IsEnabled = ready && draft is null && Selected is not null;
        roster.IsEnabled = civilization.IsEnabled = ready && draft is null;
        reload.IsEnabled = ready;
        confirm.IsEnabled = ready && draft is not null;
    }
    private void Prepare(EditorCivilization? selected)
    {
        if (Inspection is null || pending is not null || draft is not null)
        {
            return;
        }

        draft = selected is null ? new(Inspection.Revision, position) : new(Inspection.Revision, Civilization: selected.Slot);
        question.Text = selected is null
            ? $"Destroy all units at ({position.X}, {position.Y})? This can trigger civilization elimination or restart."
            : $"Destroy the {selected.Adjective} civilization led by {selected.Leader}? Its cities and human control will be removed. Elimination and restart rules still apply.";
        feedback.Text = "";
        UpdateActions();
    }
    private void Cancel() { draft = null; question.Text = feedback.Text = ""; UpdateActions(); }
    private void Submit()
    {
        if (draft is null || Inspection is null || pending is not null)
        {
            return;
        }

        var update = editor.SubmitDestruction(draft);
        draft = null;
        if (update.Status == CommandStatus.Rejected)
        {
            feedback.Text = update.Code == "stale_target" ? "The world changed. Reload before destroying this target."
                : "Destruction is unavailable. Reload and choose a target again.";
            UpdateActions();
            return;
        }
        pending = update.Correlation.Command;
        feedback.Text = "Destruction in progress…";
        UpdateActions();
        follow(pending.Value);
    }
    internal void Refresh(CommandUpdate? update)
    {
        if (pending is null || update is null || update.Correlation.Command != pending)
        {
            return;
        }

        if (!update.Status.Terminal())
        { feedback.Text = update.Interaction is null ? "Destruction in progress…" : "Answer the game’s question to continue destruction."; return; }
        pending = null;
        Load(position);
        feedback.Text = update.Status == CommandStatus.Completed ? "Destruction finished."
            : update.Status == CommandStatus.Cancelled ? "Destruction cancelled."
            : "Destruction stopped. Changes already applied are retained.";
        changed();
    }
}
