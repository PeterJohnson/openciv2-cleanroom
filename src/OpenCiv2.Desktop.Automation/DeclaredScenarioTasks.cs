using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

/// <summary>Trusted desktop composition of declared tasks and their engine owner. Lua sees
/// only its Contracts lease. Calls, capture and restoration run on the serialized owner lane.</summary>
internal sealed class DeclaredScenarioTasks : IDisposable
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
    private readonly SinglePlayerGame game;
    private readonly List<Entry> entries = [];
    private int next;
    private bool disposed;
    public bool Active => entries.Any(e => e.Status is ScriptStatus.Running or ScriptStatus.Paused);
    public bool WaitingForTurn => entries.Any(e => e.Status == ScriptStatus.Running)
        && entries.All(e => e.Status != ScriptStatus.Running || e.Step?.WaitingForTurn == true);
    public bool Paused => Active && entries.All(e => e.Status != ScriptStatus.Running);
    public bool Failed => entries.Any(e => e.Status == ScriptStatus.Failed);
    public bool Cancelled => entries.Any(e => e.Status == ScriptStatus.Cancelled);
    internal bool EvaluatingStep => entries.Any(e => e.Step?.AtCheckpoint == false);
    public bool AtCheckpoint => !disposed && entries.All(e => e.Step?.AtCheckpoint == true);
    public OwnedList<CommandId> Commands => new(entries.SelectMany(e => e.Commands));

    public DeclaredScenarioTasks(SinglePlayerGame game, Func<string, ScriptLimits, ScriptProfile, IScriptMachine> factory)
    {
        this.game = game;
        if (!game.ScenarioScriptsEnabled)
        { throw new InvalidOperationException("Scenario tasks require explicit enabling"); }
        try
        {
            foreach (var script in game.DeclaredScenarioScripts)
            {
                var client = game.BindDeclaredScenarioScript(script.Id);
                try
                {
                    var limits = new ScriptLimits(Ticks: 10000);
                    entries.Add(script.Execution == ScenarioScriptExecution.Steps
                        ? new(script, client.Identity, null, new(client, script.Source, script.StateVersion, limits,
                            (source, budget) => factory(source, budget, ScriptProfile.ScenarioSteps)))
                        : new(script, client.Identity, new(client, script.Source, limits,
                            (source, budget) => factory(source, budget, ScriptProfile.Scenario)), null));
                }
                catch { game.Revoke(client.Identity); throw; }
            }
        }
        catch { Dispose(); throw; }
    }
    private DeclaredScenarioTasks(SinglePlayerGame game) => this.game = game;
    public void Tick()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (game.Busy || !game.NeedsInput)
        { return; }
        for (int i = 0; i < entries.Count; ++i)
        {
            var entry = entries[next];
            if (entry.Status != ScriptStatus.Running && entry.Step?.AtCheckpoint == false)
            { return; }
            if (entry.Status != ScriptStatus.Running)
            { next = (next + 1) % entries.Count; continue; }
            entry.Tick();
            // Finish one explicit step before starting another interpreter. Otherwise a
            // pending choice from one task could strand a second task mid-evaluation.
            if (entry.Step is null || entry.Step.AtCheckpoint)
            { next = (next + 1) % entries.Count; }
            break;
        }
    }
    public void TogglePause()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        bool resume = entries.All(e => e.Status != ScriptStatus.Running);
        foreach (var entry in entries)
        { if (resume) { entry.Resume(); } else { entry.Pause(); } }
    }
    public void Cancel()
    { ObjectDisposedException.ThrowIf(disposed, this); foreach (var entry in entries) { entry.Cancel(); } }
    public byte[] Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!AtCheckpoint)
        { throw new InvalidOperationException("Scenario tasks require explicit step checkpoints"); }
        return DeclaredScenarioCheckpointCodec.Encode(Capture(game.CaptureNativeScenarioOwner()));
    }
    internal DeclaredScenarioCheckpoint Capture(NativeScenarioOwnerState owner)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!AtCheckpoint)
        { throw new InvalidOperationException("Scenario tasks require explicit step checkpoints"); }
        var tasks = new OwnedList<DeclaredTaskState>(entries.Select(e => new DeclaredTaskState(e.Definition.Id, e.Step!.Capture())));
        Validate(game, owner.Authorizations, tasks);
        return new(owner, next, tasks);
    }
    public static DeclaredScenarioTasks Restore(SinglePlayerGame game, OwnedList<IScenarioClient> clients,
        DeclaredScenarioCheckpoint saved, Func<string, ScriptLimits, ScriptProfile, IScriptMachine> factory)
    {
        DeclaredScenarioCheckpointCodec.Validate(saved);
        Validate(game, saved.Owner.Authorizations, saved.Tasks);
        if (clients.Count != saved.Tasks.Count || clients.Select(c => c.Identity.Controller).Distinct().Count() != clients.Count)
        { throw new InvalidDataException("Scenario task leases do not match saved tasks"); }
        var staged = new DeclaredScenarioTasks(game) { next = saved.Next };
        try
        {
            foreach (var savedTask in saved.Tasks)
            {
                var definition = game.DeclaredScenarioScripts.Single(s => s.Id == savedTask.Id);
                var client = clients.SingleOrDefault(c => c.Identity == savedTask.State.Identity)
                    ?? throw new InvalidDataException("Scenario task lease is missing");
                staged.entries.Add(new(definition, client.Identity, null,
                    ScenarioStepTask.Restore(client, definition.Source, definition.StateVersion, savedTask.State,
                        (source, budget) => factory(source, budget, ScriptProfile.ScenarioSteps))));
            }
            return staged;
        }
        catch { staged.Dispose(); throw; }
    }
    private static void Validate(SinglePlayerGame game, OwnedList<ScenarioAuthorization> authority, OwnedList<DeclaredTaskState> tasks)
    {
        var definitions = game.DeclaredScenarioScripts;
        var frontend = game.Player.Identity;
        if (!game.ScenarioScriptsEnabled || tasks.Count != definitions.Count || authority.Count != tasks.Count
            || !game.ActivatedScenarioScripts.SequenceEqual(definitions.Select(d => d.Id).Order(StringComparer.Ordinal)))
        { throw new InvalidDataException("Scenario task set is incomplete"); }
        for (int i = 0; i < definitions.Count; ++i)
        {
            var definition = definitions[i];
            var task = tasks[i];
            var identity = task.State.Identity;
            // Grants are fixed when the task activates. S03 may later change the human
            // controlling this participant; it must not widen or rewrite recipient authority.
            var grant = authority.SingleOrDefault(a => a.Identity == identity)?.Grant;
            if (definition.Id != task.Id || definition.Execution != ScenarioScriptExecution.Steps || definition.StateVersion != task.State.StateVersion
                || identity.Runtime != frontend.Runtime || identity.Session != frontend.Session || identity.ScenarioId != game.NativeScenarioId
                || identity.ScriptSha256 != definition.File.Receipt.Sha256 || identity.ApiVersion != definition.ApiVersion
                || grant is null || grant.Read != definition.Read || !grant.Operations.Equals(definition.Operations)
                || grant.Recipients.Count > 1 || grant.Recipients.Any(r => r.Participant != frontend.Participant
                    || !definition.RecipientCivilizations.Contains(r.Civilization)))
            { throw new InvalidDataException("Scenario task identity, schema or grants changed"); }
        }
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
            game.Revoke(entry.Identity);
        }
        entries.Clear();
    }
}
