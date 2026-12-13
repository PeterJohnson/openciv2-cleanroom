using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>U04 locals at a player-input yield. The matching world is persisted separately;
/// the captured actor and pool bound deliberately need not equal the current selection/bound.</summary>
public sealed record ActiveUnitInputState(UnitSlot Actor, int Bound, int Iteration, int AutomatedIterations,
    int Observer, bool StopRequested, OwnedList<string> PresentationFailures);

public abstract record ActiveUnitDecision
{
    public sealed record PlayerInput(int Observer) : ActiveUnitDecision;
    public sealed record Movement(MovementDecision Value) : ActiveUnitDecision;
    public sealed record Automated(AutomatedOrderDecision Value) : ActiveUnitDecision;
}
public abstract record ActiveUnitReply
{
    public sealed record InputHandled : ActiveUnitReply;
    public sealed record Movement(ResearchReply Value) : ActiveUnitReply;
    public sealed record Automated(AutomatedOrderReply Value) : ActiveUnitReply;
}

/// <summary>U04 gameplay portion of the active-unit cycle, after host tutorial/focus presentation.
/// Real U04/A04 children retain decisions. PlayerInput releases the host's command lane until an
/// ordered input has been handled; a child dialog alone does not count as player input.
/// Native blink/music/message-pump procedures are presentation policy. U04 reads live carrying capacity.</summary>
public sealed class ActiveUnitCycle(GameState world, RuleTables rules, UnitOrderExecution orders, AutomatedOrders automated, Action<UnitHint>? guide = null)
{
    private readonly ActiveUnitAdvice advice = new(world, rules);
    private GameState World => world;
    public Operation Begin(StartingPositions starts, MovementDispatchInputs inputs, string call) =>
        new(this, starts, inputs, call);
    public Operation RestoreInput(StartingPositions starts, MovementDispatchInputs inputs, string call, ActiveUnitInputState saved)
    {
        ValidateInput(saved);
        return new(this, starts, inputs, call, saved);
    }
    public static void ValidateInput(ActiveUnitInputState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Bound is < 1 or > EntityLimits.Units || saved.Actor.Value >= saved.Bound
            || saved.Observer is < 0 or >= EntityLimits.Civilizations || saved.PresentationFailures is null
            || saved.PresentationFailures.Any(message => message is null))
        { throw new ArgumentException("Invalid active-unit input state"); }
    }

    public sealed class Operation : IDisposable
    {
        private readonly ActiveUnitCycle parent;
        private readonly IEnumerator<ActiveUnitDecision?> steps;
        private readonly List<Exception> failures = [];
        private ActiveUnitReply? reply;
        private bool faulted, disposed;
        private int inputBound, inputIteration;
        public bool Completed { get; internal set; }
        public bool EnteredLoop { get; internal set; }
        public bool WaitedForInput { get; internal set; }
        public int AutomatedIterations { get; internal set; }
        public UnitSlot? Actor { get; internal set; }
        public bool StopRequested { get; private set; }
        public ActiveUnitDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(ActiveUnitCycle parent, StartingPositions starts, MovementDispatchInputs inputs, string call, ActiveUnitInputState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            if (saved is not null)
            {
                Actor = saved.Actor;
                EnteredLoop = WaitedForInput = true;
                inputBound = saved.Bound;
                inputIteration = saved.Iteration;
                AutomatedIterations = saved.AutomatedIterations;
                StopRequested = saved.StopRequested;
                Pending = new ActiveUnitDecision.PlayerInput(saved.Observer);
                failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            }
            steps = parent.Execute(this, starts, inputs, call, saved).GetEnumerator();
        }
        public ActiveUnitInputState CaptureInput()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || Completed || Pending is not ActiveUnitDecision.PlayerInput input || Actor is not { } actor)
            { throw new InvalidOperationException("Active-unit state requires a player-input boundary"); }
            return new(actor, inputBound, inputIteration, AutomatedIterations, input.Observer, StopRequested,
                new(failures.Select(error => error.Message)));
        }
        internal void RememberInput(int bound, int iteration) { inputBound = bound; inputIteration = iteration; }

        /// <summary>Stops at the next iteration boundary; an accepted child still finishes first.</summary>
        public void RequestStop() => StopRequested = true;
        internal ActiveUnitReply? TakeReply() { var answer = reply; reply = null; return answer; }
        internal void Report(IEnumerable<Exception> errors) => failures.AddRange(errors);
        public ActiveUnitDecision? Resume(ActiveUnitReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted)
            { throw new InvalidOperationException("Failed active-unit cycle cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is ActiveUnitDecision.PlayerInput && StopRequested)
                { answer = new ActiveUnitReply.InputHandled(); }
                if (Pending is not null && answer is null)
                { return Pending; }
                if (Pending is ActiveUnitDecision.PlayerInput && answer is not ActiveUnitReply.InputHandled
                    || Pending is ActiveUnitDecision.Movement && answer is not ActiveUnitReply.Movement
                    || Pending is ActiveUnitDecision.Automated && answer is not ActiveUnitReply.Automated)
                { throw new InvalidOperationException("Reply does not match the active-unit boundary"); }
                reply = Pending is null ? null : answer;
                Pending = null;
                if (steps.MoveNext())
                { return Pending = steps.Current; }
                steps.Dispose();
                return null;
            }
            catch { faulted = true; steps.Dispose(); throw; }
        }
        public void Dispose() { disposed = true; steps.Dispose(); }
    }
    private IEnumerable<ActiveUnitDecision?> Execute(Operation op, StartingPositions starts, MovementDispatchInputs inputs, string call, ActiveUnitInputState? saved)
    {
        int bound = saved?.Bound ?? world.Entities.Units.End, iteration = saved?.Iteration ?? 0;
        if (saved is null)
        {
            advice.Check(hint =>
            {
                try
                { guide?.Invoke(hint); }
                catch (Exception problem) { op.Report([problem]); }
            });
            op.Actor = world.Globals.ActiveUnit;
        }
        else
        {
            // Continue after the saved PlayerInput yield. Orders/focus before it are
            // already committed, including any changes to the live selection or pool.
            op.TakeReply();
            iteration = unchecked(iteration + 1);
            yield return null;
        }
        while (UnitActivation.Selectable(world, rules, world.Globals.ActiveUnit?.Value ?? -1)
            && !op.StopRequested && world.PlayerPhaseActive && world.TurnLoopActive
            && world.Entities.Units.End == bound && world.Globals.HumanPlayers.Contains(world.Multiplayer.LocalHuman))
        {
            op.EnteredLoop = true;
            var actor = op.Actor ?? throw new InvalidOperationException("Active-unit cycle requires a captured actor");
            string step = call + "/iteration-" + iteration;
            if (!world.Entities.Units.At(actor).Flags.Automated)
            {
                using var child = orders.Begin(actor, inputs, step + "/orders");
                while (!child.Completed)
                {
                    var pending = child.Resume((op.TakeReply() as ActiveUnitReply.Movement)?.Value);
                    if (pending is not null)
                    { yield return new ActiveUnitDecision.Movement(pending); }
                    else if (!child.Completed)
                    { yield return null; }
                }
                op.Report(child.PresentationFailures);
                if (child.Result == 0)
                {
                    op.WaitedForInput = true;
                    op.RememberInput(bound, iteration);
                    yield return new ActiveUnitDecision.PlayerInput(world.Multiplayer.LocalHuman);
                    op.TakeReply();
                }
            }
            else
            {
                using var child = automated.Begin(starts, inputs, step + "/automated");
                while (!child.Completed)
                {
                    var pending = child.Resume((op.TakeReply() as ActiveUnitReply.Automated)?.Value);
                    if (pending is not null)
                    { yield return new ActiveUnitDecision.Automated(pending); }
                    else if (!child.Completed)
                    { yield return null; }
                }
                op.Report(child.PresentationFailures);
                op.AutomatedIterations = unchecked(op.AutomatedIterations + 1);
                if (op.AutomatedIterations > 20)
                { UnitMovement.Exhaust(world, rules, ref world.Entities.Units.At(actor)); }
            }
            iteration = unchecked(iteration + 1);
            // Yield bounded completed work before considering the next live selection/phase gates.
            yield return null;
        }
        if (!op.EnteredLoop)
        { world.Globals.ActiveUnit = null; }
        op.Completed = true;
    }
}
