using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>Complete single-player round owner over the shared local gameplay graph.
/// Setup/load and runtime disposal remain with the outer owner. Recreate after replacing
/// the world or installed rules; this is not a setup wizard.</summary>
public sealed partial class SinglePlayerSession : LocalGameplaySession
{
    private readonly SinglePlayerRoundHost rounds;
    private Func<SinglePlayerGameplay, IContinuation>? initialize;
    private bool initializationStarted;
    public override bool Initialized => initialize is null;
    internal bool WaitingForUnit => rounds.WaitingForUnit;
    protected override bool HasInputBoundary => rounds.NeedsInput;
    internal bool AtRoundBoundary => rounds.AtRoundBoundary;
    public override bool Stopped => failed || rounds.Stopped;
    internal bool GameClosed => !failed && rounds.Stopped;
    public override long CompletedRounds => rounds.CompletedRounds;

    public SinglePlayerSession(SessionRuntime runtime, GameplayRandom random, PresentationRandom presentationRandom,
        SinglePlayerGameplayContent content, MovementDispatchInputs inputs, IBarbarianRansomText ransomText,
        Func<Func<OperationContext>, SinglePlayerSessionPresentation> present,
        Func<int, ParticipantId> recipient, IPreferenceWriter preferences, RateDecisionPreferences rateChoices,
        HallOfFame hall, short accelerationSelection, string call,
        Func<SinglePlayerGameplay, IContinuation>? initialize = null)
        : base(RequireMode(runtime, GameMode.SinglePlayer), random, content, inputs, ransomText, present,
            recipient, preferences, rateChoices, hall, call)
    {
        this.initialize = initialize;
        RegisterRoundCommand(Advance, false);
        RegisterRoundCommand(EndTurn, true);
        runtime.BeginClientSession(random, presentationRandom);
        rounds = new(runtime, Global, Gameplay, Civilization, Units, random, content.Starts, inputs, hall,
            accelerationSelection, call + "/round", presentation.Rounds, presentation.View, recipient,
            presentation.Visit, presentation.Intelligence, presentation.Capture, presentation.Hut, Reports);
        runtime.AttachLocalGameplay(this);
    }

    protected override string? OwnerAdmission(CommandActor actor) => base.OwnerAdmission(actor)
        ?? (!Initialized && initializationStarted ? "load_pending" : null);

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

    public override void RequestStop() { ObjectDisposedException.ThrowIf(disposed, this); if (!failed) { rounds.RequestStop(); } }
    protected override void DisposeRounds() => rounds.Dispose();
}
