using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

public sealed record HumanTurnView(int Civilization, bool RefreshViews, int? RemainingSeconds);
public sealed record LocalCasualtyNotice(int Civilization, int NewCasualties, OwnedList<CasualtyRecord> History);

/// <summary>Locals retained between round segments at human input. The trusted owner must
/// separately restore the matching world, process, RNG, command queues and input-handled latch.
/// This value alone is not a saved game or an authority to replay an accepted command.</summary>
public sealed record SinglePlayerRoundInputState(long CompletedRounds, int NextCivilization, int Civilization,
    bool HumanMoved, bool Fallback, string Failure, HumanMovementInputState Human);

/// <summary>One suspended round segment at a turn-entry event or human start notice. The engine owner
/// separately retains the matching command, private interaction and accepted-input queue.</summary>
public sealed record SinglePlayerRoundEventState(long CompletedRounds, int Civilization, string Failure,
    bool InputHandled, SinglePlayerTurnEntryState? Entry)
{
    public HumanTurnRoundNoticeState? Notices { get; init; }
}
public sealed record HumanTurnRoundNoticeState(bool HumanMoved, HumanTurnNoticesOperationState Operation);

/// <summary>F04 local view ports. PrepareHumanView draws status/color and, when requested,
/// restores the timer and refreshes local views. StopTimer uses non-finalizing semantics;
/// session teardown and map disposal remain separate host operations.</summary>
public sealed record SinglePlayerRoundEffects(Action Enter, Action<HumanTurnView> PrepareHumanView,
    Action<int> CivilizationIndicator, Action RefreshResumedViews, Action<LocalCasualtyNotice> Casualties,
    Action<MapPoint> CenterNotice, Action StopTimer);

/// <summary>F04 §3 single-player rounds over actual global, upkeep and unit services.
/// A segment releases command ownership at human input and round boundaries while the
/// host retains its children and pins the world. Real player commands may run between
/// input segments. This service does not by itself admit a desktop game profile.</summary>
public sealed partial class SinglePlayerRoundHost : IDisposable
{
    public static OwnedList<ValueSchema> ResultSchema { get; } = new([
        new("input_required", ValueKind.Boolean), new("round_complete", ValueKind.Boolean),
        new("session_stopped", ValueKind.Boolean)]);
    private enum Stage { Entry, Scan, Movement, StartHuman, Human, AfterMovement, AfterFallback, Boundary }
    private readonly SessionRuntime runtime;
    private readonly GameState world;
    private readonly GlobalTurn global;
    private readonly SinglePlayerGameplay gameplay;
    private readonly SinglePlayerCivilizationTurns upkeep;
    private readonly SinglePlayerUnitExecution units;
    private readonly HumanTurnNotices notices;
    private readonly StartingPositions starts;
    private readonly MovementDispatchInputs inputs;
    private readonly HallOfFame hall;
    private readonly GameReportServices? reports;
    private readonly short accelerationSelection;
    private readonly string call;
    private readonly SinglePlayerRoundEffects effects;
    private readonly Func<HumanMovementView> view;
    private readonly Func<int, ParticipantId> recipient;
    private readonly Func<CityEspionageVisit, InteractionSpec> visit;
    private readonly Func<EmissaryIntelligence, InteractionSpec> intelligence;
    private readonly Func<CaptureCityVisit, InteractionSpec> capture;
    private readonly Func<HutCityVisit, InteractionSpec> hut;
    private SessionActivity? pin;
    private IContinuation? child;
    private bool dismissWithinRound;
    private HumanMovementPhaseHost? human;
    private Stage stage;
    private int nextCivilization, civilization;
    private long round;
    private bool humanMoved, fallback, humanSegment, entered, timerStopped, segmentActive, disposed;
    private bool advancing, segmentInputHandled;
    private string failure = "";
    private string RoundCall => call + "/" + round;
    private string CivilizationCall => RoundCall + "/civilization/" + civilization;
    internal bool WaitingForUnit => human?.WaitingForUnit == true;
    public bool NeedsInput => human?.NeedsInput == true;
    internal bool AtRoundBoundary => !disposed && !advancing && !Stopped && !segmentActive && entered
        && CompletedRounds > 0 && stage == Stage.Entry && child is null && human is null && !humanSegment;
    public bool Stopped { get; private set; }
    public long CompletedRounds { get; private set; }

