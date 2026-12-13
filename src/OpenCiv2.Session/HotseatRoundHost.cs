using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>One host-owned transition. Replies must carry the current object;
/// an earlier prompt or civilization boundary cannot advance a later handoff.</summary>
public sealed record HotseatRoundHandoff(int Civilization, bool Human, bool ReadyForReply, HotseatHandoffDecision? Decision);

/// <summary>ConcealAndRevoke is a required authority barrier, not cosmetic drawing.
/// ApplyHandoff applies the view intent and may disclose/bind only after accepted
/// password checking in an active loop. Neither callback may enqueue player work.
/// Common.StopTimer is final cleanup (notify 0); StopHumanTimer is the selected
/// timed-movement tail (notify 1), independent of a later mode/limit change.</summary>
public sealed record HotseatRoundEffects(SinglePlayerRoundEffects Common, Action ConcealAndRevoke,
    Action<HotseatHandoffResult> ApplyHandoff, Action StartHumanTimer, Action StopHumanTimer, Action ResetTurnPrompt);

/// <summary>N04 scheduler locals at a settled F04 human-input yield. The world, RNGs,
/// participant authority, private presentation and native timer deadline are separate state.</summary>
public sealed record HotseatRoundInputState(long CompletedRounds, int NextCivilization, int Civilization,
    byte? SavedActor, bool HumanMoved, bool Fallback, bool TimedHuman, string Failure, HumanMovementInputState Human);

/// <summary>A retained N04 turn-entry event or notice before human movement.
/// Host command authority, addressed interaction and queued input belong to the enclosing owner.</summary>
public sealed record HotseatRoundEventState(long CompletedRounds, int Civilization, byte? SavedActor,
    string Failure, bool InputHandled, HotseatTurnEntryState? Entry)
{
    public HumanTurnRoundNoticeState? Notices { get; init; }
}

/// <summary>N04 §4 over the actual global, upkeep, start-notice and movement services.
/// A segment ends before each hotseat handoff so the trusted host can revoke the
/// outgoing command owner without cancelling its continuation. Handoff prompts
/// run through ResumeHandoff outside command segments; they are not player commands.
/// Setup, frontend bindings, native checkpoints and HOT serialization are outer owners.</summary>
public sealed partial class HotseatRoundHost : IDisposable
{
    public static OwnedList<ValueSchema> ResultSchema { get; } = new([
        new("input_required", ValueKind.Boolean), new("handoff_required", ValueKind.Boolean),
        new("round_complete", ValueKind.Boolean), new("session_stopped", ValueKind.Boolean)]);
    private enum Stage { Entry, Scan, Upkeep, Movement, StartHuman, Human, AfterAi, AfterMovement, AfterFallback, Boundary }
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
    private readonly Func<IContinuation, IContinuation>? scope;
    private readonly string call;
    private readonly HotseatRoundEffects effects;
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
    private HotseatHandoff.Operation? handoff;
    private Stage stage;
    private int nextCivilization, civilization;
    private byte? savedActor;
    private bool entered, disposed, segmentActive, handoffActive, humanSegment, timedHuman, timerStopped, fallback, humanMoved;
    private bool advancing, segmentInputHandled;
    private string failure = "";
    private string RoundCall => call + "/" + CompletedRounds;
    private string CivilizationCall => RoundCall + "/civilization/" + civilization;
    public HotseatRoundHandoff? PendingHandoff { get; private set; }
    public bool NeedsInput => human?.NeedsInput == true;
    public bool Stopped { get; private set; }
    public long CompletedRounds { get; private set; }

