using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Presentation and retained report windows for a local session. All gameplay
/// services are constructed by LocalGameplaySession; these ports own no gameplay choices.</summary>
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
    public Func<bool>? InitializeShip { get; init; }
    public Func<bool> CityWindowOpen { get; init; } = () => false;
    public Func<AdvisorKind?> DisplayedAdvisor { get; init; } = () => null;
    public Action RefreshAdvisor { get; init; } = () => { };
    public Action<CitySlot> InvalidateCity { get; init; } = _ => { };
}

/// <summary>Shared gameplay graph, scoped player commands and presentation context for local games.
/// Derived owners select their round scheduler, initialization and persistence profile.</summary>
public abstract partial class LocalGameplaySession : IDisposable
{
    public const string Advance = "turn.advance", EndTurn = "turn.end", Select = "unit.select", ActivateStack = "unit.activate-stack";
    private const ulong StackStepsPerSlice = 5_000_000;
    private readonly StackBudget stackBudget = new(StackStepsPerSlice, 64);
    protected readonly SessionRuntime runtime;
    private readonly Func<int, ParticipantId> scenarioRecipient;
    private sealed class SuppressedShip : ISpaceshipWindowOperation
    {
        public bool Opened => true;
        public OperationStep Resume(OperationContext context, OperationInput input) => new();
        public void Dispose() { }
    }
    protected readonly SinglePlayerSessionPresentation presentation;
    protected OperationContext? current;
    protected bool inputHandled, disposed, failed;
    public virtual bool Initialized => true;
    public SinglePlayerGameplay Gameplay { get; }
    public GameReportServices Reports { get; }
    public SinglePlayerUnitExecution Units { get; }
    public SinglePlayerCityTurns Cities { get; }
    public SinglePlayerCivilizationTurns Civilization { get; }
    public CivilizationScore Score { get; }
    public GlobalTurn Global { get; }
    internal NameCatalog EditorNames { get; }
    internal CalendarValues EditorCalendar { get; }
    internal Func<TutorialTextKind, TutorialTextValues?, string>? TutorialText { get; }
    internal Func<CityNoticeTextKind, CityNoticeTextValues, string>? CityNoticeText { get; }
    internal Func<TurnNoticeTextKind, TurnNoticeTextValues, string>? TurnNoticeText { get; }
    internal Func<GovernmentTextKind, GovernmentTextValues, GovernmentPromptText>? GovernmentText { get; }
    internal Func<RateTextKind, RateTextValues, RatePromptText>? RateText { get; }
    internal Func<ResearchTextKind, ResearchTextValues, string>? ResearchText { get; }
    internal Func<ForeignTextKind, ForeignTextValues, string>? ForeignText { get; }
    internal Func<AudienceTextKind, AudienceTextValues, string>? AudienceText { get; }
    internal Func<DiplomacyTextKind, DiplomacyTextValues, string>? DiplomacyText { get; }
    internal Func<MovementTextKind, MovementTextValues, string>? MovementText { get; }
    internal Func<UnitActionTextKind, UnitActionTextValues, string>? UnitActionText { get; }
    internal Func<ProductionTextKind, ProductionTextValues, string>? ProductionText { get; }
    internal Func<SpaceshipTextKind, SpaceshipTextValues, string>? SpaceshipText { get; }
    internal Func<ResearchInformationKind, ResearchInformationValues, string>? ResearchInformationText { get; }
    internal RateHolds RateHolds { get => editorRateChoices.Holds; set => editorRateChoices.Holds = value; }
    private readonly HallOfFame hall;
    protected readonly IPreferenceWriter editorPreferences;
    protected readonly RateDecisionPreferences editorRateChoices;
    protected abstract bool HasInputBoundary { get; }
    public bool NeedsInput => runtime.World.TurnLoopActive && HasInputBoundary;
    public abstract bool Stopped { get; }
    public abstract long CompletedRounds { get; }
    protected OperationContext Current() => current ?? throw new InvalidOperationException("No active local session step");