    public SinglePlayerRoundHost(SessionRuntime runtime, GlobalTurn global, SinglePlayerGameplay gameplay,
        SinglePlayerCivilizationTurns upkeep, SinglePlayerUnitExecution units, GameplayRandom random,
        StartingPositions starts, MovementDispatchInputs inputs, HallOfFame hall, short accelerationSelection,
        string call, SinglePlayerRoundEffects effects, Func<HumanMovementView> view,
        Func<int, ParticipantId> recipient, Func<CityEspionageVisit, InteractionSpec> visit,
        Func<EmissaryIntelligence, InteractionSpec> intelligence, Func<CaptureCityVisit, InteractionSpec> capture,
        Func<HutCityVisit, InteractionSpec> hut, GameReportServices? reports = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(call);
        this.runtime = runtime;
        world = runtime.World;
        if (world.Globals.Multiplayer != GameMode.SinglePlayer)
        { throw new InvalidOperationException("The round scheduler requires single-player mode"); }
        this.global = global;
        this.gameplay = gameplay;
        this.upkeep = upkeep;
        this.units = units;
        notices = new(world, random, effects.CenterNotice);
        this.starts = starts;
        this.inputs = inputs;
        this.hall = hall;
        this.reports = reports;
        this.accelerationSelection = accelerationSelection;
        this.call = call;
        this.effects = effects;
        this.view = view;
        this.recipient = recipient;
        this.visit = visit;
        this.intelligence = intelligence;
        this.capture = capture;
        this.hut = hut;
        pin = runtime.PinWorld();
    }

