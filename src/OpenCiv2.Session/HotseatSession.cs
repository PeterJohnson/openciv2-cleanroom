using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>Shared gameplay commands under N04's round and authenticated-seat ownership.
/// The outer owner supplies a configured inactive hotseat world, participant bindings,
/// concealed presentation and persistence. Player turn commands request an owner step;
/// only SubmitRound runs the scheduler, without borrowing player authority.</summary>
public sealed partial class HotseatSession : LocalGameplaySession
{
    private readonly HotseatRoundHost rounds;
    private int? admittedCivilization;
    private bool advanceRequested = true;
    private Func<SinglePlayerGameplay, IContinuation>? initialize;
    private readonly IPreferenceWriter preferences;
    private readonly Action? initialized;
    private readonly bool initializeOnly;
    public override bool Initialized => initialize is null;
    internal bool TimerChangeActive { get; set; }
    internal bool PasswordChangeActive { get; set; }
    protected override bool HasInputBoundary => !advanceRequested && rounds.NeedsInput && runtime.World.PlayerPhaseActive;
    public override bool Stopped => disposed || failed || rounds.Stopped;
    public override long CompletedRounds => rounds.CompletedRounds;
    public HotseatRoundHandoff? PendingHandoff => rounds.PendingHandoff;
    internal bool RoundRequested => advanceRequested || inputHandled || rounds.NeedsInput && !runtime.World.PlayerPhaseActive;
    internal HotseatRoundHost RoundHost => rounds;

    public HotseatSession(SessionRuntime runtime, GameplayRandom random, PresentationRandom presentationRandom,
        SinglePlayerGameplayContent content, MovementDispatchInputs inputs, IBarbarianRansomText ransomText,
        Func<Func<OperationContext>, SinglePlayerSessionPresentation> present,
        Func<SinglePlayerRoundEffects, HotseatRoundEffects> hotseatEffects,
        Func<int, ParticipantId> recipient, IPreferenceWriter preferences, RateDecisionPreferences rateChoices,
        HallOfFame hall, string call, byte? incomingSavedActor = null,
        Func<SinglePlayerGameplay, IContinuation>? initialize = null, Action? initialized = null, bool initializeOnly = false,
        HotseatInputState? restoredInput = null, HotseatSessionEventState? restoredEvent = null)
        : base(RequireInputWorld(runtime, restoredInput, initialize is not null || initializeOnly, restoredEvent), random, content, inputs, ransomText, present,
            recipient, preferences, rateChoices, hall, call)
    {
        this.initialize = initialize;
        this.preferences = preferences;
        this.initialized = initialized;
        this.initializeOnly = initializeOnly;
        if (initializeOnly && initialize is null)
        { throw new ArgumentException("Load-only composition requires an initialization operation", nameof(initialize)); }
        var effects = hotseatEffects(presentation.Rounds);
        RegisterTurnCommand(Advance, false);
        RegisterTurnCommand(EndTurn, true);
        RegisterDepartureCommand(Quit, false, hall, recipient, call);
        RegisterDepartureCommand(Retire, true, hall, recipient, call);
        runtime.BeginClientSession(random, presentationRandom);
        if (restoredInput is null && restoredEvent is null)
        {
            runtime.World.TurnLoopActive = true;
            if (initialize is null)
            { BeginSession(); }
        }
        rounds = new(runtime, Global, Gameplay, Civilization, Units, random, content.Starts, inputs, hall,
            call + "/round", effects with
            {
                ConcealAndRevoke = () => { admittedCivilization = null; effects.ConcealAndRevoke(); },
                ApplyHandoff = result =>
                {
                    effects.ApplyHandoff(result);
                    admittedCivilization = result.PasswordAccepted && runtime.World.TurnLoopActive ? result.Civilization : null;
                }
            }, presentation.View, recipient, presentation.Visit, presentation.Intelligence, presentation.Capture,
            presentation.Hut, Reports, incomingSavedActor, child => new Scoped(this,
                _ => null, _ => throw new InvalidOperationException("The round segment is already owned"), false,
                new RoundStep(this, child)));
        if (restoredInput is not null)
        {
            rounds.RestoreInput(restoredInput.Round);
            inputHandled = restoredInput.InputHandled;
            advanceRequested = restoredInput.AdvanceRequested;
            admittedCivilization = restoredInput.AdmittedCivilization;
        }
        runtime.AttachLocalGameplay(this);
    }

