using System.ComponentModel;
using OpenCiv2.App;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

/// <summary>Explicitly enabled package tasks on the owner lane. Task output and errors can
/// contain hidden state and are not copied into the player's console or status detail.</summary>
internal sealed class DesktopScenarioScripts : IDesktopAutomation
{
    private readonly SinglePlayerGame game;
    private readonly SessionPanel panel;
    private DeclaredScenarioTasks? tasks;
    private bool started, disposed;
    private string status = "Ready";
    public DesktopScenarioScripts(SinglePlayerGame game, SessionPanel panel)
    { this.game = game; this.panel = panel; Start(); }
    public DesktopAutomationState State
    {
        get
        {
            bool active = tasks?.Active == true;
            bool paused = tasks?.Paused == true;
            return new(status, "Declared scenario tasks · continuation saving unavailable",
                !started && game.Ready && !game.Busy, active, active, paused);
        }
    }
    public void Start()
    {
        if (started || disposed || !game.Ready || game.Busy)
        { return; }
        started = true;
        try
        {
            tasks = new(game, (source, limits, profile) => new IsolatedLuaMachine(source, limits, profile));
            status = tasks.Active ? "Running" : "Completed";
        }
        catch (Exception error) when (error is ArgumentException or IOException or InvalidOperationException or Win32Exception)
        { status = "Failed to start scenario tasks"; Release(); }
    }
    public void TogglePause()
    {
        tasks?.TogglePause();
        status = tasks?.Paused == true ? "Paused" : "Running";
    }
    public void Cancel()
    {
        tasks?.Cancel();
        status = "Cancelled";
    }
    public void Tick()
    {
        if (disposed || tasks is null)
        { return; }
        // Follow only a prompt this actual frontend may see. Never expose issuer results.
        foreach (var command in tasks.Commands)
        { if (game.Player.Result(command)?.Interaction is not null) { panel.Follow(command); } }
        tasks.Tick();
        if (!tasks.Active && !game.Busy)
        { status = tasks.Failed ? "Scenario task failed" : tasks.Cancelled ? "Cancelled" : "Completed"; }
    }
    public bool Retains(CommandId command) => tasks?.Commands.Contains(command) == true;
    private void Release()
    { tasks?.Dispose(); tasks = null; }

    public void Dispose()
    {
        if (disposed)
        { return; }
        Release();
        disposed = true;
    }
}
