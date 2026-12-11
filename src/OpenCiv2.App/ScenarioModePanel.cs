using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>S03 §7 explicit mode preparation and folder draft. Cancel retains accepted cheat flags.</summary>
internal sealed class ScenarioModePanel : StackPanel
{
    private readonly IScenarioModeEditor editor;
    private readonly Action<bool> changed;
    private readonly Button toggle;
    private readonly TextBlock state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock feedback = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel confirm = new() { Spacing = 8, IsVisible = false };
    private readonly StackPanel folder = new() { Spacing = 8, IsVisible = false };
    private readonly TextBox name = new() { MaxLength = 8, IsUndoEnabled = false };
    private ScenarioModeInspection? draft;
    internal bool HasDraft => confirm.IsVisible || folder.IsVisible;
    internal Dictionary<string, Control> Controls { get; } = [];
    internal ScenarioModePanel(IScenarioModeEditor editor, Action<bool> changed)
    {
        this.editor = editor;
        this.changed = changed;
        Spacing = 10;
        toggle = Button("toggle", "Enable scenario mode…", Begin);
        Add("state", state);
        Add("feedback", feedback);
        Add("name", name);
        confirm.Children.Add(new TextBlock { Text = "Enable scenario editing? This game will be marked as cheated. Cancelling a later folder draft keeps that change.", TextWrapping = TextWrapping.Wrap });
        confirm.Children.Add(new WrapPanel { Children = { Button("confirm", "Enable scenario editing", () => Prepare(true)), Button("decline", "Cancel", Cancel) } });
        folder.Children.Add(new TextBlock { Text = "Choose 1–8 ASCII letters, digits or symbols ! # $ % & ' ( ) - @ ^ _ ` { } ~. The SCENARIO parent directory must already exist.", TextWrapping = TextWrapping.Wrap });
        folder.Children.Add(name);
        folder.Children.Add(new WrapPanel { Children = { Button("create", "Create scenario folder", Create), Button("cancel", "Cancel folder", Cancel) } });
        Children.Add(state);
        Children.Add(toggle);
        Children.Add(confirm);
        Children.Add(folder);
        Children.Add(feedback);
    }
    private void Add(string id, Control control) { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "world-editor.scenario-mode." + id); }
    private Button Button(string id, string text, Action action)
    {
        var button = new Button { Content = text, Margin = new(0, 0, 8, 0) };
        Add(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    internal void Refresh()
    {
        var current = editor.Inspect();
        IsEnabled = current is not null;
        if (current is null)
        {
            return;
        }

        toggle.IsEnabled = !HasDraft;
        toggle.Content = current.Scenario && current.Editing && current.Directory != current.Home ? "Disable scenario mode"
            : current.Scenario && current.Directory == current.Home ? "Prepare scenario folder…" : "Enable scenario mode…";
        state.Text = $"Scenario mode: {(current.Scenario ? "On" : "Off")}\nScenario directory: {current.Directory}";
    }
    internal void Clear() { draft = null; confirm.IsVisible = folder.IsVisible = false; name.Text = feedback.Text = ""; }
    private void Cancel() { Clear(); changed(true); feedback.Text = "Cancelled. Earlier applied changes are retained."; }
    internal void Begin()
    {
        draft = editor.Inspect();
        if (draft is null)
        {
            return;
        }

        feedback.Text = "";
        if (draft.ConfirmationRequired)
        { confirm.IsVisible = true; changed(false); }
        else
        {
            Prepare(false);
        }
    }
    private void Prepare(bool accepted)
    {
        if (draft is null)
        {
            return;
        }

        var result = editor.Apply(new(ScenarioModeEditKind.Prepare, draft.Revision, accepted));
        confirm.IsVisible = false;
        if (!result.Receipt.Accepted)
        { Clear(); changed(true); feedback.Text = Message(result.Receipt.Code); return; }
        folder.IsVisible = result.FolderRequired;
        draft = result.FolderRequired ? editor.Inspect() : null;
        changed(!result.FolderRequired);
        if (draft is not null)
        {
            feedback.Text = "The new folder will be created under " + draft.Home + "/SCENARIO.";
        }
        else
        {
            feedback.Text = "Scenario mode updated.";
        }
    }
    private void Create()
    {
        if (draft is null)
        {
            return;
        }

        try
        {
            var result = editor.Apply(new(ScenarioModeEditKind.Folder, draft.Revision, Folder: name.Text ?? ""));
            if (result.Receipt.Accepted)
            { Clear(); changed(true); }
            feedback.Text = result.Receipt.Accepted && result.Receipt.Code.Length == 0 ? "Scenario folder and initial SCN written." : Message(result.Receipt.Code);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        { Clear(); changed(true); feedback.Text = error.Message; }
    }
    private static string Message(string code) => code switch
    {
        "invalid_folder" => "Choose a valid folder name of up to eight characters.",
        "folder_exists" => "That name already exists. Choose another folder name.",
        "stale_target" => "The game changed. Cancel this draft and start again.",
        "scenario_media_capture_failed" => "The sound archive cannot include the new folder within its limits. The folder change was not applied; cancel this draft or adjust the event media before retrying.",
        "scenario_folder_output_failed" => "Scenario mode is enabled, but a folder or the initial SCN could not be written. Check the scenario directory above.",
        _ => "The scenario mode change was not applied. Finish the current operation and try again."
    };
}
