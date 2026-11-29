using OpenCiv2.App;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

/// <summary>One desktop scheduler, separate session scenario tasks and private per-seat player tasks.</summary>
internal sealed class DesktopHotseatScenarioScripts : IHotseatDesktopAutomation, IDesktopCombinedAutomation
{
    private readonly HotseatGame game;
    private readonly SessionPanel panel;
    private readonly HotseatScenarioTasks scenarios;
    private readonly DesktopHotseatScripts? players;
    private bool playerTurn = true, visible, disposed;
    internal DesktopHotseatScenarioScripts(HotseatGame game, SessionPanel panel, PlayerStepSource? definition,
        string? coroutine = null, string? coroutineName = null, HotseatScenarioCheckpoint? restored = null)
    {
        this.game = game;
        this.panel = panel;
        static IScriptMachine Machine(string source, ScriptLimits limits, ScriptProfile profile) => new IsolatedLuaMachine(source, limits, profile);
        scenarios = restored is null ? new(game, Machine) : HotseatScenarioTasks.Restore(game, restored, Machine);
        try
        {
            players = restored?.Players is { } saved ? DesktopHotseatScripts.Restore(game, panel, saved)
                : definition is not null ? new(game, panel, definition.Source, definition.Name, definition.StateVersion)
                : coroutine is not null ? new(game, panel, coroutine, coroutineName!) : null;
            playerTurn = restored?.PlayerTurn ?? true;
        }
        catch { scenarios.Dispose(); throw; }
    }
    public bool HasLiveTasks => !disposed && (scenarios.Active || players?.HasLiveTasks == true);
    internal bool CanCapture => !disposed && visible && scenarios.AtCheckpoint && (players?.CanCapture ?? true);
    internal OwnedList<ClientIdentity> PlayerAuthorizations => players?.PlayerAuthorizations ?? OwnedList<ClientIdentity>.Empty;
    internal HotseatScenarioCheckpoint Capture() => scenarios.Capture(players?.Capture(), playerTurn);
    private DesktopAutomationState Scenario => new(scenarios.Status, "Scenario scripts", CanPause: scenarios.Controllable,
        CanCancel: scenarios.Controllable, Paused: scenarios.Paused);
    public DesktopAutomationState State => !visible || disposed ? new("Concealed", "") : players?.State ?? Scenario;
    public DesktopAutomationState? ScenarioState => visible && !disposed && players is not null ? Scenario : null;
    public void BindPlayer() { players?.BindPlayer(); visible = game.Player is not null; }
    public void Conceal() { players?.Conceal(); visible = false; }
    public void Start() { if (visible) { players?.Start(); } }
    public void TogglePause() { if (visible) { if (players is not null) { players.TogglePause(); } else { scenarios.TogglePause(); } } }
    public void Cancel() { if (visible) { if (players is not null) { players.Cancel(); } else { scenarios.Cancel(); } } }
    public void ToggleScenarioPause() { if (visible) { scenarios.TogglePause(); } }
    public void CancelScenarios() { if (visible) { scenarios.Cancel(); } }
    public void Tick()
    {
        if (disposed || !visible)
        { return; }
        foreach (var command in scenarios.Commands)
        { if (game.Player!.Result(command)?.Interaction is not null) { panel.Follow(command); } }
        if (game.Busy || !game.NeedsInput)
        { return; }
        if (players is not null && (players.EvaluatingStep || !scenarios.EvaluatingStep && playerTurn))
        { players.Tick(); if (!players.EvaluatingStep) { playerTurn = false; } }
        else
        { scenarios.Tick(); if (!scenarios.EvaluatingStep) { playerTurn = true; } }
    }
    public bool Retains(CommandId command) => scenarios.Commands.Contains(command) || players?.Retains(command) == true;
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        visible = false;
        try
        { players?.Dispose(); }
        finally { scenarios.Dispose(); }
    }
}
