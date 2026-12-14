using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

using OpenCiv2.Formats.Content;
namespace OpenCiv2.App;

public interface IEventEditorHelp
{
    string? Help(string word);
}

/// <summary>S03 accepted desktop drafts over an exclusive trusted event session.</summary>
internal sealed partial class EventEditorPanel : StackPanel
{
    private readonly IEventWorldEditor port;
    private readonly Action changed;
    private readonly Map.MapControl? map;
    private readonly StackPanel lists = new() { Spacing = 6 };
    private readonly WrapPanel draftButtons = new();
    private readonly WrapPanel sessionButtons = new();
    private readonly TextBlock heading = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.Bold };
    private readonly StackPanel picking = new() { Spacing = 6, IsVisible = false };
    private int? draftTopic;
    private bool actionTopic;
    private readonly ComboBox events = new() { MinWidth = 320 };
    private readonly ComboBox actions = new() { MinWidth = 320 };
    private readonly ComboBox triggers = new() { ItemsSource = TriggerNames, SelectedIndex = 0 };
    private readonly ComboBox kinds = new() { ItemsSource = ActionNames, SelectedIndex = 0 };
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock help = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel form = new() { Spacing = 8 };
    private readonly StackPanel editing = new() { Spacing = 10 };
    private readonly Button begin, finish, cancel, addTrigger, editTrigger, deleteTrigger, addAction, editAction, deleteAction, apply;
    private EventWorldInspection? inspection, draft;
    private Func<EventTriggerEdit>? triggerDraft;
    private Func<EventActionEdit>? actionDraft;
    private EventWorldEditKind draftKind;
    private ulong target;
    private bool updating;
    private readonly List<string> fieldKeys = [];
    internal Dictionary<string, Control> Controls { get; } = [];
    internal bool Open => inspection?.Open == true;
    private EventWorldRow? Row => inspection is not null && events.SelectedIndex >= 0 && events.SelectedIndex < inspection.Events.Count ? inspection.Events[events.SelectedIndex] : null;
    private EventWorldAction? ActionRow => Row is { } row && actions.SelectedIndex >= 0 && actions.SelectedIndex < row.Actions.Count ? row.Actions[actions.SelectedIndex] : null;
    private static readonly string[] TriggerNames = ["Unit killed", "City taken", "Turn", "Turn interval", "Negotiation", "Scenario loaded", "Random turn", "No schism", "Received technology"];
    private static readonly string[] ActionNames = ["Text", "Move units", "Create units", "Change money", "Classic sound file", "Make aggression", "Just once", "CD / music track", "Suppress wonder movies", "Change terrain", "Destroy civilization", "Give technology", "Consumed", "Native sound resource"];

    internal EventEditorPanel(IEventWorldEditor port, Action changed, Map.MapControl? map = null)
    {
        this.map = map;
        this.port = port;
        this.changed = changed;
        Spacing = 10;
        Add("state", state);
        Add("feedback", feedback);
        Add("events", events);
        Add("actions", actions);
        Add("trigger-kind", triggers);
        Add("action-kind", kinds);
        Add("help", help);
        begin = Button("begin", "Begin editing events", Begin);
        addTrigger = Button("add-trigger", "New trigger…", () => TriggerForm(null));
        editTrigger = Button("edit-trigger", "Edit trigger…", () => TriggerForm(Row));
        deleteTrigger = Button("delete-trigger", "Delete trigger…", () => Delete(false));
        addAction = Button("add-action", "New action…", () => ActionForm(null));
        editAction = Button("edit-action", "Edit action…", () => ActionForm(ActionRow));
        deleteAction = Button("delete-action", "Delete action…", () => Delete(true));
        apply = Button("apply", "Apply draft", Apply);
        finish = Button("finish", "Finish and export EVENTS", Finish);
        cancel = Button("cancel", "Cancel all event changes", Cancel);
        lists.Children.Add(RuleEditorField.Row("Event", events));
        lists.Children.Add(RuleEditorField.Row("New trigger type", triggers));
        lists.Children.Add(new WrapPanel
        {
            Children = { addTrigger, editTrigger, deleteTrigger,
            Button("trigger-help", "Trigger help", () => ShowHelp(false, triggers.SelectedIndex)) }
        });
        lists.Children.Add(RuleEditorField.Row("Ordered actions", actions));
        lists.Children.Add(RuleEditorField.Row("New action type", kinds));
        lists.Children.Add(new WrapPanel
        {
            Children = { addAction, editAction, deleteAction,
            Button("action-help", "Action help", () => ShowHelp(true, (int)SelectedActionKind)) }
        });
        lists.Children.Add(Button("context-help", "Selection help", () => ShowHelp(ActionRow is not null, ActionRow is { } action ? (int)action.Kind : TriggerIndex(Row?.Trigger, -1))));
        editing.Children.Add(lists);
        editing.Children.Add(heading);
        editing.Children.Add(form);
        editing.Children.Add(picking);
        draftButtons.Children.Add(apply);
        draftButtons.Children.Add(Button("discard", "Cancel draft", Load));
        draftButtons.Children.Add(Button("draft-help", "Help", () => ShowHelp(actionTopic, draftTopic ?? -1)));
        editing.Children.Add(draftButtons);
        editing.Children.Add(help);
        sessionButtons.Children.Add(finish);
        sessionButtons.Children.Add(cancel);
        sessionButtons.Children.Add(Button("reload", "Reload events", Load));
        editing.Children.Add(sessionButtons);
        Children.Add(state);
        Children.Add(begin);
        Children.Add(editing);
        Children.Add(feedback);
        events.SelectionChanged += (_, _) => { if (!updating) { ClearDraft(); LoadActions(); Refresh(); } };
        actions.SelectionChanged += (_, _) => { if (!updating) { ClearDraft(); Refresh(); } };
        kinds.SelectionChanged += (_, _) => { if (!updating) { ClearDraft(); Refresh(); } };
        triggers.SelectionChanged += (_, _) => { if (!updating) { ClearDraft(); Refresh(); } };
        editing.IsVisible = false;
    }
    private void Add(string id, Control control) { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.events." + id); }
    private void ShowHelp(bool action, int index)
    {
        if (inspection is not { Open: true })
        { return; }
        try
        {
            var word = EventEditorHelp.Topic(action, index);
            help.Text = word is null ? "No help for this status." : (port as IEventEditorHelp)?.Help(word)
                ?? word switch
                {
                    "UNITKILLED" => "Match a destroyed unit by type, attacker and defender. Use Any unit or Anybody to leave a filter open.",
                    "CITYTAKEN" => "Enter the captured city's name and choose the attacker and defender. Confirm custom names absent from CITY.",
                    "TURN" => "Enter a turn number, or −1 for every turn.",
                    "TURNINTERVAL" => "Enter the number of turns between checks.",
                    "NEGOTIATION" => "Choose both speakers and their control types. This condition has no action list.",
                    "SCENARIOLOADED" => "On loading a scenario, play a sound or music track or suppress wonder movies.",
                    "RANDOMTURN" => "Enter a denominator from 1 to 1,000. A value of 5 means a one in five chance.",
                    "NOSCHISM" => "Choose the people protected from a split. This condition has no action list.",
                    "RECEIVEDTECHNOLOGY" => "Select the receiver and technology. Actions can refer back to the receiver.",
                    "TEXT" => "Enter up to 20 lines of text. Empty lines leave gaps in the message.",
                    "MOVEUNIT" => "Select the owner and unit type, then four corners in boundary order and one destination. Clear All to enter a quantity.",
                    "CREATEUNIT" => "Set the owner, type, experience and home. Pick locations in order or enter x,y pairs separated by semicolons.",
                    "CHANGEMONEY" => "Select a recipient. Enter a positive amount to add money or a negative amount to subtract it.",
                    "PLAYWAVEFILE" => "Choose a sound from this scenario or enter a classic sound file name in the file action.",
                    "MAKEAGGRESSION" => "Select the aggressor first, then its target.",
                    "JUSTONCE" => "Limit this event to one activation. Delete the action to remove the restriction.",
                    "PLAYCDTRACK" => "Enter the music track number to play when the event occurs.",
                    "DONTPLAYWONDERS" => "Suppress wonder movies when this event runs.",
                    "CHANGETERRAIN" => "Choose terrain and four corners in boundary order. The editor retains the order entered.",
                    "DESTROYACIVILIZATION" => "Choose the civilization removed when this event fires.",
                    "GIVETECHNOLOGY" => "Select the technology and the civilization that receives it.",
                    _ => "Select a trigger, then add actions in the desired event. Finish writes all applied changes."
                };
        }
        catch (Exception error) when (error is ContentException or OpenCiv2.Formats.Classic.TextException or IOException or InvalidDataException)
        { help.Text = "Cannot read event help. " + error.Message; }
        help.BringIntoView();
    }
    private Button Button(string id, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new(0, 0, 8, 0) };
        Add(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    internal void Load()
    {
        ulong? selected = Row?.Identity;
        EventActionKind? selectedAction = ActionRow?.Kind;
        inspection = port.Inspect();
        ClearDraft();
        updating = true;
        events.ItemsSource = inspection?.Events.Select((e, i) => $"{i + 1}. {e.Kind} · {Describe(e.Trigger)}").ToArray() ?? [];
        events.SelectedIndex = inspection is null || inspection.Events.Count == 0 ? -1
            : Math.Max(0, Enumerable.Range(0, inspection.Events.Count).FirstOrDefault(i => inspection.Events[i].Identity == selected, -1));
        updating = false;
        LoadActions(selectedAction);
        Refresh();
    }
    private void LoadActions(EventActionKind? selected = null)
    {
        updating = true;
        actions.ItemsSource = Row?.Actions.Select(a => Describe(a.Draft)).ToArray() ?? [];
        actions.SelectedIndex = Row is { Actions.Count: > 0 } row ? Math.Max(0, Enumerable.Range(0, row.Actions.Count).FirstOrDefault(i => row.Actions[i].Kind == selected, -1)) : -1;
        updating = false;
    }
    internal void Refresh(bool available = true)
    {
        var current = inspection;
        bool open = current?.Open == true;
        begin.IsVisible = !open;
        begin.IsEnabled = current is not null && available;
        editing.IsVisible = open;
        string directory = current?.Files is { } files ? (string.IsNullOrEmpty(files.Directory) ? files.Working : files.Directory) : "the scenario directory";
        state.Text = open ? $"Editing {current!.Events.Count} events. Gameplay and saving are paused.\nFinish writes EVENTS.{current.Files?.Language ?? "TXT"} in {directory}, keeping EVENTS.BAK. Cancel all restores the starting events."
            : "Begin an event-editing session. Drafts change nothing until Apply.";
        if (open && current!.Limits is { } limits)
        { state.Text += $"\nStorage   {current.Events.Count:N0} / {limits.Records:N0} events     {current.TextUnits:N0} / {limits.TextUnits:N0} text units"; }
        bool canEdit = open && draft is null;
        lists.IsVisible = canEdit;
        sessionButtons.IsVisible = canEdit;
        heading.IsVisible = draft is not null;
        draftButtons.IsVisible = draft is not null && !picking.IsVisible;
        Controls["draft-help"].IsVisible = draftTopic.HasValue;
        addTrigger.IsEnabled = canEdit && triggers.SelectedIndex >= 0;
        editTrigger.IsEnabled = canEdit && Row?.Trigger is not (null or EventTriggerEdit.ScenarioLoaded);
        deleteTrigger.IsEnabled = canEdit && Row is not null;
        var kind = SelectedActionKind;
        addAction.IsEnabled = canEdit && kinds.SelectedIndex >= 0 && Row is { } row && kind != EventActionKind.Consumed
            && row.Actions.All(a => a.Kind != kind) && row.Trigger is not (null or EventTriggerEdit.Negotiation or EventTriggerEdit.NoSchism)
            && (row.Trigger is not EventTriggerEdit.ScenarioLoaded || kind is EventActionKind.PlayWaveFile or EventActionKind.PlayCdTrack or EventActionKind.SuppressWonderMovies)
            && (kinds.SelectedIndex != 13 || current!.Audio.Count != 0);
        editAction.IsEnabled = canEdit && ActionRow is { Kind: not (EventActionKind.JustOnce or EventActionKind.SuppressWonderMovies or EventActionKind.Consumed) };
        deleteAction.IsEnabled = canEdit && ActionRow is not null;
        apply.IsVisible = draft is not null;
        finish.IsEnabled = open && draft is null;
        cancel.IsEnabled = open;
    }
    private EventActionKind SelectedActionKind => kinds.SelectedIndex == 13 ? EventActionKind.PlayWaveFile : (EventActionKind)kinds.SelectedIndex;
    private void Begin()
    {
        var view = port.Inspect();
        if (view is null)
        { return; }
        var result = port.Apply(new(EventWorldEditKind.Begin, view.Revision, Language: view.Files?.Language));
        Load();
        changed();
        feedback.Text = result.Receipt.Accepted ? "Event session opened." : Message(result.Receipt.Code);
    }
    internal void Cancel()
    {
        if (port.Inspect() is { Open: true } view)
        {
            var result = port.Apply(new(EventWorldEditKind.Cancel, view.Revision, view.Session));
            if (!result.Receipt.Accepted)
            { feedback.Text = Message(result.Receipt.Code); return; }
        }
        Load();
        changed();
        feedback.Text = "Event changes cancelled.";
    }
    private void Finish()
    {
        if (port.Inspect() is not { Open: true } view)
        { return; }
        var result = port.Apply(new(EventWorldEditKind.Finish, view.Revision, view.Session));
        Load();
        changed();
        feedback.Text = !result.Receipt.Accepted ? Message(result.Receipt.Code)
            : result.ClampNotice ? "Some values were limited to the supported range. Review them, then choose Finish again to export."
            : result.Exported == true ? "Events accepted and EVENTS exported."
            : "Events accepted, but EVENTS could not be written. Check the destination and classic text encoding. The accepted changes remain in the game.";
    }
    private void ClearDraft()
    {
        EndPick();
        draftTopic = null;
        draft = null;
        triggerDraft = null;
        actionDraft = null;
        form.Children.Clear();
        help.Text = "";
        foreach (string key in fieldKeys)
        { Controls.Remove(key); }
        fieldKeys.Clear();
    }
    private void StartDraft(EventWorldEditKind kind, ulong id, string description)
    {
        ClearDraft();
        draft = inspection;
        draftKind = kind;
        target = id;
        feedback.Text = "";
        heading.Text = description + " Cancel draft leaves all previously applied edits unchanged.";
    }
    private void Delete(bool action)
    {
        if (Row is not { } row || action && ActionRow is null)
        { return; }
        StartDraft(action ? EventWorldEditKind.DeleteAction : EventWorldEditKind.DeleteTrigger, row.Identity,
            action ? "Delete the selected action?" : "Delete this trigger and all its actions?");
        Refresh();
    }
    private void Apply()
    {
        if (draft is null)
        { return; }
        try
        {
            var result = port.Apply(new(draftKind, draft.Revision, draft.Session, target,
                triggerDraft?.Invoke(), actionDraft?.Invoke(), draftKind == EventWorldEditKind.DeleteAction ? ActionRow?.Kind : null));
            if (!result.Receipt.Accepted)
            { feedback.Text = Message(result.Receipt.Code); return; }
            Load();
            if (result.AddedEvent != 0 && inspection is not null)
            { events.SelectedIndex = Enumerable.Range(0, inspection.Events.Count).First(i => inspection.Events[i].Identity == result.AddedEvent); }
            changed();
            feedback.Text = "Event change applied. Finish keeps it; Cancel all restores the starting events.";
        }
        catch (FormatException error) { feedback.Text = error.Message; }
    }
    private static string Message(string code) => code switch
    {
        "stale_target" or "stale_editor" => "The event session changed. Cancel this draft and select the event again.",
        "event_capacity" => "The event or text storage limit was reached. Remove entries or shorten the text.",
        "invalid_choice" => "Check the selected values and confirm any city name absent from CITY text.",
        "event_media_capture_failed" => "Sound files could not be captured within the supported archive limits. Check the files or change the sound action, then Finish again; Cancel all is still available.",
        "invalid_event_media" => "An event media binding is invalid. Choose an available sound resource or classic filename.",
        _ => "This event edit is unavailable. Complete the current operation and try again."
    };
    private string CivLabel(int value) => value is >= 1 and <= 7 ? inspection!.Civilizations[value]
        : value == -2 ? "Anybody" : Row?.Trigger is EventTriggerEdit.ReceivedTechnology ? "Trigger receiver"
        : value == -3 ? "Trigger attacker" : "Trigger defender";
    private string UnitLabel(int value) => value is >= 0 and < 62 ? inspection!.Units[value] : "Any unit";
    private string TechLabel(int value) => value >= 0 && value < inspection!.Technologies.Count ? inspection.Technologies[value] : value.ToString(CultureInfo.InvariantCulture);
    private string Describe(object? value) => value switch
    {
        EventTriggerEdit.UnitKilled t => $"{UnitLabel(t.Unit)} · {CivLabel(t.Attacker)} / {CivLabel(t.Defender)}",
        EventTriggerEdit.Negotiation t => $"{CivLabel(t.Talker)} / {CivLabel(t.Listener)}",
        EventTriggerEdit.NoSchism t => CivLabel(t.Defender),
        EventTriggerEdit.ReceivedTechnology t => $"{CivLabel(t.Receiver)} · {TechLabel(t.Technology)}",
        EventTriggerEdit.ScenarioLoaded => "On scenario load",
        EventTriggerEdit.Turn t => t.Value == -1 ? "Every turn" : "Turn " + t.Value,
        EventTriggerEdit.TurnInterval t => "Every " + t.Value + " turns",
        EventTriggerEdit.CityTaken t => t.City.Value,
        EventTriggerEdit.RandomTurn t => "1 in " + t.Denominator,
        EventActionEdit.Text t => "Text · " + t.Lines.FirstOrDefault(s => s is not null),
        EventActionEdit.MoveUnit m => $"Move units · {UnitLabel(m.Unit)}, {CivLabel(m.Owner)}",
        EventActionEdit.CreateUnit c => $"Create units · {UnitLabel(c.Unit)}, {CivLabel(c.Owner)}, home {c.Home.Value}",
        EventActionEdit.ChangeMoney m => $"Change money · {CivLabel(m.Receiver)}, {m.Amount}",
        EventActionEdit.MakeAggression a => $"Make aggression · {CivLabel(a.Who)} / {CivLabel(a.Whom)}",
        EventActionEdit.JustOnce => "Just once",
        EventActionEdit.SuppressWonderMovies => "Suppress wonder movies",
        EventActionEdit.ChangeTerrain t => "Change terrain · " + (t.Terrain >= 0 && t.Terrain < inspection!.Terrain.Count ? inspection.Terrain[t.Terrain] : "Unknown"),
        EventActionEdit.DestroyCivilization d => "Destroy civilization · " + CivLabel(d.Whom),
        EventActionEdit.GiveTechnology t => $"Give technology · {CivLabel(t.Receiver)}, {TechLabel(t.Technology)}",
        EventActionEdit.Consumed => "Already triggered",
        EventActionEdit.PlayWaveFile w => "Sound · " + w.Filename,
        EventActionEdit.NativeSound s => "Native sound · " + s.Resource,
        EventActionEdit.PlayCdTrack t => "Music track · " + t.Track,
        null => "Unsupported stored trigger",
        _ => value.GetType().Name
    };
}
