using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Console;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

public sealed record ScriptLimits(uint InstructionsPerTick = 100000, uint Ticks = 200,
    int Commands = 64, int OutputBytes = 4096)
{
    internal void Validate()
    {
        if (InstructionsPerTick is < 1000 or > 1000000 ||
            Ticks is < 1 or > 10000 || Commands is < 1 or > 128 || OutputBytes is < 0 or > 65536)
        {
            throw new ArgumentOutOfRangeException(nameof(ScriptLimits));
        }
    }
}
public enum ScriptStatus { Running, Completed, Cancelled, Failed, Paused }

/// <summary>A parsed task request and the admission returned for it.</summary>
public sealed record ScriptCommandAttempt(CommandRequest Request, CommandCorrelation Correlation,
    CommandStatus Status, string Code);

/// <summary>Single mutation-lane task over an exclusive player or scenario binding. Each Tick resumes
/// Lua once and handles at most one request; the owner pumps/retire session commands separately.
/// Host bindings suspend Lua before accessing the session. Cancellation never rolls back completed effects.</summary>
public sealed partial class ScriptTask : IDisposable
{
    private IPlayerClient? player;
    private readonly ClientIdentity? playerScope;
    private readonly IScenarioClient? scenario;
    private IPlayerClient client => player ?? throw new InvalidOperationException("player_profile_required");
    private OwnedList<CommandDescriptor> Descriptors() => scenario?.Commands() ?? client.Commands();
    private CommandUpdate Submit(CommandRequest request) => scenario?.Submit(request) ?? client.Submit(request);
    private CommandUpdate? GetResult(CommandId id) => scenario is not null ? scenario.Result(id) : client.Result(id);
    private InputReceipt CancelCommand(CommandId id) => scenario?.Cancel(id) ?? client.Cancel(id);
    private readonly ScriptLimits limits;
    private readonly IScriptMachine machine;
    private readonly List<CommandId> commands = [];
    private readonly List<ScriptCommandAttempt> commandAttempts = [];
    private readonly StringBuilder output = new();
    private int outputBytes, attempts;
    private JsonNode? reply;
    private CommandId? waitingDialog;
    public bool WaitingForDialog => waitingDialog is not null;
    private bool disposed;
    public ScriptStatus Status { get; private set; }
    public bool SuspendedForHandoff { get; private set; }
    public string Error { get; private set; } = "";
    public string Output => output.ToString();
    public OwnedList<CommandId> SubmittedCommands => new(commands);
    public OwnedList<ScriptCommandAttempt> CommandAttempts => new(commandAttempts);

    /// <summary>Current command outcomes/effects through the task's active lease. Read after
    /// the owner pumps cancellation and before retiring commands; revoked leases still fail.</summary>
    public OwnedList<CommandUpdate> Results => new(commands.Select(id => GetResult(id) ??
        throw new InvalidOperationException("command_unavailable")));

    public ScriptTask(IPlayerClient client, string script, ScriptLimits? limits = null,
        Func<string, ScriptLimits, IScriptMachine>? machineFactory = null)
        : this(client, null, script, limits, machineFactory) { }

    public ScriptTask(IScenarioClient client, string script, ScriptLimits? limits = null,
        Func<string, ScriptLimits, IScriptMachine>? machineFactory = null)
        : this(null, client, script, limits, machineFactory) { }

    private ScriptTask(IPlayerClient? player, IScenarioClient? scenario, string script, ScriptLimits? limits,
        Func<string, ScriptLimits, IScriptMachine>? machineFactory)
    {
        if (player is null && scenario is null)
        { throw new ArgumentNullException(nameof(player)); }
        ArgumentNullException.ThrowIfNull(script);
        this.limits = limits ?? new();
        this.limits.Validate();
        if (LuaMachine.Utf8.GetByteCount(script) > 65536)
        { throw new ArgumentException("script_budget", nameof(script)); }
        if (player is not null && player.Identity.Kind != ControllerKind.Automation)
        { throw new ArgumentException("An exclusive automation binding is required.", nameof(player)); }
        if (scenario is not null && (scenario.Identity.ApiVersion != 1 || scenario.Identity.ScriptSha256 != ContentIdentity.Sha256(LuaMachine.Utf8.GetBytes(script))))
        { throw new ArgumentException("scenario_script_identity_mismatch", nameof(script)); }
        this.player = player;
        playerScope = player?.Identity;
        this.scenario = scenario;
        machine = machineFactory is null ? new LuaMachine(script, this.limits,
            scenario is null ? ScriptProfile.Player : ScriptProfile.Scenario) : machineFactory(script, this.limits);
    }

