using OpenCiv2.App;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

/// <summary>Player controls and independent scenario controls over one serialized task owner.</summary>
internal sealed class DesktopPlayerScenarioScripts(SinglePlayerGame game, SessionPanel panel,
    PlayerScenarioTasks tasks, bool externalOwner = false) : IDesktopCombinedAutomation
{
    private bool disposed;
    public DesktopAutomationState State
    {
        get
        {
            var status = tasks.PlayerStatus;
            bool active = status is ScriptStatus.Running or ScriptStatus.Paused;
            string detail = tasks.Definition.Name + " · " + (!externalOwner && game.NativeScenarioId is null ? "Game saves omit script progress"
                : tasks.CanCapture ? "Game and scripts can be saved" : "Save unavailable at this step");
            if (tasks.PlayerError.Length > 0)
            { detail += " · " + tasks.PlayerError; }
            return new(status?.ToString() ?? "Ready", detail, tasks.CanStartPlayer, active, active, status == ScriptStatus.Paused);
        }
    }
    public DesktopAutomationState? ScenarioState => !tasks.HasScenarios
        ? game.DeclaredScenarioScripts.Count == 0 ? null : new("Disabled", "Scenario scripts · recovery game") : new(
        tasks.ScenarioPaused ? "Paused" : tasks.ScenarioActive ? "Running" : tasks.ScenarioFailed ? "Scenario task failed"
            : tasks.ScenarioCancelled ? "Cancelled" : "Completed",
        "Scenario scripts", CanPause: tasks.ScenarioActive, CanCancel: tasks.ScenarioActive, Paused: tasks.ScenarioPaused);
    public void Start() { if (!disposed) { tasks.StartPlayer(); } }
    public void TogglePause() { if (!disposed) { tasks.TogglePlayerPause(); } }
    public void Cancel() { if (!disposed) { tasks.CancelPlayer(); } }
    public void ToggleScenarioPause() { if (!disposed) { tasks.ToggleScenarioPause(); } }
    public void CancelScenarios() { if (!disposed) { tasks.CancelScenarios(); } }
    public void Tick()
    {
        if (disposed)
        { return; }
        // Only follow prompts visible to the actual frontend. Scenario results and
        // failures may contain hidden state, so never copy their raw detail here.
        foreach (var command in tasks.PlayerCommands.Concat(tasks.ScenarioCommands))
        { if (game.Player.Result(command)?.Interaction is not null) { panel.Follow(command); } }
        tasks.Tick();
    }
    public bool Retains(CommandId command) => !disposed && tasks.Retains(command);
    public void PlayerControlChanged() { if (!disposed) { tasks.PlayerControlChanged(); } }
    public void Dispose()
    { if (disposed) { return; } disposed = true; if (!externalOwner) { tasks.Dispose(); } }
}