    public HotseatRoundHost(SessionRuntime runtime, GlobalTurn global, SinglePlayerGameplay gameplay,
        SinglePlayerCivilizationTurns upkeep, SinglePlayerUnitExecution units, GameplayRandom random,
        StartingPositions starts, MovementDispatchInputs inputs, HallOfFame hall, string call,
        HotseatRoundEffects effects, Func<HumanMovementView> view, Func<int, ParticipantId> recipient,
        Func<CityEspionageVisit, InteractionSpec> visit, Func<EmissaryIntelligence, InteractionSpec> intelligence,
        Func<CaptureCityVisit, InteractionSpec> capture, Func<HutCityVisit, InteractionSpec> hut,
        GameReportServices? reports = null, byte? incomingSavedActor = null,
        Func<IContinuation, IContinuation>? scope = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(call);
        this.runtime = runtime;
        world = runtime.World;
        if (world.Globals.Multiplayer != GameMode.Hotseat)
        { throw new InvalidOperationException("Hotseat round admission requires hotseat mode"); }
        this.global = global;
        this.gameplay = gameplay;
        this.upkeep = upkeep;
        this.units = units;
        this.starts = starts;
        this.inputs = inputs;
        this.hall = hall;
        this.call = call;
        this.effects = effects;
        this.view = view;
        this.recipient = recipient;
        this.visit = visit;
        this.intelligence = intelligence;
        this.capture = capture;
        this.hut = hut;
        this.reports = reports;
        this.scope = scope;
        notices = new(world, random, effects.Common.CenterNotice);
        savedActor = incomingSavedActor;
        pin = runtime.PinWorld();
    }