    protected LocalGameplaySession(SessionRuntime runtime, GameplayRandom random,
        SinglePlayerGameplayContent content, MovementDispatchInputs inputs, IBarbarianRansomText ransomText,
        Func<Func<OperationContext>, SinglePlayerSessionPresentation> present,
        Func<int, ParticipantId> recipient, IPreferenceWriter preferences, RateDecisionPreferences rateChoices,
        HallOfFame hall, string call)
    {
        if (runtime.Active)
        { throw new InvalidOperationException("Configure a new inactive runtime before starting local play"); }
        ArgumentException.ThrowIfNullOrEmpty(call);
        var world = runtime.World;
        var process = runtime.Process;
        var rules = process.Rules.Definitions;
        if (world.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat or GameMode.Tcp))
        { throw new InvalidOperationException("This host requires a local game mode"); }
        this.runtime = runtime;
        EditorNames = content.Names;
        EditorCalendar = content.Values.Calendar;
        TutorialText = content.TutorialText;
        CityNoticeText = content.CityNoticeText;
        TurnNoticeText = content.TurnNoticeText;
        GovernmentText = content.GovernmentText;
        RateText = content.RateText;
        ResearchText = content.ResearchText;
        ForeignText = content.ForeignText;
        AudienceText = content.AudienceText;
        DiplomacyText = content.DiplomacyText;
        MovementText = content.MovementText;
        UnitActionText = content.UnitActionText;
        ProductionText = content.ProductionText;
        SpaceshipText = content.SpaceshipText;
        ResearchInformationText = content.ResearchInformationText;
        this.hall = hall;
        editorPreferences = preferences;
        editorRateChoices = rateChoices;
        scenarioRecipient = recipient;
        runtime.RegisterPlayerDialogs(admit: PlayerAdmission);
        presentation = present(Current);
        Gameplay = new(world, process, random, content, presentation.Gameplay.Effects, call + "/gameplay", stackBudget);
        Units = new(world, process, random, Gameplay, content.Values.Calendar, content.Ransom ?? ransomText, presentation.Units.Effects);
        Cities = new(world, process, random, Gameplay, content.Values, content.FoodName, presentation.Cities.Effects);
        if (presentation.InitializeShip is { } initializeShip)
        {
            bool active = false;
            ISpaceshipWindowOperation? OpenShip(int owner, OwnedList<short> previous)
            {
                if (active)
                {
                    return new SuppressedShip();
                }

                if (!initializeShip())
                {
                    return null;
                }

                bool automatic = owner < 0;
                if (automatic)
                {
                    owner = -owner;
                }

                active = true;
                return new SpaceshipStatusOperation(owner, !automatic && owner == world.Multiplayer.LocalHuman, _ => Cities.Spaceship,
                    null, content.Values.Spaceship, content.Values.Calendar, previous, () => active = false, automatic);
            }
            presentation = presentation with { Civilization = presentation.Civilization with { ShipWindow = OpenShip } };
        }
        Civilization = new(world, process, random, Gameplay, Cities, content.Values,
            presentation.Civilization, preferences, rateChoices);
        var performance = new SpaceshipPerformance(world, rules, content.Values.Spaceship, content.Values.Calendar);
        Score = new(world, content.Values.Scoring, performance, Gameplay.Economy);
        Reports = new(Score, content.Values.Calendar) { HistorianText = content.HistorianText, Fame = content.Fame, Throne = content.Throne, EndingText = content.EndingText, ArrivalText = content.ArrivalText, NativeEndingText = content.NativeEndingText, FormatCalendar = content.FormatCalendar };
        var life = Gameplay.Lifecycle;
        var spawning = new BarbarianSpawning(world, rules, random, life.Units, Gameplay.Stacks,
            life.Loss, life.Elimination, life.Incidents, presentation.Gameplay.Turns, content.ExtraAdvancePresence);
        Global = new(world, rules, random, content.Values.Calendar, spawning,
            new(world, presentation.Gameplay.Turns.Notice, presentation.Gameplay.Turns.Redraw), new(world, random),
            new(world, Score), new(world, rules, life.Elimination, life.Incidents));
        movementBinding = _ => new(Gameplay.Movement, Gameplay.Focus, inputs,
            () => presentation.View().Cursor, hall, recipient, presentation.Visit, presentation.Intelligence,
            presentation.Capture, presentation.Hut)
        { Reports = Reports };
        var movement = PlayerMovementCommands.Define(movementBinding);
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
        // P01 clicks enter View before U04 discovery. Orders/Activate in
        // Move instead operates on the current actor and ignores the cursor.
        string? StackAdmission(CommandActor actor, CommandRequest request)
        {
            if (SelectionAdmission(actor, request) is { } error)
            {
                return error;
            }

            var target = Target(request);
            return world.Entities.Units.At(target.Slot).Position != new MapPoint(Number(request, "x"), Number(request, "y"))
                || Number(request, "inspect") is not (0 or 1)
                || Number(request, "inspect") == 0 && world.MovementMode == MovementMode.MoveUnits && world.Globals.ActiveUnit != target.Slot
                ? "unit_not_available" : null;
        }
        runtime.RegisterCommand(new(new(1, ActivateStack, "Select from the owned stack at the cursor or active unit.",
            AccessClass.Player, new([new("unit", ValueKind.Unit), new("x"), new("y"), new("inspect")]), new([])),
            (actor, request, _) => new(StackAdmission(actor, request)), request => new Scoped(this,
                context => StackAdmission(context.Actor, request), context =>
                {
                    if (Number(request, "inspect") != 0)
                    {
                        world.MovementMode = MovementMode.View;
                    }

                    var selection = new UnitStackSelection(world, context.Process.Rules, Gameplay.Stacks, Gameplay.Focus, Gameplay.Lifecycle.Revelation);
                    return new UnitStackSelectionOperation(selection.Begin(new(Number(request, "x"), Number(request, "y")),
                        world.Multiplayer.LocalHuman, Call(context, "stack")), recipient, presentation.Intelligence);
                }, true)));
        RegisterUnitCommands(inputs, recipient, hall);
        RegisterCityCommands(recipient, hall);
        RegisterCivilizationCommands(preferences, rateChoices, hall, recipient, content);
        RegisterAdvisorCommands(content.FormatCalendar, content.WonderEras);
        runtime.EnableLocalPlay(authoredProjection: false);
    }

    protected static SessionRuntime RequireMode(SessionRuntime runtime, GameMode mode)
    {
        if (runtime.World.Globals.Multiplayer != mode)
        { throw new InvalidOperationException("The configured world does not match the local session owner"); }
        return runtime;
    }
    private static UnitTarget Target(CommandRequest request) =>
        ((CommandValue.Unit)CommandDescriptor.Value(request.Arguments, "unit")).Value;
    // N01 §13. Only a fresh world reveals starts. The ordered contact
    // pass also runs on resume and includes each human's self-pair.
    protected void BeginHumanContact(Action<TileSyncEffect>? publish = null)
    {
        var world = runtime.World;
        if (world.Multiplayer.ResumeCiv == 0 && world.Globals.Turn == 0
            && (world.Multiplayer.Saved.ShowHumanStarts != 0 || world.Globals.Difficulty == Difficulty.Chieftain))
        {
            var controls = new TileSyncControls((int)world.Globals.Multiplayer,
                !world.Multiplayer.NetworkHost, true, true);
            for (int index = 0; index < world.Map.Geometry.Area; ++index)
            {
                if (world.Map.Tiles[index].RevealedTo.Intersects(world.Globals.HumanPlayers))
                {
                    world.Map.Mutate(new TileChange.Revelation(world.Map.Geometry.Coordinates(index),
                        world.Globals.HumanPlayers), synchronize: true,
                        controls: controls, publish: publish);
                }
            }
            if (publish != null)
            { world.FlushTileBatch?.Invoke(); }
        }
        if (world.Multiplayer.Saved.ShowHumanStarts != 0 || world.Globals.Difficulty == Difficulty.Chieftain)
        {
            for (int source = 0; source < EntityLimits.Civilizations; ++source)
            {
                for (int target = 0; target < EntityLimits.Civilizations; ++target)
                {
                    if (world.Globals.HumanPlayers.Contains(source) && world.Globals.HumanPlayers.Contains(target))
                    { DiplomaticRelations.Set(world, source, target, new() { Contact = true }); }
                }
            }
        }
    }

    protected virtual string? OwnerAdmission(CommandActor actor)
    {
        if (disposed || failed || Stopped)
        { return "session_stopped"; }
        return actor.Source is not null || actor.Civilization.Value != runtime.World.Multiplayer.LocalHuman
            ? "local_player_required" : null;
    }
    protected string? PlayerAdmission(CommandActor actor) => OwnerAdmission(actor)
        ?? (!Initialized ? "load_pending" : !HasInputBoundary ? "player_input_required" : LocalPlayCommands.ValidatePhase(actor, runtime.World));
    internal bool CanAct(CommandActor actor) => PlayerAdmission(actor) is null;
    internal virtual bool CanAdvance(CommandActor actor) => OwnerAdmission(actor) is null;
    private string? SelectionAdmission(CommandActor actor, CommandRequest request)
    {
        if (PlayerAdmission(actor) is { } error)
        { return error; }
        var target = Target(request);
        var units = runtime.World.Entities.Units;
        return !units.Live(target.Slot) || units.At(target.Slot).Token != target.Token
            || units.At(target.Slot).Owner != actor.Civilization ? "unit_not_available" : null;
    }

    public abstract void RequestStop();
    protected abstract void DisposeRounds();
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        try
        { DisposeRounds(); }
        finally { runtime.DetachLocalGameplay(this); }
    }

    protected sealed class Scoped(LocalGameplaySession host, Func<OperationContext, string?> validate,
        Func<OperationContext, IContinuation> create, bool handlesInput, IContinuation? restoredChild = null,
        bool consumesInput = true) : IContinuation
    {
        internal IContinuation? RetainedChild(LocalGameplaySession candidate, bool playerInput = false) => ReferenceEquals(host, candidate) && handlesInput == playerInput
            && !disposed && !faulted && completed is null ? child : null;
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
                    if (handlesInput && consumesInput)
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
                if (handlesInput && consumesInput && child is not null)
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
