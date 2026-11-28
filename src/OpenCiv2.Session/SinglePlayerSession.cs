using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>Presentation and retained report windows for a local session. All gameplay
/// services are constructed by SinglePlayerSession; these ports own no gameplay choices.</summary>
public sealed record SinglePlayerSessionPresentation(SinglePlayerGameplayPresentation Gameplay,
    SinglePlayerCityPresentation Cities, SinglePlayerUnitExecutionPresentation Units,
    SinglePlayerCivilizationTurnEffects Civilization, SinglePlayerRoundEffects Rounds,
    Func<HumanMovementView> View, Func<CityEspionageVisit, InteractionSpec> Visit,
    Func<EmissaryIntelligence, InteractionSpec> Intelligence,
    Func<CaptureCityVisit, InteractionSpec> Capture, Func<HutCityVisit, InteractionSpec> Hut)
{
    /// <summary>P05/P07 trusted host reveal mode, independent of saved Scored status.
    /// Ordinary player commands cannot grant themselves this report access.</summary>
    public Func<bool> UnrestrictedReports { get; init; } = () => false;
}

/// <summary>Owns the complete shared local service graph and round lifetime over an already
/// configured, inactive runtime. Registers commands, starts the client session and then pins
/// the world. Setup/load and runtime disposal remain with the outer desktop owner.
/// Recreate after replacing the world or installed rules. This is not a setup wizard.</summary>
public sealed partial class SinglePlayerSession : IDisposable
{
    public const string Advance = "turn.advance", EndTurn = "turn.end", Select = "unit.select";
    private const ulong StackStepsPerSlice = 5_000_000;
    private readonly StackBudget stackBudget = new(StackStepsPerSlice, 64);
    private readonly SessionRuntime runtime;
    private readonly SinglePlayerSessionPresentation presentation;
    private readonly SinglePlayerRoundHost rounds;
    private OperationContext? current;
    private bool inputHandled, disposed, failed;
    private Func<SinglePlayerGameplay, IContinuation>? initialize;
    private bool initializationStarted;
    public bool Initialized => initialize is null;
    public SinglePlayerGameplay Gameplay { get; }
    public GameReportServices Reports { get; }
    public SinglePlayerUnitExecution Units { get; }
    public SinglePlayerCityTurns Cities { get; }
    public SinglePlayerCivilizationTurns Civilization { get; }
    public CivilizationScore Score { get; }
    public GlobalTurn Global { get; }
    // A player command can close the game while the retained movement phase still
    // holds its previous input boundary. Allow the host to pump final round cleanup.
    public bool NeedsInput => runtime.World.TurnLoopActive && rounds.NeedsInput;
    public bool Stopped => failed || rounds.Stopped;
    public long CompletedRounds => rounds.CompletedRounds;
    private OperationContext Current() => current ?? throw new InvalidOperationException("No active single-player session step");