    public void Tick()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Status != ScriptStatus.Running || SuspendedForHandoff)
        {
            return;
        }

        try
        {
            // Even pure waits must stop on revoked/session-ended authority.
            if (scenario is not null)
            { _ = scenario.Identity; }
            else
            { _ = client.Identity; client.Updates(); }
            if (waitingDialog is { } dialog)
            {
                var update = GetResult(dialog) ?? throw new InvalidOperationException("command_unavailable");
                if (!update.Status.Terminal())
                {
                    return;
                }

                waitingDialog = null;
                if (update.Status != CommandStatus.Completed)
                {
                    throw new InvalidOperationException("dialog_failed:" + update.Code);
                }

                var w = new ReplyBuilder();
                reply = w.Object(update.Result.Select(item => (item.Name, (JsonNode?)WriteValue(w, item.Value))).ToArray());
            }
            var result = machine.Resume(reply);
            switch (result.State)
            {
                case ScriptMachineState.Waiting:
                    return;
                case ScriptMachineState.Failed:
                    Stop(ScriptStatus.Failed, result.Error);
                    return;
                case ScriptMachineState.Completed:
                    Stop(ScriptStatus.Completed, "");
                    return;
                case ScriptMachineState.Request:
                    reply = Dispatch(result.Operation, result.Argument);
                    return;
                default:
                    throw new InvalidOperationException("Unknown script machine state");
            }
        }
        catch (Exception exception) when (exception is DecoderFallbackException or EncoderFallbackException)
        {
            Stop(ScriptStatus.Failed, "invalid_utf8");
        }
        catch (Exception exception) when (exception is AccessException or ArgumentException
            or InvalidOperationException or UnauthorizedAccessException)
        {
            Stop(ScriptStatus.Failed, exception.Message);
        }
    }

    private JsonNode? Dispatch(string operation, string argument)
    {
        var w = new ReplyBuilder();
        if (operation.StartsWith("scenario_", StringComparison.Ordinal))
        { return DispatchScenario(operation, argument, w); }
        switch (operation)
        {
            case "units_page":
            case "cities_page":
            case "status":
            case "advances_page":
            case "notices":
            case "map_page":
            case "city_report":
            case "advisor_report":
                return Observe(client, operation, argument, w);
            case "units":
                Empty(argument);
                return w.Array(client.OwnUnits().Records.Select(unit => w.Object(
                    ("slot", w.Integer(unit.Slot.Value)), ("token", w.Text(Decimal(unit.Token.Value))),
                    ("x", w.Integer(unit.Position.X)), ("y", w.Integer(unit.Position.Y)),
                    ("type", w.Integer(unit.Type.Value)))));
            case "commands":
                Empty(argument);
                return w.Array(Descriptors().Select(descriptor => w.Text(CommandText.Help(descriptor))));
            case "production_events":
                Empty(argument);
                var batch = client.TakeCityProductionEvents();
                var events = w.Array(batch.Events.Select(entry => w.Object(
                    ("city", WriteValue(w, new CommandValue.City(entry.City))),
                    ("item", w.Integer(entry.Item)),
                    ("revision", w.Text(Decimal(entry.Revision))),
                    ("cause", w.Text(Decimal(entry.Cause.Command.Value))))));
                return w.Object(("dropped", w.Integer(batch.Dropped)), ("events", events));
            case "production_choices":
                string[] target = argument.Split(':');
                if (target.Length != 2)
                {
                    throw new ArgumentException("invalid_city_target");
                }
                ulong slot = Unsigned(target[0]), token = Unsigned(target[1]);
                if (slot > ushort.MaxValue || token > uint.MaxValue)
                {
                    throw new ArgumentException("invalid_city_target");
                }
                var choices = client.ObserveProductionChoices(new(new((ushort)slot), new((uint)token)));
                if (choices is null)
                { return w.Nil(); }
                return w.Object(("ready", w.Boolean(choices.Ready)),
                    ("revision", w.Text(Decimal(choices.Observation.Revision))),
                    ("options", w.Array(choices.Options.Select(option => w.Object(
                        ("id", w.Integer(option.Id)), ("name", w.Text(option.Name)))))));
            case "dialog":
                if (scenario is not null)
                { throw new ArgumentException("explicit_scenario_recipient_required"); }
                if (attempts++ >= limits.Commands)
                {
                    throw new InvalidOperationException("command_budget");
                }

                _ = PlayerDialog.Parse(argument);
                var dialogRequest = PlayerDialog.Request(argument);
                var admitted = Submit(dialogRequest);
                commandAttempts.Add(new(dialogRequest, admitted.Correlation, admitted.Status, admitted.Code));
                if (admitted.Status == CommandStatus.Rejected)
                {
                    throw new InvalidOperationException("dialog_rejected:" + admitted.Code);
                }

                commands.Add(admitted.Correlation.Command);
                waitingDialog = admitted.Correlation.Command;
                return null;
            case "command":
                if (attempts++ >= limits.Commands)
                {
                    throw new InvalidOperationException("command_budget");
                }

                var request = CommandText.Parse(argument, Descriptors());
                var update = Submit(request);
                commandAttempts.Add(new(request, update.Correlation, update.Status, update.Code));
                if (update.Status != CommandStatus.Rejected)
                {
                    commands.Add(update.Correlation.Command);
                }

                return WriteUpdate(w, update);
            case "result":
                return WriteUpdate(w, Result(argument));
            case "reply":
            case "reply_text":
                if (scenario is not null)
                { throw new InvalidOperationException("player_profile_required"); }
                bool withText = operation == "reply_text";
                string[] parts = argument.Split(':', withText ? 3 : 2);
                if (parts.Length != (withText ? 3 : 2)
                    || !int.TryParse(
                        parts[1],
                        NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture,
                        out int choice)
                    ||
                    choice.ToString(CultureInfo.InvariantCulture) != parts[1])
                {
                    throw new ArgumentException("invalid_reply");
                }

                var interaction = new InteractionId(Unsigned(parts[0]));
                if (!commands.Any(id => client.Result(id)?.Interaction?.Id == interaction))
                {
                    throw new ArgumentException("interaction_not_owned");
                }

                return WriteReceipt(w, withText ? client.Reply(interaction, choice, parts[2]) : client.Reply(interaction, choice));
            case "cancel":
                return WriteReceipt(w, CancelCommand(Result(argument).Correlation.Command));
            case "wait":
                Empty(argument);
                return w.Nil();
            case "log":
                int size = LuaMachine.Utf8.GetByteCount(argument) + 1;
                if (size > limits.OutputBytes - outputBytes)
                {
                    throw new InvalidOperationException("output_budget");
                }

                output.Append(argument).Append('\n');
                outputBytes += size;
                return w.Nil();
            default:
                throw new ArgumentException("unknown_host_operation");
        }
    }

    private static void Empty(string value)
    {
        if (value.Length != 0)
        {
            throw new ArgumentException("unexpected_host_argument");
        }
    }

    private static string Decimal(ulong value) => value.ToString(CultureInfo.InvariantCulture);

    private static ulong Unsigned(string value)
    {
        if (!ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id)
            || Decimal(id) != value)
        {
            throw new ArgumentException("invalid_identity");
        }

        return id;
    }

    private CommandUpdate Result(string value)
    {
        var id = new CommandId(Unsigned(value));
        if (!commands.Contains(id))
        {
            throw new ArgumentException("command_not_owned");
        }

        return GetResult(id) ?? throw new InvalidOperationException("command_unavailable");
    }

    private static JsonNode WriteReceipt(ReplyBuilder w, InputReceipt receipt) => w.Object(
        ("accepted", w.Boolean(receipt.Accepted)), ("code", w.Text(receipt.Code)));

    internal static JsonNode WriteUpdate(ReplyBuilder w, CommandUpdate update) => w.Object(
        ("id", w.Text(Decimal(update.Correlation.Command.Value))),
        ("status", w.Text(update.Status.ToString())), ("code", w.Text(update.Code)),
        ("effects", w.Integer(update.Committed.Count)),
        ("interaction", update.Interaction is { } interaction
            ? w.Object(("id", w.Text(Decimal(interaction.Id.Value))),
                ("prompt", w.Text(interaction.Spec.Prompt)),
                ("choices", w.Array(interaction.Spec.Choices.Select(w.Integer))),
                ("text_input", interaction.Spec.TextInput is { } field ? w.Object(
                    ("label", w.Text(field.Label)), ("initial", w.Text(field.InitialText)),
                    ("max_length", w.Integer(field.MaximumLength)), ("submit_choice", w.Integer(field.SubmitChoice))) : w.Nil()))
            : w.Nil()),
        ("result", w.Object(update.Result.Select(item => (item.Name, (JsonNode?)WriteValue(w, item.Value))).ToArray())));

    private static JsonNode WriteValue(ReplyBuilder w, CommandValue value) => value switch
    {
        CommandValue.Integer number => w.Integer(number.Value),
        CommandValue.Boolean boolean => w.Boolean(boolean.Value),
        CommandValue.Text text => w.Text(text.Value),
        CommandValue.Civilization civ => w.Integer(civ.Value.Value),
        CommandValue.Unit unit => w.Object(("slot", w.Integer(unit.Value.Slot.Value)),
            ("token", w.Text(Decimal(unit.Value.Token.Value)))),
        CommandValue.City city => w.Object(("slot", w.Integer(city.Value.Slot.Value)),
            ("token", w.Text(Decimal(city.Value.Token.Value)))),
        _ => throw new InvalidOperationException("unsupported_command_value")
    };

    private void Stop(ScriptStatus status, string error)
    {
        Status = status;
        Error = error;
        machine.Dispose();
        reply = null;
        waitingDialog = null;
        // Cancellation uses the ordinary command protocol. The owner must continue
        // pumping accepted cancellations/required replies; already committed effects survive.
        foreach (var id in commands)
        {
            try
            {
                if (GetResult(id) is { } result && !result.Status.Terminal())
                {
                    CancelCommand(id);
                }
            }
            catch (AccessException) { }
        }
    }

    public void Cancel()
    {
        if (!disposed && Status is ScriptStatus.Running or ScriptStatus.Paused)
        {
            Stop(ScriptStatus.Cancelled, "");
        }
    }

    /// <summary>Stops polling and submissions until Resume. The owner still pumps the session.</summary>
    public void Pause()
    {
        if (!disposed && Status == ScriptStatus.Running)
        {
            Status = ScriptStatus.Paused;
        }
    }

    public void Resume()
    {
        if (!disposed && Status == ScriptStatus.Paused)
        {
            Status = ScriptStatus.Running;
        }
    }

    /// <summary>Host-only handoff barrier after the session revokes the outgoing
    /// player lease. Retains the private VM and accepted command IDs without polling
    /// or dispatching another request. Scenario tasks retain their separate authority.</summary>
    public void SuspendForHandoff()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (playerScope is null || Status is not (ScriptStatus.Running or ScriptStatus.Paused))
        { throw new InvalidOperationException("Only a live player task can suspend for handoff"); }
        try
        {
            _ = client.Identity;
            throw new InvalidOperationException("Revoke the outgoing player binding before suspending its task");
        }
        catch (AccessException error) when (error.Failure == AccessFailure.Revoked) { }
        SuspendedForHandoff = true;
    }

    /// <summary>Resume only under a fresh authenticated lease for the original
    /// player/session/access scope. Explicit user pause survives this rebind.
    /// Commands already admitted remain owned receipts, never resubmitted.</summary>
    public void RebindAfterHandoff(IPlayerClient incoming)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(incoming);
        if (!SuspendedForHandoff || Status is not (ScriptStatus.Running or ScriptStatus.Paused))
        { throw new InvalidOperationException("Suspend the player task before rebinding"); }
        var identity = incoming.Identity;
        if (playerScope is null || identity with { Controller = playerScope.Controller } != playerScope)
        { throw new ArgumentException("The returning binding must retain the task's player and session scope", nameof(incoming)); }
        player = incoming;
        SuspendedForHandoff = false;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        Cancel();
        machine.Dispose();
        disposed = true;
    }
}
