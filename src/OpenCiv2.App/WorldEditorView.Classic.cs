using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class WorldEditorView
{
    // P05 Appendix B / S03. Single-player mode is checked by the menu owner.
    // Control changes also admit a completed round; other edits require an idle player.
    internal bool CanOpenClassicAction(DesktopWorldEditorAction action, MapPoint point)
    {
        if (IsVisible)
        { return false; }
        var status = editor.Status;
        if (action == DesktopWorldEditorAction.Toggle)
        { return status.ControlAvailable; }
        if (action == DesktopWorldEditorAction.ScenarioMode)
        { return status.Available && scenarioModePort?.Inspect() is not null; }
        if (!status.Enabled)
        { return false; }
        if (action is DesktopWorldEditorAction.Human or DesktopWorldEditorAction.Reveal)
        { return status.ControlAvailable; }
        if (!status.Available)
        { return false; }
        return action switch
        {
            DesktopWorldEditorAction.Unit => editor.Inspect(point) is { Units.Count: > 0 },
            DesktopWorldEditorAction.City => editor.Inspect(point) is { Cities.Count: > 0 },
            DesktopWorldEditorAction.SaveScenario => saveScenario is not null,
            _ => true
        };
    }

    private static int ActionScope(DesktopWorldEditorAction action) => action switch
    {
        DesktopWorldEditorAction.Turn or DesktopWorldEditorAction.Money or DesktopWorldEditorAction.Government
            or DesktopWorldEditorAction.Civilization => 1,
        DesktopWorldEditorAction.CompleteResearch or DesktopWorldEditorAction.Technologies => 2,
        DesktopWorldEditorAction.ScenarioParameters or DesktopWorldEditorAction.SaveScenario => 3,
        DesktopWorldEditorAction.Terrain => 4,
        DesktopWorldEditorAction.CreateUnit => 5,
        DesktopWorldEditorAction.DestroyUnits or DesktopWorldEditorAction.DestroyCivilization => 6,
        DesktopWorldEditorAction.Human or DesktopWorldEditorAction.Reveal => 7,
        _ => 0
    };

    private void SelectClassicAction(DesktopWorldEditorAction action)
    {
        switch (action)
        {
            case DesktopWorldEditorAction.Toggle:
                // The ordinary editor displays the password count without attempting a toggle.
                if (editor.Status.PasswordCount == 0)
                { Toggle(); }
                return;
            case DesktopWorldEditorAction.ScenarioMode:
                scenarioMode?.Begin();
                return;
            case DesktopWorldEditorAction.SaveScenario:
                saveScenario?.Invoke();
                return;
            case DesktopWorldEditorAction.Reveal:
            case DesktopWorldEditorAction.Human:
                control.SelectReveal(action == DesktopWorldEditorAction.Reveal);
                break;
            case DesktopWorldEditorAction.Turn:
            case DesktopWorldEditorAction.Money:
            case DesktopWorldEditorAction.Government:
            case DesktopWorldEditorAction.Civilization:
                civilizations.SelectClassicAction(action);
                break;
            case DesktopWorldEditorAction.CompleteResearch:
            case DesktopWorldEditorAction.Technologies:
                technologies.SelectClassicAction(action == DesktopWorldEditorAction.CompleteResearch);
                break;
            case DesktopWorldEditorAction.Unit:
                objects.SelectedIndex = tile is { Units.Count: > 0 } ? 0 : -1;
                break;
            case DesktopWorldEditorAction.City:
                objects.SelectedIndex = tile is { Cities.Count: > 0 } ? tile.Units.Count : -1;
                break;
        }
        feedback.Text = action switch
        {
            DesktopWorldEditorAction.Reveal or DesktopWorldEditorAction.Human or DesktopWorldEditorAction.CreateUnit => "",
            DesktopWorldEditorAction.CompleteResearch => "Choose a civilization, then Complete current research to use the normal research award flow.",
            DesktopWorldEditorAction.Technologies => "Choose a civilization and technology, then give or remove knowledge directly.",
            DesktopWorldEditorAction.Government => "Choose a civilization, then Force government to open its government selection.",
            DesktopWorldEditorAction.DestroyCivilization => "Choose a civilization, then Destroy civilization. Confirmation is required.",
            DesktopWorldEditorAction.DestroyUnits => "Choose Destroy units at cursor. Confirmation is required.",
            DesktopWorldEditorAction.Turn => "Enter the world turn. The calendar date is recalculated when applied.",
            DesktopWorldEditorAction.Money => "Choose a civilization and enter its new treasury, then Apply.",
            _ => "Choose the desired edit. Changes take effect only when applied."
        };
        Refresh();
    }
}