    public SinglePlayerSession(SessionRuntime runtime, GameplayRandom random, PresentationRandom presentationRandom,
        SinglePlayerGameplayContent content, MovementDispatchInputs inputs, IBarbarianRansomText ransomText,
        Func<Func<OperationContext>, SinglePlayerSessionPresentation> present,
        Func<int, ParticipantId> recipient, IPreferenceWriter preferences, RateDecisionPreferences rateChoices,
        HallOfFame hall, short accelerationSelection, string call,
        Func<SinglePlayerGameplay, IContinuation>? initialize = null)
    {
        if (runtime.Active)
        { throw new InvalidOperationException("Configure a new inactive runtime before starting single-player play"); }
        ArgumentException.ThrowIfNullOrEmpty(call);
        var world = runtime.World;
        var process = runtime.Process;
        var rules = process.Rules.Definitions;
        if (world.Globals.Multiplayer != GameMode.SinglePlayer)
        { throw new InvalidOperationException("This host requires single-player mode"); }
        this.runtime = runtime;
        runtime.RegisterPlayerDialogs(admit: PlayerAdmission);
        this.initialize = initialize;
        presentation = present(Current);
        Gameplay = new(world, process, random, content, presentation.Gameplay.Effects, call + "/gameplay", stackBudget);
        Units = new(world, process, random, Gameplay, content.Values.Calendar, ransomText, presentation.Units.Effects);
        Cities = new(world, process, random, Gameplay, content.Values, content.FoodName, presentation.Cities.Effects);
        Civilization = new(world, process, random, Gameplay, Cities, content.Values,
            presentation.Civilization, preferences, rateChoices);
        var performance = new SpaceshipPerformance(world, rules, content.Values.Spaceship, content.Values.Calendar);
        Score = new(world, content.Values.Scoring, performance, Gameplay.Economy);
        Reports = new(Score, content.Values.Calendar);
        var life = Gameplay.Lifecycle;
        var spawning = new BarbarianSpawning(world, rules, random, life.Units, Gameplay.Stacks,
            life.Loss, life.Elimination, life.Incidents, presentation.Gameplay.Turns, content.ExtraAdvancePresence);
        Global = new(world, rules, random, content.Values.Calendar, spawning,
            new(world, presentation.Gameplay.Turns.Notice, presentation.Gameplay.Turns.Redraw), new(world, random),
            new(world, Score), new(world, rules, life.Elimination, life.Incidents));
        var movement = PlayerMovementCommands.Define(_ => new(Gameplay.Movement, Gameplay.Focus, inputs,
            () => presentation.View().Cursor, hall, recipient, presentation.Visit, presentation.Intelligence,
            presentation.Capture, presentation.Hut)
        { Reports = Reports });
        runtime.RegisterCommand(movement with
        {
            Admit = (actor, request, state) => new(PlayerAdmission(actor) ?? movement.Admit(actor, request, state).Rejection),
            Execute = request => new Scoped(this, context => PlayerAdmission(context.Actor)
                ?? movement.Admit(context.Actor, request, context.World).Rejection,
                _ => movement.Execute(request), true)
        });
        runtime.RegisterCommand(new(new(1, Select, "Activate an owned unit with retained contact handling.", AccessClass.Player,
            new([new("unit", ValueKind.Unit)]), new([])),
            (actor, request, _) => new(SelectionAdmission(actor, request)), request => new Scoped(this,
                context => SelectionAdmission(context.Actor, request), context =>
                {
                    var unit = Target(request);
                    var selection = new UnitStackSelection(world, context.Process.Rules, Gameplay.Stacks, Gameplay.Focus, Gameplay.Lifecycle.Revelation);
                    return new UnitStackSelectionOperation(selection.BeginSelected(unit.Slot,
                        world.Entities.Units.At(unit.Slot).Position, world.Multiplayer.LocalHuman,
                        FormattableString.Invariant($"select/{context.Correlation.Session.Value}/{context.Correlation.Command.Value}")),
                        recipient, presentation.Intelligence);
                }, true)));
        RegisterRoundCommand(Advance, false);
        RegisterRoundCommand(EndTurn, true);
        RegisterUnitCommands(inputs, recipient, hall);
        RegisterCityCommands(recipient, hall);
        RegisterCivilizationCommands(preferences, rateChoices, hall, recipient, content);
        RegisterAdvisorCommands();
        runtime.EnableLocalPlay(authoredProjection: false);
        runtime.BeginClientSession(random, presentationRandom);
        rounds = new(runtime, Global, Gameplay, Civilization, Units, random, content.Starts, inputs, hall,
            accelerationSelection, call + "/round", presentation.Rounds, presentation.View, recipient,
            presentation.Visit, presentation.Intelligence, presentation.Capture, presentation.Hut, Reports);
        runtime.AttachSinglePlayer(this);
    }