    // N01 §13, after setup/load completion and before N04's normal turn binding.
    // Sharing explored tiles does not reveal occupants, city sizes or remembered improvements.
    private void BeginSession()
    {
        var world = runtime.World;
        DoubleMovement.Apply(world.Globals.Multiplayer, world.Multiplayer.Saved.DoubleMovement,
            runtime.Process.Rules, static _ => { }); // Normal turn input uses the completed rule table.
        if (world.Multiplayer.ResumeCiv == 0 && world.Globals.Turn == 0
            && (world.Multiplayer.Saved.ShowHumanStarts != 0 || world.Globals.Difficulty == Difficulty.Chieftain))
        {
            for (int index = 0; index < world.Map.Geometry.Area; ++index)
            {
                if (world.Map.Tiles[index].RevealedTo.Intersects(world.Globals.HumanPlayers))
                {
                    world.Map.Mutate(new TileChange.Revelation(world.Map.Geometry.Coordinates(index),
                        world.Globals.HumanPlayers), synchronize: true,
                        controls: new((int)world.Globals.Multiplayer, false, false, false));
                }
            }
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
        runtime.Publish();
    }

    protected override string? OwnerAdmission(CommandActor actor) => base.OwnerAdmission(actor)
        ?? (TimerChangeActive ? "timer_change_pending" : null)
        ?? (PasswordChangeActive ? "password_change_pending" : null)
        ?? (admittedCivilization != actor.Civilization.Value || PendingHandoff is not null ? "hotseat_handoff_required" : null);
    internal override bool CanAdvance(CommandActor actor) => CanAct(actor);

    /// <summary>Continue the engine after setup, an authenticated handoff, or player input.
    /// The notice seat must be the participant entitled to otherwise unaddressed reports.
    /// Accepted player work and replies must finish first.</summary>
    public CommandUpdate SubmitRound(ParticipantId noticeRecipient)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (failed)
        { throw new InvalidOperationException("A failed hotseat session cannot continue"); }
        if (initialize is { } load)
        {
            return runtime.SubmitHotseatLoad(rounds, noticeRecipient, () => new Scoped(this,
                _ => null, _ => new Initialization(this, load(Gameplay)), false));
        }
        if (initializeOnly)
        { throw new InvalidOperationException("Rebuild the selected scenario roster before starting rounds"); }
        // N03 expiry clears movement without applying the End Turn unit-order effects.
        // Consume the retained input boundary after any admitted command finishes.
        var result = rounds.SubmitSegment(noticeRecipient, inputHandled || !runtime.World.PlayerPhaseActive);
        inputHandled = false;
        advanceRequested = true;
        return result;
    }
    public CommandUpdate? RoundResult(CommandId command) => rounds.SegmentResult(command);
    public HotseatRoundHandoff? ResumeHandoff(HotseatRoundHandoff expected, HotseatHandoffReply? reply = null) =>
        rounds.ResumeHandoff(expected, reply);

    private void RegisterDepartureCommand(string name, bool retire, HallOfFame hall,
        Func<int, ParticipantId> recipient, string call) => runtime.RegisterCommand(new(
        new(1, name, retire ? "Retire this player after reviewing the game reports." : "Leave this hotseat game after confirmation.",
            AccessClass.Player, new([]), new([])),
        (actor, _, _) => new(PlayerAdmission(actor)), _ => new Scoped(this,
            context => PlayerAdmission(context.Actor), context => new DepartureStep(this,
                new HotseatDepartureOperation(retire, hall, Gameplay.Lifecycle.Civilizations, recipient,
                    FormattableString.Invariant($"{call}/departure/{context.Correlation.Command.Value}"), Reports, presentation.Intelligence)), true)));

    private sealed class DepartureStep(HotseatSession owner, IContinuation child) : IContinuation
    {
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            var result = child.Resume(context, input);
            if (result.Status.Terminal() && !context.World.PlayerPhaseActive)
            { owner.advanceRequested = true; }
            return result;
        }
        public void Dispose() => child.Dispose();
    }

    private void RegisterTurnCommand(string name, bool endTurn) => runtime.RegisterCommand(new(
        new(1, name, endTurn ? "End this human phase and request the next host round step." : "Request the next host round step.",
            AccessClass.Player, new([]), SinglePlayerRoundHost.ResultSchema),
        (actor, _, _) => new(PlayerAdmission(actor)), _ => new Scoped(this,
            context => PlayerAdmission(context.Actor), context => Immediate(() =>
            {
                if (endTurn)
                {
                    UnitPlayerOrders.EndPlayerTurn(context.World, context.Process.Rules.Definitions);
                    context.World.PlayerPhaseActive = false;
                    inputHandled = true;
                }
                advanceRequested = true;
                context.Publish();
                return new(Result: new([
                    new("input_required", new CommandValue.Boolean(false)),
                    new("round_complete", new CommandValue.Boolean(false)),
                    new("session_stopped", new CommandValue.Boolean(Stopped))]));
            }), false)));

    public override void RequestStop()
    { ObjectDisposedException.ThrowIf(disposed, this); if (!failed) { rounds.RequestStop(); } }
    protected override void DisposeRounds() => rounds.Dispose();

    private sealed class Initialization(HotseatSession owner, IContinuation child) : IContinuation
    {
        private bool completed;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            var result = input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout
                ? new OperationStep(CommandStatus.Cancelled, Code: "load_cancelled") : child.Resume(context, input);
            if (!result.Status.Terminal())
            { return result; }
            if (result.Status == CommandStatus.Completed && !owner.initializeOnly && context.World.Globals.Multiplayer != GameMode.Hotseat)
            { result = new(CommandStatus.Failed, Code: "hotseat_load_mode"); }
            if (result.Status == CommandStatus.Completed)
            {
                if (!owner.initializeOnly)
                {
                    _ = owner.preferences.Write(PreferenceFiles.Capture(context.Process));
                    owner.BeginSession();
                    owner.initialized?.Invoke();
                }
                owner.initialize = null;
            }
            else
            { owner.failed = true; }
            completed = true;
            context.Publish();
            return result with
            {
                Result = new([
                new("input_required", new CommandValue.Boolean(false)),
                new("handoff_required", new CommandValue.Boolean(false)),
                new("round_complete", new CommandValue.Boolean(false)),
                new("session_stopped", new CommandValue.Boolean(owner.failed))])
            };
        }
        public void Dispose()
        { if (!completed) { owner.failed = true; } child.Dispose(); }
    }

    private sealed class RoundStep(HotseatSession owner, IContinuation child) : IContinuation
    {
        private bool completed;
        internal IContinuation? RetainedChild(HotseatSession candidate) => ReferenceEquals(owner, candidate) && !completed ? child : null;
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            var step = child.Resume(context, input);
            if (step.Status.Terminal())
            { completed = true; owner.advanceRequested = false; }
            return step;
        }
        public void Dispose()
        {
            if (!completed)
            { owner.failed = true; }
            child.Dispose();
        }
    }
}