    public SinglePlayerRoundInputState CaptureInput()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (segmentActive || child is not null || humanSegment || Stopped || stage != Stage.Human || human is null)
        { throw new InvalidOperationException("Round capture requires a settled human input segment"); }
        return new(CompletedRounds, nextCivilization, civilization, humanMoved, fallback, failure, human.CaptureInput());
    }

    /// <summary>Seeds an unused round host without repeating entry, upkeep, selection or orders.
    /// Call on the owning lane before any segment; restoration itself runs no gameplay.</summary>
    public void RestoreInput(SinglePlayerRoundInputState saved)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(saved);
        if (segmentActive || child is not null || human is not null || entered || stage != Stage.Entry)
        { throw new InvalidOperationException("Only an unused round host can restore input state"); }
        if (saved.NextCivilization is < 0 or > EntityLimits.Civilizations
            || saved.Civilization is < 0 or >= EntityLimits.Civilizations || saved.Failure is null)
        { throw new ArgumentException("Invalid single-player round input state"); }
        HumanMovementPhase.ValidateInput(saved.Human);
        string restoredCall = call + "/" + saved.CompletedRounds + (saved.Fallback
            ? "/fallback" : "/civilization/" + saved.Civilization + "/human");
        var restored = new HumanMovementPhaseHost(runtime, units.Human.RestoreInput(starts, inputs, restoredCall, saved.Human),
            view, recipient, visit, intelligence, capture, hut);
        human = restored;
        CompletedRounds = round = saved.CompletedRounds;
        nextCivilization = saved.NextCivilization;
        civilization = saved.Civilization;
        humanMoved = saved.HumanMoved;
        fallback = saved.Fallback;
        failure = saved.Failure;
        entered = true;
        stage = Stage.Human;
    }

    public bool CanCaptureEvent => !disposed && !advancing && !Stopped && segmentActive && human is null && !humanSegment
        && (stage == Stage.Scan && child is SinglePlayerTurnEntryOperation { CanCapture: true }
            || stage == Stage.StartHuman && !fallback && nextCivilization == civilization + 1 && child is HumanTurnNoticesOperation { CanCapture: true });
    internal bool OwnsEventSegment(IContinuation? value) => CanCaptureEvent && value is Segment segment && segment.BelongsTo(this);
    public SinglePlayerRoundEventState CaptureEvent()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanCaptureEvent)
        { throw new InvalidOperationException("Round capture requires a suspended turn event or human notice"); }
        return child is HumanTurnNoticesOperation notice
            ? new(CompletedRounds, civilization, failure, segmentInputHandled, null) { Notices = new(humanMoved, notice.Capture()) }
            : new(CompletedRounds, civilization, failure, segmentInputHandled, ((SinglePlayerTurnEntryOperation)child!).Capture());
    }
    public static void ValidateEventState(SinglePlayerRoundEventState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Notices is { } notices)
        {
            HumanTurnNoticesOperation.ValidateState(notices.Operation);
            if (saved.Entry is not null || notices.Operation.Notice.Owner != saved.Civilization)
            { throw new ArgumentException("Invalid round notice owner"); }
        }
        else
        { SinglePlayerTurnEntryOperation.ValidateState(saved.Entry!); }
        if (saved.CompletedRounds < 0 || saved.Civilization is < 0 or >= EntityLimits.Civilizations
            || saved.Failure is null || saved.Notices is null && saved.Entry?.Trigger is null && saved.Entry?.Global is null)
        { throw new ArgumentException("Invalid round event checkpoint"); }
    }
    /// <summary>Restores an unused host and returns its original pending segment. Construction
    /// performs no turn entry, upkeep, presentation or command publication.</summary>
    public IContinuation RestoreEvent(SinglePlayerRoundEventState saved)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (segmentActive || child is not null || human is not null || entered || stage != Stage.Entry)
        { throw new InvalidOperationException("Only an unused round host can restore an event"); }
        ValidateEventState(saved);
        if (saved.Notices is { } retained)
        {
            if (retained.Operation.Notice.Call != call + "/" + saved.CompletedRounds + "/civilization/" + saved.Civilization + "/notices")
            { throw new ArgumentException("Round notice belongs to a different invocation"); }
            child = HumanTurnNoticesOperation.Restore(notices, recipient, c => gameplay.BeginCouncil(c, recipient(c)),
                state => gameplay.RestoreCouncil(world, state), retained.Operation);
            nextCivilization = saved.Civilization + 1;
            humanMoved = retained.HumanMoved;
        }
        else
        {
            var entry = saved.Entry!;
            if (entry.Call != call + "/" + saved.CompletedRounds || entry.AccelerationSelection != accelerationSelection)
            { throw new ArgumentException("Round event belongs to a different invocation"); }
            child = SinglePlayerTurnEntryOperation.Restore(global, () => gameplay.Lifecycle.Triggers,
                hall, recipient, entry, intelligence, reports);
        }
        CompletedRounds = round = saved.CompletedRounds;
        civilization = saved.Civilization;
        failure = saved.Failure;
        entered = true;
        stage = saved.Notices is null ? Stage.Scan : Stage.StartHuman;
        return BeginSegment(saved.InputHandled);
    }

    public IContinuation BeginSegment(bool inputHandled)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Stopped)
        { throw new InvalidOperationException("The single-player loop has stopped"); }
        if (segmentActive)
        { throw new InvalidOperationException("A segment already owns the single-player loop"); }
        segmentActive = true;
        segmentInputHandled = inputHandled;
        return new Segment(this, inputHandled);
    }
    public void RequestStop()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        world.TurnLoopActive = false;
        human?.RequestStop();
    }
    private void Present(Action action)
    {
        try
        { action(); }
        catch { if (failure.Length == 0) { failure = "round_presentation_failed"; } }
    }
    private void PrepareHumanView()
    {
        world.Globals.PlayerCiv = unchecked((sbyte)civilization);
        bool refresh = world.Multiplayer.LocalHuman != civilization || world.Multiplayer.ResumeCiv != 0;
        world.Multiplayer.LocalHuman = civilization;
        int? seconds = refresh && world.Multiplayer.Saved.TurnTimeLimit != 0
            ? world.Multiplayer.Saved.TurnTimeLimit / 1000 : null;
        Present(() => effects.PrepareHumanView(new(civilization, refresh, seconds)));
    }
    private void ReportCasualties()
    {
        int local = world.Multiplayer.LocalHuman;
        var log = world.Casualties[local];
        int count = unchecked(log.Count - log.Reported);
        if (world.Multiplayer.Saved.AutoplayActive || count <= 0)
        { return; }
        log.Reported = log.Count;
        var history = new List<CasualtyRecord>();
        for (int i = 0; i < log.Count; ++i)
        { history.Add(log.At((log.First + i) % CasualtyLog.Capacity)); }
        var notice = new LocalCasualtyNotice(local, count, new(history));
        Present(() => effects.Casualties(notice));
    }
    private OperationStep Boundary(OperationContext context, bool roundComplete)
    {
        var values = new OwnedList<NamedValue>([
            new("input_required", new CommandValue.Boolean(NeedsInput)),
            new("round_complete", new CommandValue.Boolean(roundComplete)),
            new("session_stopped", new CommandValue.Boolean(Stopped))]);
        context.Publish();
        return new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, values, failure);
    }
    private OperationStep Stop(OperationContext context)
    {
        Stopped = true;
        world.TurnLoopActive = false;
        StopTimer();
        ReleasePin();
        return Boundary(context, false);
    }
    private void StopTimer()
    {
        if (!entered || timerStopped)
        { return; }
        timerStopped = true;
        Present(effects.StopTimer);
    }
    private void ReleasePin() { pin?.Dispose(); pin = null; }
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        try
        { child?.Dispose(); child = null; }
        finally { try { human?.Dispose(); human = null; StopTimer(); } finally { ReleasePin(); } }
    }

    private OperationStep Advance(OperationContext context, OperationInput input, bool inputHandled)
    {
        if (!ReferenceEquals(context.World, world) || !ReferenceEquals(context.Process, runtime.Process))
        { throw new InvalidOperationException("The round belongs to its original world and process"); }
        if (world.Globals.Multiplayer != GameMode.SinglePlayer)
        { throw new InvalidOperationException("The round scheduler requires single-player mode"); }
        // Back from V03/C07 belongs to the child. Explicit stop, revocation
        // and deadline expiry still terminate the round as before.
        if (input.Kind == OperationInputKind.Timeout || input.Kind == OperationInputKind.Cancel && (!dismissWithinRound || input.Source is null))
        { RequestStop(); }
        dismissWithinRound = false;
        while (true)
        {
            if (child is not null)
            {
                var result = child.Resume(context, input);
                if (!result.Status.Terminal())
                {
                    dismissWithinRound = result.DismissWithinRound;
                    return result;
                }
                if (result.Status == CommandStatus.Failed && failure.Length == 0)
                { failure = result.Code; }
                bool quit = child is SinglePlayerTurnEntryOperation { Quit: true } or PendingOutcomeOperation { Quit: true };
                child.Dispose();
                child = null;
                input = new();
                if (quit)
                { return Stop(context); }
                if (humanSegment)
                {
                    humanSegment = false;
                    if (human!.NeedsInput)
                    { return Boundary(context, false); }
                    human.Dispose();
                    human = null;
                    if (!fallback)
                    { humanMoved = true; }
                    stage = fallback ? Stage.AfterFallback : Stage.AfterMovement;
                }
            }
            switch (stage)
            {
                case Stage.Entry:
                    failure = "";
                    if (!entered)
                    { entered = true; Present(effects.Enter); }
                    humanMoved = false;
                    fallback = false;
                    nextCivilization = 0;
                    child = new SinglePlayerTurnEntryOperation(global, () => gameplay.Lifecycle.Triggers,
                        hall, recipient, accelerationSelection, RoundCall, intelligence, reports);
                    stage = Stage.Scan;
                    break;
                case Stage.Scan:
                    while (nextCivilization < EntityLimits.Civilizations && world.TurnLoopActive)
                    {
                        civilization = nextCivilization++;
                        if (civilization < world.Multiplayer.ResumeCiv || !world.Globals.CivsAlive.Contains(civilization))
                        { continue; }
                        world.Globals.TurnCiv = unchecked((sbyte)civilization);
                        if (world.Globals.HumanPlayers.Contains(civilization))
                        { PrepareHumanView(); }
                        Present(() => effects.CivilizationIndicator(civilization));
                        stage = Stage.Movement;
                        if (world.Multiplayer.ResumeCiv == 0 || world.Multiplayer.ResumeEvent != 0)
                        {
                            if (world.Multiplayer.ResumeCiv != 0)
                            { Present(effects.RefreshResumedViews); }
                            ReportCasualties();
                            child = upkeep.Begin(civilization, recipient, intelligence, CivilizationCall + "/upkeep");
                        }
                        break;
                    }
                    if (stage != Stage.Scan)
                    { break; }
                    if (!humanMoved)
                    {
                        fallback = true;
                        world.Globals.TurnCiv = unchecked((sbyte)world.Multiplayer.LocalHuman);
                        stage = Stage.StartHuman;
                    }
                    else
                    { stage = Stage.Boundary; }
                    break;
                case Stage.Movement:
                    // Human ownership is live after upkeep. There is deliberately no alive recheck.
                    if (world.Globals.HumanPlayers.Contains(civilization))
                    {
                        child = new HumanTurnNoticesOperation(notices.Begin(world.Multiplayer.LocalHuman,
                            CivilizationCall + "/notices"), recipient, c => gameplay.BeginCouncil(c, recipient(c)));
                        stage = Stage.StartHuman;
                    }
                    else
                    {
                        child = new AiUnitPassOperation(units.Ai.Begin(starts, inputs, CivilizationCall + "/ai"),
                            recipient, visit, intelligence, capture, hut);
                        stage = Stage.AfterMovement;
                    }
                    break;
                case Stage.StartHuman:
                    human = new(runtime, units.Human.Begin(starts, inputs,
                        fallback ? RoundCall + "/fallback" : CivilizationCall + "/human"), view,
                        recipient, visit, intelligence, capture, hut);
                    stage = Stage.Human;
                    break;
                case Stage.Human:
                    child = human!.BeginSegment(inputHandled);
                    humanSegment = true;
                    break;
                case Stage.AfterMovement:
                    world.Multiplayer.ResumeCiv = world.Multiplayer.Saved.ResumeCiv = 0;
                    world.Multiplayer.ResumeEvent = world.Multiplayer.Saved.ResumeEvent = 0;
                    world.Globals.TransientFlags.EndOfTurn = false;
                    if (!world.TurnLoopActive)
                    { return Stop(context); }
                    stage = Stage.Scan;
                    if (world.PendingEndReason != EndReason.None)
                    { child = new PendingOutcomeOperation(hall, reports); }
                    break;
                case Stage.AfterFallback:
                    stage = Stage.Boundary;
                    if (world.PendingEndReason != EndReason.None)
                    { child = new PendingOutcomeOperation(hall, reports); }
                    break;
                case Stage.Boundary:
                    for (int c = 0; c < EntityLimits.Civilizations; ++c)
                    { if (!world.Globals.CivsAlive.Contains(c)) { world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(c, false); } }
                    if (!world.TurnLoopActive)
                    { return Stop(context); }
                    ++CompletedRounds;
                    ++round;
                    stage = Stage.Entry;
                    return Boundary(context, true);
                default:
                    throw new InvalidOperationException("Unknown round stage");
            }
            input = new();
        }
    }

    private sealed class Segment(SinglePlayerRoundHost owner, bool inputHandled) : IContinuation
    {
        internal bool BelongsTo(SinglePlayerRoundHost candidate) => ReferenceEquals(owner, candidate) && !disposed && completed is null;
        private OperationStep? completed;
        private bool disposed;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed || owner.disposed, this);
            if (completed is not null)
            { return completed; }
            try
            {
                owner.advancing = true;
                var result = owner.Advance(context, input, inputHandled);
                if (result.Status.Terminal())
                { completed = result; }
                return result;
            }
            catch { owner.Dispose(); context.Publish(); throw; }
            finally { owner.advancing = false; }
        }
        public void Dispose()
        {
            if (disposed)
            { return; }
            disposed = true;
            owner.segmentActive = false;
            if (completed is null)
            { owner.Dispose(); }
        }
    }
}
