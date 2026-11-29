using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

/// <summary>Session-owned declared tasks. Private player handoffs never replace these leases.</summary>
internal sealed class HotseatScenarioTasks(HotseatGame game, Func<string, ScriptLimits, ScriptProfile, IScriptMachine> factory) : IDisposable
{
    private sealed record Entry(ScenarioScript Definition, ScenarioIdentity Identity, ScriptTask? Coroutine, ScenarioStepTask? Step)
    {
        internal ScriptStatus Status => Step?.Status ?? Coroutine!.Status;
        internal OwnedList<CommandId> Commands => Step?.SubmittedCommands ?? Coroutine!.SubmittedCommands;
        internal void Tick() { if (Step is { } step) { step.Tick(); } else { Coroutine!.Tick(); } }
        internal void Pause() { Step?.Pause(); Coroutine?.Pause(); }
        internal void Resume() { Step?.Resume(); Coroutine?.Resume(); }
        internal void Cancel() { Step?.Cancel(); Coroutine?.Cancel(); }
        internal void Dispose() { Step?.Dispose(); Coroutine?.Dispose(); }
    }
    private readonly List<Entry> entries = [];
    private bool started, disposed;
    private int next;
    internal bool Active => !started || entries.Any(e => e.Status is ScriptStatus.Running or ScriptStatus.Paused);
    internal bool Controllable => started && Active;
    internal bool Paused => started && Active && entries.All(e => e.Status != ScriptStatus.Running);
    internal bool Failed => entries.Any(e => e.Status == ScriptStatus.Failed);
    internal bool Cancelled => entries.Any(e => e.Status == ScriptStatus.Cancelled);
    internal bool EvaluatingStep => entries.Any(e => e.Step?.AtCheckpoint == false);
    internal bool AtCheckpoint => !disposed && entries.All(e => e.Step?.AtCheckpoint == true);
    internal OwnedList<CommandId> Commands => new(entries.SelectMany(e => e.Commands));
    internal string Status => !started ? "Ready" : Paused ? "Paused" : Active ? "Running" : Failed ? "Scenario task failed" : Cancelled ? "Cancelled" : "Completed";
    internal void Tick()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!game.ScenarioScriptsEnabled)
        { throw new InvalidOperationException("Scenario tasks require explicit enabling"); }
        if (game.Busy || !game.NeedsInput)
        { return; }
        if (!started)
        {
            started = true;
            foreach (var definition in game.DeclaredScenarioScripts)
            {
                var client = game.BindDeclaredScenarioScript(definition.Id);
                try
                {
                    var limits = new ScriptLimits(Ticks: 10000);
                    entries.Add(definition.Execution == ScenarioScriptExecution.Steps
                        ? new(definition, client.Identity, null, new(client, definition.Source, definition.StateVersion, limits,
                            (source, budget) => factory(source, budget, ScriptProfile.ScenarioSteps)))
                        : new(definition, client.Identity, new(client, definition.Source, limits,
                            (source, budget) => factory(source, budget, ScriptProfile.Scenario)), null));
                }
                catch { game.Revoke(client.Identity); throw; }
            }
        }
        for (int i = 0; i < entries.Count; ++i)
        {
            var entry = entries[next];
            if (entry.Status != ScriptStatus.Running && entry.Step?.AtCheckpoint == false)
            { return; }
            if (entry.Status != ScriptStatus.Running)
            { next = (next + 1) % entries.Count; continue; }
            entry.Tick();
            if (entry.Step is null || entry.Step.AtCheckpoint)
            { next = (next + 1) % entries.Count; }
            break;
        }
    }
    internal void TogglePause()
    { bool resume = Paused; foreach (var entry in entries) { if (resume) { entry.Resume(); } else { entry.Pause(); } } }
    internal void Cancel() { foreach (var entry in entries) { entry.Cancel(); } }
    internal HotseatScenarioCheckpoint Capture(HotseatPlayerCheckpoint? players, bool playerTurn)
    {
        if (!AtCheckpoint)
        { throw new InvalidOperationException("Scenario tasks require explicit step checkpoints"); }
        return new(started, next, playerTurn, new(entries.Select(e => new DeclaredTaskState(e.Definition.Id, e.Step!.Capture()))), players);
    }
    internal static HotseatScenarioTasks Restore(HotseatGame game, HotseatScenarioCheckpoint saved,
        Func<string, ScriptLimits, ScriptProfile, IScriptMachine> factory)
    {
        var host = new HotseatScenarioTasks(game, factory) { started = saved.Started, next = saved.Next };
        try
        {
            foreach (var task in saved.Tasks)
            {
                var definition = game.DeclaredScenarioScripts.Single(d => d.Id == task.Id);
                var client = game.RestoreDeclaredScenarioScript(task.Id);
                try
                {
                    host.entries.Add(new(definition, client.Identity, null, ScenarioStepTask.Restore(client, definition.Source,
                        definition.StateVersion, task.State, (source, limits) => factory(source, limits, ScriptProfile.ScenarioSteps))));
                }
                catch { game.Revoke(client.Identity); throw; }
            }
            return host;
        }
        catch { host.Dispose(); throw; }
    }
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        foreach (var entry in entries)
        {
            entry.Dispose();
            foreach (var command in entry.Commands)
            { game.RetireCommand(command); }
            if (!game.Stopped)
            { game.Revoke(entry.Identity); }
        }
        entries.Clear();
    }
}
