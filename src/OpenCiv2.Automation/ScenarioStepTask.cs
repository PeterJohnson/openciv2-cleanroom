using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Console;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

/// <summary>Explicit task locals at an interpreter-free boundary. Command IDs refer to the
/// matching Session lease and its retained records, not to commands to submit again.</summary>
public sealed record ScenarioStepCheckpoint(ScenarioIdentity Identity, uint StateVersion, ScriptLimits Limits,
    ScriptStatus Status, string Phase, string Data, CommandId? Pending, CommandId? Previous,
    OwnedList<CommandId> Commands, ulong SubmissionCursor, uint Resumes, int Attempts, string Error);

/// <summary>One pure Lua step proposes one transition and at most one command. A fresh interpreter
/// runs each next step; only explicit data/results cross the boundary, never a VM stack.</summary>
public sealed class ScenarioStepTask : IDisposable
{
    private readonly IScenarioClient client;
    private readonly string source;
    private readonly uint stateVersion;
    private readonly ScriptLimits limits;
    private readonly Func<string, ScriptLimits, IScriptMachine> factory;
    private readonly List<CommandId> commands = [];
    private IScriptMachine? machine;
    private JsonNode? reply;
    private string phase = "start", data = "{}";
    private CommandId? pending, previous;
    private ulong cursor;
    private uint resumes;
    private int attempts;
    private bool contextSent, disposed;
    public ScriptStatus Status { get; private set; }
    public string Error { get; private set; } = "";
    public bool AtCheckpoint => !disposed && machine is null;
    public bool WaitingForCommand => pending is not null;
    public OwnedList<CommandId> SubmittedCommands => new(commands);

    public ScenarioStepTask(IScenarioClient client, string source, uint stateVersion, ScriptLimits? limits = null,
        Func<string, ScriptLimits, IScriptMachine>? machineFactory = null)
        : this(client, source, stateVersion, limits, machineFactory, false) { }