    private static UnitTarget Target(CommandRequest request) =>
        ((CommandValue.Unit)CommandDescriptor.Value(request.Arguments, "unit")).Value;
    private string? OwnerAdmission(CommandActor actor)
    {
        if (disposed || failed || rounds is null || rounds.Stopped)
        { return "session_stopped"; }
        if (!Initialized && initializationStarted)
        { return "load_pending"; }
        var world = runtime.World;
        return actor.Source is not null || actor.Civilization.Value != world.Multiplayer.LocalHuman ? "local_player_required" : null;
    }
    private string? PlayerAdmission(CommandActor actor) => OwnerAdmission(actor)
        ?? (!Initialized ? "load_pending" : !rounds.NeedsInput ? "player_input_required" : LocalPlayCommands.ValidatePhase(actor, runtime.World));
    internal bool CanAct(CommandActor actor) => PlayerAdmission(actor) is null;
    internal bool CanAdvance(CommandActor actor) => OwnerAdmission(actor) is null;
    private string? SelectionAdmission(CommandActor actor, CommandRequest request)
    {
        if (PlayerAdmission(actor) is { } error)
        { return error; }
        var target = Target(request);
        var units = runtime.World.Entities.Units;
        return !units.Live(target.Slot) || units.At(target.Slot).Token != target.Token
            || units.At(target.Slot).Owner != actor.Civilization ? "unit_not_available" : null;
    }
    private void RegisterRoundCommand(string name, bool endTurn) => runtime.RegisterCommand(new(
        new(1, name, endTurn ? "End the human phase and continue the civilization round." : "Continue to the next player input or round boundary.",
            AccessClass.Player, new([]), SinglePlayerRoundHost.ResultSchema),
        (actor, _, _) => new(endTurn ? PlayerAdmission(actor) : OwnerAdmission(actor)),
        _ => new Scoped(this, context => endTurn ? PlayerAdmission(context.Actor) : OwnerAdmission(context.Actor), context =>
        {
            if (initialize is { } start)
            {
                initializationStarted = true;
                return new Initialization(this, start(Gameplay));
            }
            bool handled = inputHandled;
            if (endTurn)
            {
                UnitPlayerOrders.EndPlayerTurn(context.World, context.Process.Rules.Definitions);
                context.World.PlayerPhaseActive = false;
                handled = true;
                context.Publish();
            }
            var segment = rounds.BeginSegment(handled);
            inputHandled = false;
            return segment;
        }, false)));

    // F06 completion owns the first advance. F04 starts only in a later command;
    // pending load decisions cannot admit gameplay or another initialization.
    private sealed class Initialization(SinglePlayerSession host, IContinuation child) : IContinuation
    {
        private bool completed;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            var step = input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout
                ? new OperationStep(CommandStatus.Cancelled, Code: "load_cancelled") : child.Resume(context, input);
            if (!step.Status.Terminal())
            { return step; }
            completed = true;
            if (step.Status == CommandStatus.Completed)
            { host.initialize = null; }
            else
            { host.failed = true; }
            context.Publish();
            return step with
            {
                Result = new([
                new("input_required", new CommandValue.Boolean(false)),
                new("round_complete", new CommandValue.Boolean(false)),
                new("session_stopped", new CommandValue.Boolean(host.failed))])
            };
        }
        public void Dispose()
        {
            if (!completed)
            { host.failed = true; }
            child.Dispose();
        }
    }

    public void RequestStop() { ObjectDisposedException.ThrowIf(disposed, this); if (!failed) { rounds.RequestStop(); } }
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        try
        { rounds.Dispose(); }
        finally { runtime.DetachSinglePlayer(this); }
    }

    private sealed class Scoped(SinglePlayerSession host, Func<OperationContext, string?> validate,
        Func<OperationContext, IContinuation> create, bool handlesInput, IContinuation? restoredChild = null) : IContinuation
    {
        internal bool CanCaptureRound(SinglePlayerSession candidate) => ReferenceEquals(host, candidate) && !handlesInput
            && !disposed && !faulted && completed is null && host.rounds.OwnsEventSegment(child);
        private IContinuation? child = restoredChild;
        private OperationStep? completed;
        private bool disposed, faulted;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted)
            { throw new InvalidOperationException("A failed session command cannot resume"); }
            if (completed is not null)
            { return completed; }
            ObjectDisposedException.ThrowIf(host.disposed, host);
            if (!ReferenceEquals(context.World, host.runtime.World) || !ReferenceEquals(context.Process, host.runtime.Process))
            { throw new InvalidOperationException("The command belongs to its original session world"); }
            host.current = context;
            try
            {
                // This is a host execution guard, not a finite allowance for the game's
                // lifetime. Retained children share the guard within each cooperative slice.
                host.stackBudget.Steps = StackStepsPerSlice;
                if (child is null)
                {
                    if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
                    { return completed = new(CommandStatus.Cancelled, Code: "cancelled"); }
                    if (validate(context) is { } error)
                    { return completed = new(CommandStatus.Failed, Code: error); }
                    child = create(context);
                }
                var step = child.Resume(context, input);
                if (step.Status.Terminal())
                {
                    if (handlesInput)
                    { host.inputHandled = true; }
                    completed = step;
                }
                return step;
            }
            catch
            {
                faulted = true;
                if (!handlesInput)
                { host.failed = true; }
                if (handlesInput && child is not null)
                { host.inputHandled = true; }
                child?.Dispose();
                context.Publish();
                throw;
            }
            finally { host.current = null; }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
