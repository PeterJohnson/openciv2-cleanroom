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
    private readonly List<(ScenarioIdentity Identity, ScriptTask Task)> tasks = [];
    private bool started, disposed;
    private int next;
    private string status = "Ready";
    public DesktopScenarioScripts(SinglePlayerGame game, SessionPanel panel)
    { this.game = game; this.panel = panel; Start(); }
    public DesktopAutomationState State
    {
        get
        {
            bool active = tasks.Any(t => t.Task.Status is ScriptStatus.Running or ScriptStatus.Paused);
            bool paused = active && tasks.All(t => t.Task.Status != ScriptStatus.Running);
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
            foreach (var script in game.DeclaredScenarioScripts)
            {
                var client = game.BindDeclaredScenarioScript(script.Id);
                try
                {
                    tasks.Add((client.Identity, new(client, script.Source, new(Ticks: 10000),
                        (source, limits) => new IsolatedLuaMachine(source, limits, ScriptProfile.Scenario))));
                }
                catch { game.Revoke(client.Identity); throw; }
            }
            status = tasks.Count == 0 ? "Completed" : "Running";
        }
        catch (Exception error) when (error is ArgumentException or IOException or InvalidOperationException or Win32Exception)
        { status = "Failed to start scenario tasks"; Release(); }
    }
    public void TogglePause()
    {
        bool resume = tasks.All(t => t.Task.Status != ScriptStatus.Running);
        foreach (var entry in tasks)
        { if (resume) { entry.Task.Resume(); } else { entry.Task.Pause(); } }
        status = resume ? "Running" : "Paused";
    }
    public void Cancel()
    {
        foreach (var entry in tasks)
        { entry.Task.Cancel(); }
        status = "Cancelled";
    }
    public void Tick()
    {
        if (disposed || tasks.Count == 0)
        { return; }
        // Follow only a prompt this actual frontend may see. Never expose issuer results.
        foreach (var entry in tasks)
        {
            foreach (var command in entry.Task.SubmittedCommands)
            { if (game.Player.Result(command)?.Interaction is not null) { panel.Follow(command); } }
        }
        if (!game.Busy)
        {
            for (int i = 0; i < tasks.Count; ++i)
            {
                var task = tasks[next++ % tasks.Count].Task;
                if (next == int.MaxValue)
                { next = 0; }
                if (task.Status != ScriptStatus.Running)
                { continue; }
                task.Tick();
                break;
            }
        }
        if (tasks.All(t => t.Task.Status is not (ScriptStatus.Running or ScriptStatus.Paused)) && !game.Busy)
        {
            status = tasks.Any(t => t.Task.Status == ScriptStatus.Failed) ? "Scenario task failed"
                : tasks.Any(t => t.Task.Status == ScriptStatus.Cancelled) ? "Cancelled" : "Completed";
            Release();
        }
    }
    public bool Retains(CommandId command) => tasks.Any(t => t.Task.SubmittedCommands.Contains(command));
    private void Release()
    {
        foreach (var entry in tasks)
        {
            entry.Task.Dispose();
            foreach (var command in entry.Task.SubmittedCommands)
            { game.RetireCommand(command); }
            game.Revoke(entry.Identity);
        }
        tasks.Clear();
    }
    public void Dispose()
    {
        if (disposed)
        { return; }
        Release();
        disposed = true;
    }
}
