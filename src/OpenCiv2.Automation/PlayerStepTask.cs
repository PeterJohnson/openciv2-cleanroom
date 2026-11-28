using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Console;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

/// <summary>Explicit task locals at an interpreter-free boundary. Command IDs refer to the
/// matching Session lease and its retained records, not to commands to submit again.</summary>
public sealed record PlayerStepCheckpoint(ClientIdentity Identity, string ScriptSha256, uint ApiVersion, uint StateVersion, ScriptLimits Limits,
    ScriptStatus Status, string Phase, string Data, CommandId? Pending, CommandId? Previous,
    OwnedList<CommandId> Commands, ulong SubmissionCursor, uint Resumes, int Attempts, string Error)
{
    public ulong InheritedSubmissionCursor { get; init; }
}

/// <summary>One pure Lua step proposes one transition and at most one command. A fresh interpreter
/// runs each next step; only explicit data/results cross the boundary, never a VM stack.</summary>
public sealed class PlayerStepTask : IDisposable
{
    private IPlayerClient? binding;
    private IPlayerClient client => binding ?? throw new AccessException(AccessFailure.Revoked);
    private ClientIdentity scope;
    private readonly string source;
    private readonly uint stateVersion;
    private readonly ScriptLimits limits;
    private readonly Func<string, ScriptLimits, IScriptMachine> factory;
    private readonly List<CommandId> commands = [];
    private IScriptMachine? machine;
    private JsonNode? reply;
    private string phase = "start", data = "{}";
    private CommandId? pending, previous;
    private ulong cursor, inheritedCursor;
    private uint resumes;
    private int attempts;
    private bool contextSent, disposed;
    public ScriptStatus Status { get; private set; }
    public string Error { get; private set; } = "";
    public bool SuspendedForHandoff { get; private set; }
    public bool AtCheckpoint => !disposed && machine is null;
    public bool WaitingForCommand => pending is not null;
    public OwnedList<CommandId> SubmittedCommands => new(commands);

    public PlayerStepTask(IPlayerClient client, string source, uint stateVersion, ScriptLimits? limits = null,
        Func<string, ScriptLimits, IScriptMachine>? machineFactory = null)
        : this(client, source, stateVersion, limits, machineFactory, false) { }

