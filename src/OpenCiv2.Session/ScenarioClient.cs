using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

internal sealed class ScenarioLease(ScenarioIdentity identity, ScenarioGrant grant)
{
    public ScenarioIdentity Identity { get; } = identity;
    public ScenarioGrant Grant { get; } = grant;
    public bool Active = true;
    public ulong SubmissionCursor;
}

public sealed partial class SessionRuntime
{
    public const string ScenarioMoney = "scenario.change-money", ScenarioDialog = "scenario.dialog", ScenarioOrderUnit = "scenario.order-unit",
        ScenarioAggression = "scenario.make-aggression", ScenarioTechnology = "scenario.give-technology", ScenarioCreateUnit = "scenario.create-unit",
        ScenarioSetInteger = "scenario.set-integer", ScenarioSetBoolean = "scenario.set-boolean", ScenarioSetText = "scenario.set-text";
    private static bool ScenarioVariableCommand(string name) => name is ScenarioSetInteger or ScenarioSetBoolean or ScenarioSetText;
    private static ScenarioValue VariableValue(CommandValue value) => value switch
    { CommandValue.Integer n => new(Integer: n.Value), CommandValue.Boolean b => new(Boolean: b.Value), CommandValue.Text t => new(Text: t.Value), _ => throw new ArgumentException("invalid_scenario_value") };
    private static CommandValue VariableValue(ScenarioValue value) => value.Integer is { } n ? new CommandValue.Integer(n)
        : value.Boolean is { } b ? new CommandValue.Boolean(b) : new CommandValue.Text(value.Text!);
    internal static readonly OwnedList<CommandDescriptor> ScenarioDescriptors = new([
        new(1, ScenarioCreateUnit, "Create an S02 unit at the first eligible location, retaining revelation/contact decisions.", AccessClass.Player,
            new([new("civilization", ValueKind.Civilization), new("type"), new("locations", ValueKind.Text), new("veteran", ValueKind.Boolean), new("home", ValueKind.Text, false)]),
            new([new("result"), new("invoked", ValueKind.Boolean), new("unit", ValueKind.Unit, false)])),
        new(1, ScenarioTechnology, "Grant an advance through S02/V03, retaining private Library and emissary choices.", AccessClass.Player,
            new([new("civilization", ValueKind.Civilization), new("advance")]), new([new("result")])),
        new(1, ScenarioAggression, "Invoke S02 force-war with explicit civilizations; a zero result can still change treaties.", AccessClass.Player,
            new([new("who", ValueKind.Civilization), new("whom", ValueKind.Civilization)]),
            new([new("result"), new("invoked", ValueKind.Boolean)])),
        new(1, ScenarioOrderUnit, "Assign an S02 go-to order to an identified AI unit.", AccessClass.Player,
            new([new("unit", ValueKind.Unit), new("civilization", ValueKind.Civilization), new("x", ValueKind.Integer), new("y", ValueKind.Integer)]),
            new([new("result")])),
        new(1, ScenarioSetInteger, "Set a declared scenario integer.", AccessClass.Player,
            new([new("name", ValueKind.Text), new("value", ValueKind.Integer)]), new([new("changed", ValueKind.Boolean)])),
        new(1, ScenarioSetBoolean, "Set a declared scenario Boolean.", AccessClass.Player,
            new([new("name", ValueKind.Text), new("value", ValueKind.Boolean)]), new([new("changed", ValueKind.Boolean)])),
        new(1, ScenarioSetText, "Set declared scenario text.", AccessClass.Player,
            new([new("name", ValueKind.Text), new("value", ValueKind.Text)]), new([new("changed", ValueKind.Boolean)])),
        new(1, ScenarioMoney, "Apply the S02 treasury action to a civilization.", AccessClass.Player,
            new([new("civilization", ValueKind.Civilization), new("amount", ValueKind.Integer)]), new([new("result")])),
        new(1, ScenarioDialog, "Await a private choice from an explicitly granted participant.", AccessClass.Player,
            new([new("recipient", ValueKind.Text), new("spec", ValueKind.Text)]),
            new([new("outcome", ValueKind.Text), new("default_used", ValueKind.Boolean), new("choice", ValueKind.Text, false), new("text", ValueKind.Text, false)]))]);

    internal bool ScenarioAuthorityUsed => state.ScenarioAuthorityUsed;