    private ScenarioStepTask(IScenarioClient client, string source, uint stateVersion, ScriptLimits? limits,
        Func<string, ScriptLimits, IScriptMachine>? machineFactory, bool restoring)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(source);
        this.client = client;
        this.source = source;
        this.stateVersion = stateVersion;
        this.limits = limits ?? new();
        this.limits.Validate();
        if (stateVersion == 0 || LuaMachine.Utf8.GetByteCount(source) > 65536 || client.Identity.ApiVersion != 1
            || client.Identity.ScriptSha256 != ContentIdentity.Sha256(LuaMachine.Utf8.GetBytes(source)))
        { throw new ArgumentException("scenario_step_identity_mismatch"); }
        factory = machineFactory ?? ((text, budget) => new LuaMachine(text, budget, ScriptProfile.ScenarioSteps));
        cursor = client.SubmissionCursor;
        if (!restoring && cursor != 0)
        { throw new ArgumentException("scenario_step_requires_fresh_lease"); }
    }

    public static ScenarioStepTask Restore(IScenarioClient client, string source, uint stateVersion,
        ScenarioStepCheckpoint checkpoint, Func<string, ScriptLimits, IScriptMachine>? machineFactory = null)
    {
        Validate(checkpoint);
        if (checkpoint.Identity != client.Identity || checkpoint.StateVersion != stateVersion
            || checkpoint.SubmissionCursor != client.SubmissionCursor)
        { throw new ArgumentException("scenario_step_checkpoint_mismatch"); }
        // Reconcile retained outcomes through the same private lease. A completed command is
        // consumed by the next step; it is never reconstructed from text and submitted again.
        Reconcile(client, checkpoint);
        var task = new ScenarioStepTask(client, source, stateVersion, checkpoint.Limits, machineFactory, true)
        {
            Status = checkpoint.Status,
            phase = checkpoint.Phase,
            data = checkpoint.Data,
            pending = checkpoint.Pending,
            previous = checkpoint.Previous,
            resumes = checkpoint.Resumes,
            attempts = checkpoint.Attempts,
            Error = checkpoint.Error
        };
        task.commands.AddRange(checkpoint.Commands);
        return task;
    }

    private static void Reconcile(IScenarioClient client, ScenarioStepCheckpoint checkpoint)
    {
        foreach (var id in checkpoint.Commands)
        {
            var result = client.Result(id) ?? throw new ArgumentException("scenario_step_command_missing");
            if (id != checkpoint.Pending && !result.Status.Terminal())
            { throw new ArgumentException("scenario_step_command_unsettled"); }
        }
    }

    public ScenarioStepCheckpoint Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!AtCheckpoint)
        { throw new InvalidOperationException("scenario_step_not_at_checkpoint"); }
        CheckCursor();
        var checkpoint = new ScenarioStepCheckpoint(client.Identity, stateVersion, limits, Status, phase, data, pending, previous,
            new(commands), cursor, resumes, attempts, Error);
        Validate(checkpoint);
        Reconcile(client, checkpoint);
        return checkpoint;
    }

    /// <summary>Transfer this task to a checkpoint without cancelling its accepted command.
    /// The owner must retain the lease and records, then restore exactly one task.</summary>
    public ScenarioStepCheckpoint Detach()
    {
        var checkpoint = Capture();
        disposed = true;
        return checkpoint;
    }

    private void CheckCursor()
    {
        _ = client.Identity;
        if (client.SubmissionCursor != cursor)
        { throw new InvalidOperationException("scenario_step_lease_changed"); }
    }

    public void Tick()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Status != ScriptStatus.Running)
        { return; }
        try
        {
            CheckCursor();
            if (pending is { } id)
            {
                var result = client.Result(id) ?? throw new InvalidOperationException("scenario_step_command_missing");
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
            { throw new InvalidOperationException("scenario_step_transition_required"); }
            switch (response.Operation)
            {
                case "scenario_step_context":
                    if (contextSent || response.Argument.Length != 0)
                    { throw new ArgumentException("scenario_step_context_invalid"); }
                    contextSent = true;
                    var w = new ReplyBuilder();
                    reply = w.Object(("phase", w.Text(phase)), ("version", w.Text(stateVersion.ToString(System.Globalization.CultureInfo.InvariantCulture))),
                        ("data", JsonNode.Parse(data)), ("previous", previous is { } last
                            ? ScriptTask.WriteUpdate(w, client.Result(last) ?? throw new InvalidOperationException("scenario_step_command_missing")) : null));
                    break;
                case "scenario_step_transition":
                    if (!contextSent)
                    { throw new ArgumentException("scenario_step_context_required"); }
                    Transition(response.Argument);
                    break;
                case "scenario_identity":
                case "scenario_units_page":
                case "scenario_cities_page":
                case "scenario_civilizations_page":
                case "scenario_map_page":
                case "scenario_variables_page":
                    reply = ScriptTask.ScenarioObservation(client, response.Operation, response.Argument, new());
                    break;
                default:
                    throw new ArgumentException("scenario_step_operation_not_permitted");
            }
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or AccessException or UnauthorizedAccessException or JsonException or IOException or System.ComponentModel.Win32Exception)
        { Stop(ScriptStatus.Failed, error.Message); }
    }

    private void Transition(string text)
    {
        if (LuaMachine.Utf8.GetByteCount(text) > 32768)
        { throw new ArgumentException("scenario_step_transition_budget"); }
        using var json = JsonDocument.Parse(text, new() { MaxDepth = 4 });
        var root = json.RootElement;
        Fields(root, ["next", "data", "command", "done"]);
        if (!root.TryGetProperty("data", out var state))
        { throw new ArgumentException("scenario_step_data_required"); }
        string nextData = Data(state.GetRawText());
        bool done = root.TryGetProperty("done", out var completion) && completion.GetBoolean();
        string? next = root.TryGetProperty("next", out var target) ? target.GetString() : null;
        string? command = root.TryGetProperty("command", out var request) ? request.GetString() : null;
        if (done ? next is not null || command is not null : !Name(next))
        { throw new ArgumentException("scenario_step_transition_invalid"); }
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
            { throw new InvalidOperationException("scenario_step_command_rejected:" + admitted.Code); }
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

    internal static bool Name(string? name) => name is { Length: > 0 and <= 64 } && char.IsAsciiLetterLower(name[0])
        && name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-');
    internal static void Fields(JsonElement root, string[] names)
    {
        if (root.ValueKind != JsonValueKind.Object)
        { throw new ArgumentException("scenario_step_object_required"); }
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (var property in root.EnumerateObject())
        { if (!names.Contains(property.Name) || !seen.Add(property.Name)) { throw new ArgumentException("scenario_step_unknown_or_duplicate_field"); } }
    }
    internal static string Data(string text)
    {
        if (LuaMachine.Utf8.GetByteCount(text) > 8192)
        { throw new ArgumentException("scenario_step_data_budget"); }
        using var json = JsonDocument.Parse(text, new() { MaxDepth = 2 });
        if (json.RootElement.ValueKind != JsonValueKind.Object)
        { throw new ArgumentException("scenario_step_data_required"); }
        var fields = new SortedDictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var field in json.RootElement.EnumerateObject())
        {
            if (!Name(field.Name) || !fields.TryAdd(field.Name, field.Value) || fields.Count > 64
                || !(field.Value.ValueKind is JsonValueKind.True or JsonValueKind.False
                    || field.Value.ValueKind == JsonValueKind.Number && field.Value.TryGetInt32(out _)
                    || field.Value.ValueKind == JsonValueKind.String && LuaMachine.Utf8.GetByteCount(field.Value.GetString()!) <= 1024))
            { throw new ArgumentException("scenario_step_data_invalid"); }
        }
        var canonical = new JsonObject();
        foreach (var (name, value) in fields)
        {
            canonical[name] = value.ValueKind switch
            {
                JsonValueKind.String => JsonValue.Create(value.GetString()),
                JsonValueKind.Number => JsonValue.Create(value.GetInt32()),
                _ => JsonValue.Create(value.GetBoolean())
            };
        }
        string result = canonical.ToJsonString();
        if (LuaMachine.Utf8.GetByteCount(result) > 8192)
        { throw new ArgumentException("scenario_step_data_budget"); }
        return result;
    }
    internal static void Validate(ScenarioStepCheckpoint value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Identity is null || value.Limits is null || value.Commands is null || value.Error is null)
        { throw new ArgumentException("scenario_step_checkpoint_invalid"); }
        value.Limits.Validate();
        if (value.StateVersion == 0 || !Enum.IsDefined(value.Status) || !Name(value.Phase) || Data(value.Data) != value.Data
            || value.Resumes > value.Limits.Ticks || value.Attempts < 0 || value.Attempts > value.Limits.Commands
            || value.Commands.Count > value.Attempts || value.Commands.Distinct().Count() != value.Commands.Count
            || value.Commands.Any(c => c.Value == 0 || c.Value > value.SubmissionCursor)
            || value.Pending is { } pending && !value.Commands.Contains(pending)
            || value.Previous is { } previous && (!value.Commands.Contains(previous) || value.Pending is not null)
            || value.Status == ScriptStatus.Completed && value.Pending is not null
            || value.Error.Length > 4096 || value.Identity.ApiVersion != 1
            || value.Identity.Runtime.Value == 0 || value.Identity.Session.Value == 0 || value.Identity.Controller.Value == 0
            || string.IsNullOrEmpty(value.Identity.ScenarioId) || value.Identity.ScenarioId.Length > 256
            || value.Identity.ScriptSha256 is not { Length: 64 }
            || value.Identity.ScriptSha256.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')))
        { throw new ArgumentException("scenario_step_checkpoint_invalid"); }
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
    public void Pause() { if (!disposed && Status == ScriptStatus.Running) { Status = ScriptStatus.Paused; } }
    public void Resume() { if (!disposed && Status == ScriptStatus.Paused) { Status = ScriptStatus.Running; } }
    public void Cancel() { if (!disposed && Status is ScriptStatus.Running or ScriptStatus.Paused) { Stop(ScriptStatus.Cancelled, ""); } }
    public void Dispose() { if (!disposed) { Cancel(); machine?.Dispose(); disposed = true; } }
}