    private PlayerStepTask(IPlayerClient client, string source, uint stateVersion, ScriptLimits? limits,
        Func<string, ScriptLimits, IScriptMachine>? machineFactory, bool restoring)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(source);
        binding = client;
        scope = client.Identity;
        this.source = source;
        this.stateVersion = stateVersion;
        this.limits = limits ?? new();
        this.limits.Validate();
        if (stateVersion == 0 || LuaMachine.Utf8.GetByteCount(source) > 65536
            || client.Identity.Kind != ControllerKind.Automation || client.Identity.Access != AccessClass.Player)
        { throw new ArgumentException("player_step_identity_mismatch"); }
        factory = machineFactory ?? ((text, budget) => new LuaMachine(text, budget, ScriptProfile.PlayerSteps));
        cursor = client.SubmissionCursor;
        if (!restoring && cursor != 0)
        { throw new ArgumentException("player_step_requires_fresh_lease"); }
    }

    public static PlayerStepTask Restore(IPlayerClient client, string source, uint stateVersion,
        PlayerStepCheckpoint checkpoint, Func<string, ScriptLimits, IScriptMachine>? machineFactory = null)
    {
        Validate(checkpoint);
        if (checkpoint.Identity != client.Identity || checkpoint.StateVersion != stateVersion
            || checkpoint.ScriptSha256 != ContentIdentity.Sha256(LuaMachine.Utf8.GetBytes(source))
            || checkpoint.SubmissionCursor != client.SubmissionCursor)
        { throw new ArgumentException("player_step_checkpoint_mismatch"); }
        // Reconcile retained outcomes through the same private lease. A completed command is
        // consumed by the next step; it is never reconstructed from text and submitted again.
        Reconcile(client, checkpoint);
        var task = new PlayerStepTask(client, source, stateVersion, checkpoint.Limits, machineFactory, true)
        {
            Status = checkpoint.Status,
            phase = checkpoint.Phase,
            data = checkpoint.Data,
            pending = checkpoint.Pending,
            previous = checkpoint.Previous,
            resumes = checkpoint.Resumes,
            attempts = checkpoint.Attempts,
            inheritedCursor = checkpoint.InheritedSubmissionCursor,
            Error = checkpoint.Error
        };
        task.commands.AddRange(checkpoint.Commands);
        return task;
    }

    private PlayerStepTask(string source, PlayerStepCheckpoint saved, Func<string, ScriptLimits, IScriptMachine>? machineFactory)
    {
        this.source = source;
        stateVersion = saved.StateVersion;
        limits = saved.Limits;
        factory = machineFactory ?? ((text, budget) => new LuaMachine(text, budget, ScriptProfile.PlayerSteps));
        scope = saved.Identity;
        Status = saved.Status;
        phase = saved.Phase;
        data = saved.Data;
        pending = saved.Pending;
        previous = saved.Previous;
        cursor = saved.SubmissionCursor;
        inheritedCursor = saved.InheritedSubmissionCursor;
        resumes = saved.Resumes;
        attempts = saved.Attempts;
        Error = saved.Error;
        commands.AddRange(saved.Commands);
        SuspendedForHandoff = true;
    }

    /// <summary>Restore inert explicit state for an absent seat. The enclosing owner must
    /// validate its identity and command history; no player capability or interpreter is created.</summary>
    public static PlayerStepTask RestoreSuspended(string source, uint stateVersion, PlayerStepCheckpoint saved,
        Func<string, ScriptLimits, IScriptMachine>? machineFactory = null)
    {
        Validate(saved);
        if (saved.StateVersion != stateVersion || saved.ScriptSha256 != ContentIdentity.Sha256(LuaMachine.Utf8.GetBytes(source)))
        { throw new ArgumentException("player_step_checkpoint_mismatch"); }
        return new(source, saved, machineFactory);
    }

    private static void Reconcile(IPlayerClient client, PlayerStepCheckpoint checkpoint)
    {
        foreach (var id in checkpoint.Commands)
        {
            var result = client.Result(id) ?? throw new ArgumentException("player_step_command_missing");
            if (id != checkpoint.Pending && !result.Status.Terminal())
            { throw new ArgumentException("player_step_command_unsettled"); }
        }
    }

    public PlayerStepCheckpoint Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!AtCheckpoint)
        { throw new InvalidOperationException("player_step_not_at_checkpoint"); }
        CheckCursor();
        var checkpoint = Snapshot(client.Identity);
        Reconcile(client, checkpoint);
        return checkpoint;
    }

    public PlayerStepCheckpoint CaptureSuspended()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!SuspendedForHandoff || !AtCheckpoint)
        { throw new InvalidOperationException("player_step_not_suspended"); }
        return Snapshot(scope);
    }

    private PlayerStepCheckpoint Snapshot(ClientIdentity identity)
    {
        var checkpoint = new PlayerStepCheckpoint(identity, ContentIdentity.Sha256(LuaMachine.Utf8.GetBytes(source)), 1, stateVersion, limits, Status, phase, data, pending, previous,
            new(commands), cursor, resumes, attempts, Error)
        { InheritedSubmissionCursor = inheritedCursor };
        Validate(checkpoint);
        return checkpoint;
    }

    /// <summary>Transfer this task to a checkpoint without cancelling its accepted command.
    /// The owner must retain the lease and records, then restore exactly one task.</summary>
    public PlayerStepCheckpoint Detach()
    {
        var checkpoint = Capture();
        disposed = true;
        return checkpoint;
    }

    private void CheckCursor()
    {
        _ = client.Identity;
        if (client.SubmissionCursor != cursor)
        { throw new InvalidOperationException("player_step_lease_changed"); }
    }

    public void Tick()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Status != ScriptStatus.Running || SuspendedForHandoff)
        { return; }
        try
        {
            CheckCursor();
            client.Updates();
            if (pending is { } id)
            {
                var result = client.Result(id) ?? throw new InvalidOperationException("player_step_command_missing");
                if (!result.Status.Terminal())
                { return; }
                previous = id;
                pending = null;
            }
            if (resumes >= limits.Ticks)
            { throw new InvalidOperationException("host_call_budget"); }
            if (machine is null)
            { machine = factory(source, limits); contextSent = false; reply = null; }
            var response = machine.Resume(reply);
            if (response.State == ScriptMachineState.Waiting)
            { return; }
            resumes++;
            if (response.State == ScriptMachineState.Failed)
            { Stop(ScriptStatus.Failed, response.Error); return; }
            if (response.State != ScriptMachineState.Request)
            { throw new InvalidOperationException("player_step_transition_required"); }
            switch (response.Operation)
            {
                case "player_step_context":
                    if (contextSent || response.Argument.Length != 0)
                    { throw new ArgumentException("player_step_context_invalid"); }
                    contextSent = true;
                    var w = new ReplyBuilder();
                    reply = w.Object(("phase", w.Text(phase)), ("version", w.Text(stateVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))),
                        ("data", JsonNode.Parse(data)), ("previous", previous is { } last
                            ? ScriptTask.WriteUpdate(w, client.Result(last) ?? throw new InvalidOperationException("player_step_command_missing")) : null));
                    break;
                case "player_step_transition":
                    if (!contextSent)
                    { throw new ArgumentException("player_step_context_required"); }
                    Transition(response.Argument);
                    break;
                case "units_page":
                case "cities_page":
                case "status":
                case "advances_page":
                case "notices":
                case "map_page":
                case "city_report":
                case "advisor_report":
                    reply = ScriptTask.Observe(client, response.Operation, response.Argument, new());
                    break;
                default:
                    throw new ArgumentException("player_step_operation_not_permitted");
            }
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or AccessException or UnauthorizedAccessException or JsonException or IOException or System.ComponentModel.Win32Exception)
        { Stop(ScriptStatus.Failed, error.Message); }
    }

    private void Transition(string text)
    {
        if (LuaMachine.Utf8.GetByteCount(text) > 32768)
        { throw new ArgumentException("player_step_transition_budget"); }
        using var json = JsonDocument.Parse(text, new() { MaxDepth = 4 });
        var root = json.RootElement;
        Fields(root, ["next", "data", "command", "done"]);
        if (!root.TryGetProperty("data", out var state))
        { throw new ArgumentException("player_step_data_required"); }
        string nextData = Data(state.GetRawText());
        bool done = root.TryGetProperty("done", out var completion) && completion.GetBoolean();
        string? next = root.TryGetProperty("next", out var target) ? target.GetString() : null;
        string? command = root.TryGetProperty("command", out var request) ? request.GetString() : null;
        if (done ? next is not null || command is not null : !Name(next))
        { throw new ArgumentException("player_step_transition_invalid"); }
        CommandRequest? parsed = command is null ? null : CommandText.Parse(command, client.Commands());
        if (parsed is not null && attempts >= limits.Commands)
        { throw new InvalidOperationException("command_budget"); }
        // Parsing/validation precedes effects. Submit and state publication share this owner
        // call, so a checkpoint cannot fall between acceptance and retaining its correlation.
        CommandUpdate? admitted = null;
        if (parsed is not null)
        {
            attempts++;
            admitted = client.Submit(parsed);
            cursor = client.SubmissionCursor;
            if (admitted.Status == CommandStatus.Rejected)
            { throw new InvalidOperationException("player_step_command_rejected:" + admitted.Code); }
            commands.Add(admitted.Correlation.Command);
        }
        data = nextData;
        phase = next ?? phase;
        previous = null;
        pending = admitted?.Correlation.Command;
        machine!.Dispose();
        machine = null;
        reply = null;
        if (done)
        { Status = ScriptStatus.Completed; }
    }

    private static bool Name(string? value) => StepValues.Name(value);
    private static void Fields(JsonElement root, string[] names) => StepValues.Fields(root, names, "player_step");
    private static string Data(string text) => StepValues.Data(text, "player_step");
    internal static void Validate(PlayerStepCheckpoint value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Identity is null || value.Limits is null || value.Commands is null || value.Error is null)
        { throw new ArgumentException("player_step_checkpoint_invalid"); }
        value.Limits.Validate();
        if (value.StateVersion == 0 || !Enum.IsDefined(value.Status) || !Name(value.Phase) || Data(value.Data) != value.Data
            || value.Resumes > value.Limits.Ticks || value.Attempts < 0 || value.Attempts > value.Limits.Commands
            || value.Commands.Count > value.Attempts || value.Commands.Distinct().Count() != value.Commands.Count
            || value.InheritedSubmissionCursor != 0 && !value.Commands.Contains(new(value.InheritedSubmissionCursor))
            || value.SubmissionCursor != 0 && value.SubmissionCursor <= value.InheritedSubmissionCursor
            || value.Commands.Any(c => c.Value == 0 || c.Value > Math.Max(value.SubmissionCursor, value.InheritedSubmissionCursor))
            || value.Pending is { } pending && !value.Commands.Contains(pending)
            || value.Previous is { } previous && (!value.Commands.Contains(previous) || value.Pending is not null)
            || value.Status == ScriptStatus.Completed && value.Pending is not null
            || value.Commands.Zip(value.Commands.Skip(1)).Any(pair => pair.First.Value >= pair.Second.Value)
            || value.Pending is { } lastPending && value.Commands[^1] != lastPending
            || value.Previous is { } lastPrevious && value.Commands[^1] != lastPrevious
            || value.Error.Length > 4096 || value.ApiVersion != 1
            || value.Identity.Runtime.Value == 0 || value.Identity.Session.Value == 0 || value.Identity.Controller.Value == 0
            || value.Identity.Participant.Value == 0 || value.Identity.Kind != ControllerKind.Automation
            || value.Identity.Access != AccessClass.Player || value.Identity.Observer.Value >= 8
            || value.ScriptSha256 is not { Length: 64 }
            || value.ScriptSha256.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')))
        { throw new ArgumentException("player_step_checkpoint_invalid"); }
    }
    private void Stop(ScriptStatus status, string error)
    {
        machine?.Dispose();
        machine = null;
        reply = null;
        Status = status;
        Error = string.Concat(error.EnumerateRunes().Take(1024).Select(r => r.ToString()));
        if (pending is { } id)
        { try { client.Cancel(id); } catch (AccessException) { } }
    }
    public void Pause()
    {
        if (!disposed && Status == ScriptStatus.Running)
        {
            // An unfinished step has no accepted effects. Discard its pure interpreter
            // so pause is always a durable boundary, retaining spent budgets and data.
            machine?.Dispose();
            machine = null;
            reply = null;
            contextSent = false;
            Status = ScriptStatus.Paused;
        }
    }
    public void Resume() { if (!disposed && Status == ScriptStatus.Paused) { Status = ScriptStatus.Running; } }
    public void Cancel() { if (!disposed && Status is ScriptStatus.Running or ScriptStatus.Paused) { Stop(ScriptStatus.Cancelled, ""); } }

    /// <summary>Discard only an uncommitted pure step after outgoing authority is revoked.
    /// Accepted transitions, results and resource budgets remain owned by this seat.</summary>
    public void SuspendForHandoff()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (SuspendedForHandoff || Status is not (ScriptStatus.Running or ScriptStatus.Paused))
        { throw new InvalidOperationException("Only a live player step can suspend for handoff"); }
        try
        {
            _ = client.Identity;
            throw new InvalidOperationException("Revoke the outgoing player binding before suspending its task");
        }
        catch (AccessException error) when (error.Failure == AccessFailure.Revoked) { }
        machine?.Dispose();
        machine = null;
        reply = null;
        contextSent = false;
        binding = null;
        SuspendedForHandoff = true;
    }

    /// <summary>Resume the same player under fresh exclusive authority. Earlier commands
    /// are reconciled through that player's retained receipts, never submitted again.</summary>
    public void RebindAfterHandoff(IPlayerClient incoming)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(incoming);
        if (!SuspendedForHandoff || Status is not (ScriptStatus.Running or ScriptStatus.Paused))
        { throw new InvalidOperationException("Suspend the player step before rebinding"); }
        var identity = incoming.Identity;
        if (identity.Controller == scope.Controller || identity with { Controller = scope.Controller } != scope
            || incoming.SubmissionCursor != 0)
        { throw new ArgumentException("The returning binding must be fresh and retain the task's player and session scope", nameof(incoming)); }
        foreach (var id in commands)
        {
            var result = incoming.Result(id) ?? throw new ArgumentException("player_step_command_missing");
            if (id != pending && !result.Status.Terminal())
            { throw new ArgumentException("player_step_command_unsettled"); }
        }
        inheritedCursor = Math.Max(inheritedCursor, cursor);
        cursor = 0;
        binding = incoming;
        scope = identity;
        SuspendedForHandoff = false;
    }
    public void Dispose() { if (!disposed) { Cancel(); machine?.Dispose(); disposed = true; } }
}