    /// <summary>Explicit trusted-host activation, separate from every player/developer lease.
    /// Supports local single-player and hotseat scenarios. No script is loaded or executed here.</summary>
    internal IScenarioClient BindScenario(string scenarioId, string scriptSha256, uint apiVersion, ScenarioGrant grant)
    {
        state.RequireActive();
        if (state.Advancing || state.Pending || state.Replay is not null || state.SingleReplay is { NativeScenario: false })
        { throw new InvalidOperationException("Activate scenario authority between commands at a supported owner boundary"); }
        if (!state.World.Globals.Status.HasScenario || state.World.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat))
        { throw new NotSupportedException("Scenario authority requires a local scenario"); }
        ArgumentNullException.ThrowIfNull(grant);
        if (string.IsNullOrEmpty(scenarioId) || scenarioId.Length > 256 || !char.IsAsciiLetterLower(scenarioId[0])
            || scenarioId.Any(c => !char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && c is not ('.' or '_' or '-'))
            || scriptSha256 is not { Length: 64 } || scriptSha256.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f'))
            || apiVersion != 1 || (grant.Read & ~ScenarioReadScope.All) != 0
            || grant.Operations.Distinct(StringComparer.Ordinal).Count() != grant.Operations.Count
            || grant.Operations.Any(n => !ScenarioDescriptors.Any(d => d.Name == n))
            || grant.Recipients.Select(r => r.Participant).Distinct().Count() != grant.Recipients.Count
            || grant.Recipients.Any(r => !state.Participants.TryGetValue(r.Participant.Value, out var seat)
                || seat.Connection is not null || seat.Civilization != r.Civilization))
        { throw new ArgumentException("Invalid scenario identity or grant"); }
        var identity = new ScenarioIdentity(state.Identity, state.Session, new(RuntimeState.Assign(ref state.NextController)),
            scenarioId, scriptSha256, apiVersion);
        var lease = new ScenarioLease(identity, grant);
        state.ScenarioLeases.Add(identity.Controller.Value, lease);
        state.ScenarioAuthorityUsed = true;
        dialogClock ??= new SystemPlatformClock();
        return new ScenarioClient(state, lease, dialogClock);
    }

    private static bool ScenarioRecipientAllowed(RuntimeState state, ScenarioLease lease, ParticipantId participant)
        => lease.Active && lease.Grant.Recipients.Any(r => r.Participant == participant
            && state.Participants.TryGetValue(participant.Value, out var seat)
            && seat.Connection is null && seat.Civilization == r.Civilization);

    private static void RevokeScenario(RuntimeState state, ScenarioLease lease)
    {
        lease.Active = false;
        foreach (var record in state.Commands.Values.Where(r => ReferenceEquals(r.Scenario, lease) && !r.Update.Status.Terminal()).ToArray())
        {
            if (record.Update.Interaction is not null)
            { QueueInput(state, record, new(OperationInputKind.Cancel)); }
            else if (record.Continuation is null)
            { Finish(state, record, CommandStatus.Cancelled, new([]), "scenario_binding_revoked"); }
            // Accepted replies/timeouts have already withdrawn their interaction; they settle once.
        }
    }

    private sealed class ScenarioClient(RuntimeState runtime, ScenarioLease binding, IPlatformClock clock) : IScenarioClient
    {
        private readonly WeakReference<RuntimeState> runtime = new(runtime);
        private readonly WeakReference<ScenarioLease> binding = new(binding);
        private (RuntimeState State, ScenarioLease Lease) Checked()
        {
            if (!runtime.TryGetTarget(out var state) || !state.Active || state.Disposed)
            { throw new AccessException(AccessFailure.SessionEnded); }
            state.RequireOutsideCheckpoint();
            if (!binding.TryGetTarget(out var lease) || !lease.Active || lease.Identity.Session != state.Session)
            { throw new AccessException(AccessFailure.Revoked); }
            return (state, lease);
        }
        public ScenarioIdentity Identity => Checked().Lease.Identity;
        public ScenarioGrant Grant => Checked().Lease.Grant;
        public ulong SubmissionCursor => Checked().Lease.SubmissionCursor;
        public short GlobalTurn
        {
            get
            {
                var (state, lease) = Checked();
                if (!lease.Grant.Read.HasFlag(ScenarioReadScope.Civilizations))
                { throw new UnauthorizedAccessException("scenario_read_not_granted"); }
                return state.World.Globals.Turn;
            }
        }
        public OwnedList<CommandDescriptor> Commands()
        {
            var (_, lease) = Checked();
            return new(ScenarioDescriptors.Where(d => lease.Grant.Operations.Contains(d.Name)));
        }
        private ScenarioPage<T> Page<T>(ScenarioReadScope scope, int offset, int limit, ulong? revision, Func<GameState, IEnumerable<T>> read)
        {
            var (state, lease) = Checked();
            if (!lease.Grant.Read.HasFlag(scope))
            { throw new UnauthorizedAccessException("scenario_read_not_granted"); }
            if (offset < 0 || limit is < 1 or > 32)
            { throw new ArgumentOutOfRangeException(nameof(limit)); }
            if (revision is { } expected && expected != state.Revision)
            { return new(lease.Identity, state.Revision, true, offset, 0, new([])); }
            // Canonical bounded entity/map scans, with at most 32 copied rows returned.
            var rows = read(state.World).ToArray();
            return new(lease.Identity, state.Revision, false, offset, rows.Length, new(rows.Skip(offset).Take(limit)));
        }
        public ScenarioPage<ScenarioUnit> Units(int offset = 0, int limit = 32, ulong? revision = null)
            => Page(ScenarioReadScope.Units, offset, limit, revision, world =>
                world.Entities.Units.Scanned.ToArray().Select((u, i) => (u, i)).Where(p => p.u.Token.Occupied)
                    .Select(p => new ScenarioUnit(new(new((ushort)p.i), p.u.Token), p.u.Owner, p.u.Position, p.u.Type,
                        p.u.MovesUsed, p.u.Damage, p.u.Orders, p.u.Home)));
        public ScenarioPage<ScenarioCity> Cities(int offset = 0, int limit = 32, ulong? revision = null)
            => Page(ScenarioReadScope.Cities, offset, limit, revision, world =>
                world.Entities.Cities.Scanned.ToArray().Select((c, i) => (c, i)).Where(p => p.c.Token.Occupied)
                    .Select(p => new ScenarioCity(new(new((ushort)p.i), p.c.Token), p.c.Owner, p.c.Position, p.c.Name,
                        p.c.Size, p.c.Production, p.c.FoodBox, p.c.ShieldBox)));
        public ScenarioPage<ScenarioCivilization> Civilizations(int offset = 0, int limit = 32, ulong? revision = null)
            => Page(ScenarioReadScope.Civilizations, offset, limit, revision, world => Enumerable.Range(0, EntityLimits.Civilizations).Select(i =>
            {
                var civ = world.Civilizations[i];
                return new ScenarioCivilization(new((byte)i), world.Globals.CivsAlive.Contains(i), world.Globals.HumanPlayers.Contains(i),
                    civ.Gold, (int)civ.Government, civ.Researching, civ.ResearchProgress,
                    new(Enumerable.Range(0, RuleLimits.Advances).Where(civ.Advances.Contains)));
            }));
        public ScenarioPage<ScenarioVariable> Variables(int offset = 0, int limit = 32, ulong? revision = null)
            => Page(ScenarioReadScope.Variables, offset, limit, revision, world => Enumerable.Range(0, world.ScenarioVariables.Count)
                .Select(i => new ScenarioVariable(world.ScenarioVariables.Schema!.Definitions[i].Id, VariableValue(world.ScenarioVariables.Read(i)))));
        public ScenarioMap Map(int offset = 0, int limit = 32, ulong? revision = null)
        {
            var page = Page(ScenarioReadScope.Map, offset, limit, revision, world => !world.Map.Allocated ? [] :
                world.Map.Tiles.ToArray().Select((tile, i) => new ScenarioTile(world.Map.Geometry.Coordinates(i), (byte)tile.Terrain, tile.River, tile.Features)));
            var world = Checked().State.World;
            return new(world.Map.Allocated ? world.Map.Geometry.Width : 0, world.Map.Allocated ? world.Map.Geometry.Height : 0,
                world.Globals.Rules.FlatWorld, page);
        }

        private static ParticipantId Recipient(CommandRequest request)
        {
            string text = ((CommandValue.Text)CommandDescriptor.Value(request.Arguments, "recipient")).Value;
            if (text.Length > 20 || !ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out ulong value)
                || value == 0 || value.ToString(CultureInfo.InvariantCulture) != text)
            { throw new ArgumentException("invalid_scenario_recipient"); }
            return new(value);
        }
        public CommandUpdate Submit(CommandRequest request)
        {
            var (state, lease) = Checked();
            var view = state.SingleReplay?.CaptureView();
            try
            {
                var result = SubmitCore(state, lease, request);
                state.SingleReplay?.Record(new SinglePlayerReplayInput.ScenarioSubmit(lease.Identity.Controller,
                    request, result.Correlation.Command, result.Status, result.Code), view);
                return result;
            }
            catch { state.SingleReplay?.Invalidate(); throw; }
        }
        private CommandUpdate SubmitCore(RuntimeState state, ScenarioLease lease, CommandRequest request)
        {
            var id = Correlation(state);
            lease.SubmissionCursor = id.Command.Value;
            if (state.ContentEditing)
            { return EmptyUpdate(id, code: "editor_busy"); }
            if (!lease.Grant.Operations.Contains(request.Name))
            { return EmptyUpdate(id, code: "command_not_available"); }
            var descriptor = ScenarioDescriptors.Single(d => d.Name == request.Name);
            if (CommandDescriptor.ValidateValues(descriptor.Arguments, request.Arguments) is { } invalid)
            { return EmptyUpdate(id, code: "invalid_arguments:" + invalid); }
            if (state.Advancing || state.Pending)
            { return EmptyUpdate(id, code: "decision_or_command_pending"); }
            if (state.Commands.Values.Count(r => ReferenceEquals(r.Scenario, lease)) >= 64)
            { return EmptyUpdate(id, code: "scenario_command_budget"); }
            if (request.Name is ScenarioAggression or ScenarioTechnology or ScenarioCreateUnit && state.LocalGameplay is null)
            { return EmptyUpdate(id, code: "scenario_owner_required"); }
            if (request.Name == ScenarioCreateUnit)
            {
                try
                { ParseScenarioCreation(request); }
                catch (ArgumentException error) { return EmptyUpdate(id, code: error.Message); }
            }
            if (request.Name == ScenarioTechnology && ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "advance")).Value < 0)
            { return EmptyUpdate(id, code: "invalid_advance"); }
            if (request.Name == ScenarioOrderUnit && ScenarioOrderError(state.World, request) is { } orderError)
            { return EmptyUpdate(id, code: orderError); }
            if (ScenarioVariableCommand(request.Name))
            {
                string name = ((CommandValue.Text)CommandDescriptor.Value(request.Arguments, "name")).Value;
                int index = state.World.ScenarioVariables.Find(name);
                if (index < 0)
                { return EmptyUpdate(id, code: "scenario_variable_unknown"); }
                var value = VariableValue(CommandDescriptor.Value(request.Arguments, "value"));
                if (!state.World.ScenarioVariables.Read(index).SameType(value))
                { return EmptyUpdate(id, code: "scenario_variable_type"); }
                try
                { value.Validate(); }
                catch (ArgumentException) { return EmptyUpdate(id, code: "scenario_variable_value"); }
            }
            PlayerDialog? dialog = null;
            ParticipantId? recipient = null;
            if (request.Name == ScenarioDialog)
            {
                try
                {
                    recipient = Recipient(request);
                    if (!ScenarioRecipientAllowed(state, lease, recipient.Value))
                    { return EmptyUpdate(id, code: "recipient_not_granted"); }
                    dialog = PlayerDialog.Parse(((CommandValue.Text)CommandDescriptor.Value(request.Arguments, "spec")).Value);
                }
                catch (ArgumentException error) { return EmptyUpdate(id, code: error.Message); }
            }
            var definition = ScenarioDefinition(state, lease, request, dialog, recipient, clock);
            var update = EmptyUpdate(id, CommandStatus.Pending);
            state.Commands.Add(id.Command.Value, new(null, request, definition, update) { Scenario = lease });
            state.Ready.Enqueue(new(id.Command, new()));
            return update;
        }
        public CommandUpdate? Result(CommandId command)
        {
            var (state, lease) = Checked();
            return state.Commands.TryGetValue(command.Value, out var record) && ReferenceEquals(record.Scenario, lease) ? Snapshot(record) : null;
        }
        public InputReceipt Cancel(CommandId command)
        {
            var (state, lease) = Checked();
            var view = state.SingleReplay?.CaptureView();
            try
            {
                var result = CancelCore(state, lease, command);
                state.SingleReplay?.Record(new SinglePlayerReplayInput.ScenarioCancel(lease.Identity.Controller, command, result), view);
                return result;
            }
            catch { state.SingleReplay?.Invalidate(); throw; }
        }
        private static InputReceipt CancelCore(RuntimeState state, ScenarioLease lease, CommandId command)
        {
            if (!state.Commands.TryGetValue(command.Value, out var record) || !ReferenceEquals(record.Scenario, lease) || record.Update.Status.Terminal())
            { return new(false, "command_not_available"); }
            if (record.Update.Interaction is { Spec.Cancellable: false })
            { return new(false, "not_cancellable"); }
            if (record.Update.Interaction is not null)
            { return QueueInput(state, record, new(OperationInputKind.Cancel)); }
            if (record.Continuation is not null)
            { return new(false, "input_already_queued"); }
            Finish(state, record, CommandStatus.Cancelled, new([]), "scenario_command_cancelled");
            return new(true, "cancelled");
        }
    }

    private static CommandDefinition ScenarioDefinition(RuntimeState state, ScenarioLease lease, CommandRequest request, PlayerDialog? dialog,
        ParticipantId? recipient, IPlatformClock clock) => new(ScenarioDescriptors.Single(d => d.Name == request.Name),
            (_, _, _) => throw new InvalidOperationException("Scenario dispatch has no player admission"),
            _ => new ScenarioOperation(state, lease, request, dialog, recipient, clock));

    internal sealed class ScenarioOperation(RuntimeState state, ScenarioLease lease, CommandRequest request, PlayerDialog? dialog,
        ParticipantId? recipient, IPlatformClock clock, bool restoreDialog = false, ScenarioTechnologyCommandState? technology = null,
        ScenarioCreationCommandState? creation = null) : IContinuation
    {
        private IContinuation? child = technology is not null
            ? state.LocalGameplay?.RestoreScenarioTechnology(request, technology)
                ?? throw new InvalidOperationException("Scenario technology requires its owning gameplay graph")
            : creation is not null ? state.LocalGameplay?.RestoreScenarioCreation(request, creation)
                ?? throw new InvalidOperationException("Scenario creation requires its owning gameplay graph")
            : restoreDialog ? new AuthoredDialogOperation(dialog!, clock, null, recipient) : null;
        public bool DialogStarted => child is AuthoredDialogOperation;
        public ScenarioTechnologyCommandState? CaptureTechnology() =>
            (child as LocalGameplaySession.ScenarioTechnologyContinuation)?.Capture();
        public ScenarioCreationCommandState? CaptureCreation() =>
            (child as LocalGameplaySession.ScenarioCreationContinuation)?.Capture();
        public bool CanCapture => DialogStarted || child is LocalGameplaySession.ScenarioTechnologyContinuation { CanCapture: true }
            or LocalGameplaySession.ScenarioCreationContinuation { CanCapture: true };
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (input.Kind == OperationInputKind.Begin)
            {
                if (!lease.Active)
                { return new(CommandStatus.Cancelled, Code: "scenario_binding_revoked"); }
                if (request.Name == ScenarioCreateUnit)
                {
                    child = state.LocalGameplay?.BeginScenarioCreation(request)
                        ?? throw new InvalidOperationException("Scenario creation requires its owning gameplay graph");
                    return child.Resume(context, input);
                }
                if (request.Name == ScenarioTechnology)
                {
                    child = state.LocalGameplay?.BeginScenarioTechnology(request)
                        ?? throw new InvalidOperationException("Scenario technology requires its owning gameplay graph");
                    return child.Resume(context, input);
                }
                if (request.Name == ScenarioAggression)
                { return state.LocalGameplay?.ScenarioAggression(context, request) ?? new(CommandStatus.Failed, Code: "scenario_owner_required"); }
                if (request.Name == ScenarioOrderUnit)
                { return OrderScenarioUnit(context, request); }
                if (ScenarioVariableCommand(request.Name))
                {
                    string name = ((CommandValue.Text)CommandDescriptor.Value(request.Arguments, "name")).Value;
                    var value = CommandDescriptor.Value(request.Arguments, "value");
                    int index = context.World.ScenarioVariables.Find(name);
                    if (index < 0)
                    { return new(CommandStatus.Failed, Code: "scenario_variable_unknown"); }
                    bool changed = context.World.ScenarioVariables.Set(index, VariableValue(value));
                    if (changed)
                    { context.Effect(request.Name, new([new("name", new CommandValue.Text(name)), new("value", value)])); }
                    return new(Result: new([new("changed", new CommandValue.Boolean(changed))]));
                }
                if (request.Name == ScenarioMoney)
                {
                    var civ = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "civilization")).Value;
                    int amount = ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "amount")).Value;
                    int result = ScenarioActions.ChangeMoney(context.World, civ.Value, amount);
                    var values = new OwnedList<NamedValue>([new("result", new CommandValue.Integer(result))]);
                    if (result != 0)
                    { context.Effect(ScenarioMoney, values); }
                    return new(Result: values);
                }
                child = new AuthoredDialogOperation(dialog!, clock, null, recipient);
            }
            return child!.Resume(context, input);
        }
        public void Dispose() => child?.Dispose();
    }
}