    public IContinuation BeginSegment(bool inputHandled)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Stopped || segmentActive || PendingHandoff is not null)
        { throw new InvalidOperationException("Finish the current hotseat boundary before beginning a segment"); }
        segmentActive = true;
        segmentInputHandled = inputHandled;
        return new Segment(this, inputHandled);
    }

    public bool CanCaptureEvent => !disposed && !advancing && !Stopped && entered && segmentActive
        && !handoffActive && PendingHandoff is null && handoff is null && human is null && !humanSegment && !fallback && !timedHuman && !timerStopped
        && (stage == Stage.Scan && !humanMoved && child is HotseatTurnEntryOperation { CanCaptureEvent: true }
            || stage == Stage.StartHuman && nextCivilization == civilization + 1 && child is HumanTurnNoticesOperation { CanCapture: true });

    internal bool OwnsEventSegment(IContinuation? value) => CanCaptureEvent && value is Segment segment && segment.BelongsTo(this);

    public HotseatRoundEventState CaptureEvent()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanCaptureEvent)
        { throw new InvalidOperationException("Hotseat round capture requires a suspended turn event or human notice"); }
        return child is HumanTurnNoticesOperation notice
            ? new(CompletedRounds, civilization, savedActor, failure, segmentInputHandled, null) { Notices = new(humanMoved, notice.Capture()) }
            : new(CompletedRounds, civilization, savedActor, failure, segmentInputHandled, ((HotseatTurnEntryOperation)child!).Capture());
    }

    public static void ValidateEventState(HotseatRoundEventState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Notices is { } notices)
        {
            HumanTurnNoticesOperation.ValidateState(notices.Operation);
            if (saved.Entry is not null || notices.Operation.Notice.Owner != saved.Civilization)
            { throw new ArgumentException("Invalid hotseat round notice owner"); }
        }
        else
        { HotseatTurnEntryOperation.ValidateState(saved.Entry!); }
        if (saved.CompletedRounds < 0 || saved.Civilization is < 0 or >= EntityLimits.Civilizations
            || saved.Failure is null || saved.Notices is null && saved.Entry?.Trigger is null)
        { throw new ArgumentException("Invalid hotseat round event checkpoint"); }
    }

    /// <summary>Restore an unused scheduler and its pending segment without advancing
    /// entry, upkeep, handoff, timers or private presentation.</summary>
    public IContinuation RestoreEvent(HotseatRoundEventState saved)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (segmentActive || child is not null || human is not null || entered || stage != Stage.Entry)
        { throw new InvalidOperationException("Only an unused hotseat round host can restore an event"); }
        ValidateEventState(saved);
        if (saved.Notices is { } retained)
        {
            if (retained.Operation.Notice.Call != call + "/" + saved.CompletedRounds + "/civilization/" + saved.Civilization + "/notices")
            { throw new ArgumentException("Hotseat notice belongs to a different invocation"); }
            child = HumanTurnNoticesOperation.Restore(notices, recipient, c => gameplay.BeginCouncil(c, recipient(c)),
                state => gameplay.RestoreCouncil(world, state), retained.Operation);
            nextCivilization = saved.Civilization + 1;
            humanMoved = retained.HumanMoved;
        }
        else
        {
            var entry = saved.Entry!;
            if (entry.Call != call + "/" + saved.CompletedRounds)
            { throw new ArgumentException("Hotseat round event belongs to a different invocation"); }
            child = HotseatTurnEntryOperation.Restore(global, () => gameplay.Lifecycle.Triggers,
                hall, recipient, entry, intelligence, reports);
        }
        CompletedRounds = saved.CompletedRounds;
        civilization = saved.Civilization;
        savedActor = saved.SavedActor;
        failure = saved.Failure;
        entered = true;
        stage = saved.Notices is null ? Stage.Scan : Stage.StartHuman;
        return BeginSegment(saved.InputHandled);
    }

    internal IContinuation RestoreOwnedEvent(HotseatRoundEventState saved)
    {
        var segment = RestoreEvent(saved);
        try
        { return scope is null ? segment : scope(segment) ?? throw new InvalidOperationException("Missing round scope"); }
        catch { segment.Dispose(); throw; }
    }

    public HotseatRoundInputState CaptureInput()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!entered || segmentActive || handoffActive || PendingHandoff is not null || handoff is not null
            || child is not null || humanSegment || Stopped || timerStopped || stage != Stage.Human || human is null)
        { throw new InvalidOperationException("Hotseat round capture requires a settled human input segment"); }
        return new(CompletedRounds, nextCivilization, civilization, savedActor, humanMoved, fallback, timedHuman, failure, human.CaptureInput());
    }

    internal static void ValidateInput(HotseatRoundInputState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.CompletedRounds < 0 || saved.NextCivilization is < 0 or > EntityLimits.Civilizations
            || saved.Civilization is < 0 or >= EntityLimits.Civilizations || saved.Failure is null)
        { throw new ArgumentException("Invalid hotseat round input state"); }
        HumanMovementPhase.ValidateInput(saved.Human);
    }

    /// <summary>Restores an unused scheduler without entry, upkeep, handoff or timer callbacks.
    /// The enclosing native owner must authenticate the saved seat before exposing its view.</summary>
    public void RestoreInput(HotseatRoundInputState saved)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (segmentActive || child is not null || human is not null || entered || stage != Stage.Entry)
        { throw new InvalidOperationException("Only an unused hotseat round host can restore input state"); }
        ValidateInput(saved);
        string restoredCall = call + "/" + saved.CompletedRounds + (saved.Fallback
            ? "/fallback" : "/civilization/" + saved.Civilization + "/human");
        human = new(runtime, units.Human.RestoreInput(starts, inputs, restoredCall, saved.Human),
            view, recipient, visit, intelligence, capture, hut);
        CompletedRounds = saved.CompletedRounds;
        nextCivilization = saved.NextCivilization;
        civilization = saved.Civilization;
        savedActor = saved.SavedActor;
        humanMoved = saved.HumanMoved;
        fallback = saved.Fallback;
        timedHuman = saved.TimedHuman;
        failure = saved.Failure;
        entered = true;
        stage = Stage.Human;
    }

    internal IContinuation BeginOwnedSegment(bool inputHandled)
    {
        var segment = BeginSegment(inputHandled);
        try
        { return scope is null ? segment : scope(segment) ?? throw new InvalidOperationException("Missing round scope"); }
        catch { segment.Dispose(); throw; }
    }

    /// <summary>Queues a round segment on the session lane without binding or impersonating
    /// a player. The host names the seat for unaddressed local notices; mechanic-specific
    /// recipients retain priority. No player can observe the round's effects or result.
    /// The trusted owner pumps SessionRuntime.AdvanceOne and handles handoffs between segments.</summary>
    public CommandUpdate SubmitSegment(ParticipantId noticeRecipient, bool inputHandled = false) =>
        runtime.SubmitHotseatRound(this, noticeRecipient, inputHandled);

    /// <summary>Trusted owner view of this host's segment, including its private effects.
    /// This API is not exposed through a player or scenario client.</summary>
    public CommandUpdate? SegmentResult(CommandId command) => runtime.HotseatRoundResult(this, command);

    public HotseatRoundHandoff? ResumeHandoff(HotseatRoundHandoff expected, HotseatHandoffReply? reply = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (Stopped || segmentActive || handoffActive || PendingHandoff is null || !ReferenceEquals(expected, PendingHandoff))
        { throw new InvalidOperationException("Handoff reply does not belong to the settled current boundary"); }
        if (!expected.ReadyForReply && reply is not null)
        { throw new ArgumentException("Conceal the outgoing seat before answering a handoff"); }
        if (expected.Decision?.Phase == HotseatHandoffPhase.Password && reply is { Accepted: true }
            && (reply.Password is null || reply.Password.Length > 31))
        { throw new ArgumentException("Password reply requires at most 31 UTF-16 code units"); }
        if (expected.ReadyForReply && reply is null)
        { return expected; }
        try
        {
            handoffActive = true;
            if (!expected.ReadyForReply)
            {
                effects.ConcealAndRevoke(); // Required; never swallow an authority/concealment failure.
                if (expected.Human)
                {
                    handoff = new HotseatHandoff(world, () => view().Cursor).Begin(civilization);
                    return PendingHandoff = expected with { ReadyForReply = true, Decision = handoff.Resume() };
                }
                return PendingHandoff = expected with { ReadyForReply = true };
            }
            if (handoff is not null)
            {
                var next = handoff.Resume(reply);
                if (next is not null)
                { return PendingHandoff = expected with { Decision = next }; }
                effects.ApplyHandoff(handoff.Result!);
                handoff.Dispose();
                handoff = null;
            }
            // The AI notice is informational: either acceptance or dismissal continues.
            PendingHandoff = null;
            return null;
        }
        catch { Dispose(); throw; }
        finally { handoffActive = false; if (runtime.Active) { runtime.Publish(); } }
    }

    public void RequestStop()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        world.TurnLoopActive = false;
        human?.RequestStop();
    }
    private void Present(Action action)
    { try { action(); } catch { if (failure.Length == 0) { failure = "round_presentation_failed"; } } }
    private void StopHumanTimer()
    { if (timedHuman) { timedHuman = false; Present(effects.StopHumanTimer); } }
    private void CleanupTimer()
    { if (entered && !timerStopped) { timerStopped = true; Present(effects.Common.StopTimer); } }
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        try
        { child?.Dispose(); child = null; }
        finally
        {
            try
            { human?.Dispose(); human = null; handoff?.Dispose(); handoff = null; StopHumanTimer(); CleanupTimer(); }
            finally { PendingHandoff = null; pin?.Dispose(); pin = null; }
        }
    }
    private OperationStep Boundary(OperationContext context, bool roundComplete)
    {
        context.Publish();
        return new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, new([
            new("input_required", new CommandValue.Boolean(NeedsInput)),
            new("handoff_required", new CommandValue.Boolean(PendingHandoff is not null)),
            new("round_complete", new CommandValue.Boolean(roundComplete)),
            new("session_stopped", new CommandValue.Boolean(Stopped))]), failure);
    }
    private OperationStep Stop(OperationContext context)
    {
        Stopped = true;
        world.TurnLoopActive = false;
        StopHumanTimer();
        CleanupTimer();
        pin?.Dispose();
        pin = null;
        return Boundary(context, false);
    }
    private void PrepareSinglePlayerView()
    {
        world.Globals.PlayerCiv = (sbyte)civilization;
        bool refresh = world.Multiplayer.LocalHuman != civilization || world.Multiplayer.ResumeCiv != 0;
        world.Multiplayer.LocalHuman = civilization;
        int? seconds = refresh && world.Multiplayer.Saved.TurnTimeLimit != 0 ? world.Multiplayer.Saved.TurnTimeLimit / 1000 : null;
        Present(() => effects.Common.PrepareHumanView(new(civilization, refresh, seconds)));
    }
    private void ReportCasualties()
    {
        int local = world.Multiplayer.LocalHuman;
        // N04 excludes the sentinel's unsafe notification/write. Omit that operation
        // entirely; do not create a ninth log or mutate civilization 7 via aliasing.
        if (local == -1)
        { return; }
        if (local is < 0 or >= EntityLimits.Civilizations)
        { throw new InvalidOperationException("Local casualty report has no civilization"); }
        var log = world.Casualties[local];
        int count = unchecked(log.Count - log.Reported);
        if (world.Multiplayer.Saved.AutoplayActive || count <= 0)
        { return; }
        log.Reported = log.Count;
        var records = new List<CasualtyRecord>();
        for (int i = 0; i < log.Count; ++i)
        { records.Add(log.At((log.First + i) % CasualtyLog.Capacity)); }
        Present(() => effects.Common.Casualties(new(local, count, new(records))));
    }
    private OperationStep Advance(OperationContext context, OperationInput input, bool inputHandled)
    {
        if (!ReferenceEquals(context.World, world) || !ReferenceEquals(context.Process, runtime.Process))
        { throw new InvalidOperationException("Hotseat round belongs to its original world and process"); }
        if (world.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat))
        { throw new InvalidOperationException("Hotseat round requires a supported local mode"); }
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
                bool quit = child is HotseatTurnEntryOperation { Quit: true } or HotseatOutcomeOperation { Quit: true }
                    or SinglePlayerTurnEntryOperation { Quit: true };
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
                    StopHumanTimer();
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
                    {
                        entered = true;
                        Present(effects.Common.Enter);
                        if (world.Globals.Multiplayer == GameMode.Hotseat)
                        { world.Multiplayer.HotseatParticipants = world.Globals.HumanPlayers; }
                    }
                    humanMoved = fallback = false;
                    nextCivilization = 0;
                    child = world.Globals.Multiplayer == GameMode.Hotseat
                        ? new HotseatTurnEntryOperation(global, () => gameplay.Lifecycle.Triggers, hall, recipient, RoundCall, intelligence, reports)
                        : new SinglePlayerTurnEntryOperation(global, () => gameplay.Lifecycle.Triggers, hall, recipient, -1, RoundCall, intelligence, reports);
                    stage = Stage.Scan;
                    break;
                case Stage.Scan:
                    while (nextCivilization < EntityLimits.Civilizations && world.TurnLoopActive)
                    {
                        civilization = nextCivilization++;
                        if (unchecked((uint)world.Multiplayer.ResumeCiv) > civilization || !world.Globals.CivsAlive.Contains(civilization))
                        { continue; }
                        world.Globals.TurnCiv = (sbyte)civilization;
                        stage = Stage.Upkeep;
                        if (world.Globals.Multiplayer == GameMode.Hotseat)
                        {
                            world.Multiplayer.HotseatParticipants = world.Globals.HumanPlayers;
                            world.Multiplayer.NetworkTurnCiv = civilization;
                            PendingHandoff = new(civilization, world.Globals.HumanPlayers.Contains(civilization), false, null);
                            return Boundary(context, false);
                        }
                        if (world.Globals.HumanPlayers.Contains(civilization))
                        { PrepareSinglePlayerView(); }
                        break;
                    }
                    if (stage != Stage.Scan)
                    { break; }
                    if (!humanMoved && world.Globals.Multiplayer == GameMode.SinglePlayer)
                    {
                        fallback = true;
                        world.Globals.TurnCiv = unchecked((sbyte)world.Multiplayer.LocalHuman);
                        stage = Stage.StartHuman;
                    }
                    else
                    { stage = Stage.Boundary; }
                    break;
                case Stage.Upkeep:
                    Present(() => effects.Common.CivilizationIndicator(civilization));
                    if (world.Globals.Multiplayer == GameMode.Hotseat && !world.Globals.HumanPlayers.Contains(civilization))
                    {
                        world.Globals.HumanPlayers = default;
                        savedActor = unchecked((byte)world.Multiplayer.LocalHuman);
                        world.Multiplayer.LocalHuman = -1;
                    }
                    stage = Stage.Movement;
                    if (world.Multiplayer.ResumeCiv == 0 || world.Multiplayer.ResumeEvent != 0)
                    {
                        if (world.Multiplayer.ResumeCiv != 0)
                        { Present(effects.Common.RefreshResumedViews); }
                        ReportCasualties();
                        child = upkeep.Begin(civilization, recipient, intelligence, CivilizationCall + "/upkeep");
                    }
                    break;
                case Stage.Movement:
                    if (world.Globals.HumanPlayers.Contains(civilization))
                    {
                        if (world.Globals.Multiplayer == GameMode.Hotseat)
                        { world.Globals.HumanPlayers = CivilizationSet.Only(civilization); }
                        child = new HumanTurnNoticesOperation(notices.Begin(world.Multiplayer.LocalHuman, CivilizationCall + "/notices"), recipient, c => gameplay.BeginCouncil(c, recipient(c)));
                        stage = Stage.StartHuman;
                    }
                    else
                    {
                        child = new AiUnitPassOperation(units.Ai.Begin(starts, inputs, CivilizationCall + "/ai"), recipient, visit, intelligence, capture, hut);
                        stage = Stage.AfterAi;
                    }
                    break;
                case Stage.StartHuman:
                    if (world.Globals.Multiplayer == GameMode.Hotseat && world.Multiplayer.Saved.TurnTimeLimit != 0)
                    { timedHuman = true; Present(effects.StartHumanTimer); }
                    human = new(runtime, units.Human.Begin(starts, inputs, fallback ? RoundCall + "/fallback" : CivilizationCall + "/human"),
                        view, recipient, visit, intelligence, capture, hut);
                    stage = Stage.Human;
                    break;
                case Stage.Human:
                    child = human!.BeginSegment(inputHandled);
                    humanSegment = true;
                    break;
                case Stage.AfterAi:
                    if (world.Globals.Multiplayer == GameMode.Hotseat)
                    {
                        Present(effects.ResetTurnPrompt);
                        world.Multiplayer.LocalHuman = savedActor ?? throw new InvalidOperationException("AI actor restoration has no established saved byte");
                    }
                    stage = Stage.AfterMovement;
                    break;
                case Stage.AfterMovement:
                    if (world.Globals.Multiplayer == GameMode.Hotseat)
                    { world.Globals.HumanPlayers = world.Multiplayer.HotseatParticipants; }
                    world.Multiplayer.ResumeCiv = world.Multiplayer.Saved.ResumeCiv = 0;
                    world.Multiplayer.ResumeEvent = world.Multiplayer.Saved.ResumeEvent = 0;
                    world.Globals.TransientFlags.EndOfTurn = false;
                    if (!world.TurnLoopActive)
                    { return Stop(context); }
                    stage = Stage.Scan;
                    if (world.PendingEndReason != EndReason.None)
                    { child = new HotseatOutcomeOperation(hall, reports); }
                    break;
                case Stage.AfterFallback:
                    stage = Stage.Boundary;
                    if (world.PendingEndReason != EndReason.None)
                    { child = new HotseatOutcomeOperation(hall, reports); }
                    break;
                case Stage.Boundary:
                    for (int c = 0; c < EntityLimits.Civilizations; ++c)
                    { if (!world.Globals.CivsAlive.Contains(c)) { world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(c, false); } }
                    if (!world.TurnLoopActive)
                    { return Stop(context); }
                    ++CompletedRounds;
                    stage = Stage.Entry;
                    return Boundary(context, true);
                default:
                    throw new InvalidOperationException("Unknown hotseat round phase");
            }
            input = new();
        }
    }
    private sealed class Segment(HotseatRoundHost owner, bool inputHandled) : IContinuation
    {
        internal bool BelongsTo(HotseatRoundHost candidate) => ReferenceEquals(owner, candidate) && !disposed && completed is null;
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
