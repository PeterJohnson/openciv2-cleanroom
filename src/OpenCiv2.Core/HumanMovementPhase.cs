using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

/// <summary>F04 locals at idle input or an active-unit player-input yield. No child
/// mechanic/dialog stack is encoded; restoration consumes the next input at that exact yield.</summary>
public sealed record HumanMovementInputState(int PreviousBound, int Iteration, int Observer,
    bool WaitedForInput, bool StopRequested, HumanMovementView View, ActiveUnitInputState? Active,
    OwnedList<string> PresentationFailures);

public readonly record struct HumanMovementView(MapPoint Cursor, CitySlot? SelectedCity);
public interface IHumanMovementPhaseEffects
{
    void FocusInput();
    void EndOfTurn(bool moveUnits);
    void CloseCity(CitySlot city);
    void FlushInput();
}
public abstract record HumanMovementDecision
{
    public sealed record IdleInput(int Observer) : HumanMovementDecision;
    public sealed record Contact(DiplomaticContactDecision Value) : HumanMovementDecision;
    public sealed record Active(ActiveUnitDecision Value) : HumanMovementDecision;
}
public abstract record HumanMovementReply
{
    public sealed record InputHandled : HumanMovementReply;
    public sealed record Contact(ResearchReply Value) : HumanMovementReply;
    public sealed record Active(ActiveUnitReply Value) : HumanMovementReply;
}

/// <summary>F04 human movement phase with actual U04 selection, focus and execution.
/// Input boundaries release scheduling to the host; native blink/music/empty pump loops are
/// presentation policy. Idle input never sets WaitedForInput. U04 reads live carrying capacity.</summary>
public sealed class HumanMovementPhase(GameState world, RuleTables rules, UnitSelection selection,
    UnitFocus focus, ActiveUnitCycle cycle, IHumanMovementPhaseEffects effects)
{
    private GameState World => world;
    public Operation Begin(StartingPositions starts, MovementDispatchInputs inputs, string call) =>
        new(this, starts, inputs, call);
    public Operation RestoreInput(StartingPositions starts, MovementDispatchInputs inputs, string call, HumanMovementInputState saved)
    {
        ValidateInput(saved);
        return new(this, starts, inputs, call, saved);
    }
    public static void ValidateInput(HumanMovementInputState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.PreviousBound is < 0 or > EntityLimits.Units || saved.Observer is < 0 or >= EntityLimits.Civilizations
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null))
        { throw new ArgumentException("Invalid human movement input state"); }
        if (saved.Active is { } active)
        {
            ActiveUnitCycle.ValidateInput(active);
            if (active.Observer != saved.Observer)
            { throw new ArgumentException("Input observers differ"); }
        }
    }

    public sealed class Operation : IDisposable
    {
        private readonly HumanMovementPhase parent;
        private readonly IEnumerator<HumanMovementDecision?> steps;
        private readonly List<Exception> failures = [];
        private HumanMovementReply? reply;
        private bool faulted, disposed;
        private int inputBound, inputIteration;
        internal ActiveUnitCycle.Operation? ActiveInput;
        internal HumanMovementView View { get; private set; }
        public bool Completed { get; internal set; }
        public bool WaitedForInput { get; internal set; }
        public bool AutomaticallyEnded { get; internal set; }
        public bool StopRequested { get; private set; }
        public HumanMovementDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(HumanMovementPhase parent, StartingPositions starts, MovementDispatchInputs inputs, string call, HumanMovementInputState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            if (saved is not null)
            {
                inputBound = saved.PreviousBound;
                inputIteration = saved.Iteration;
                WaitedForInput = saved.WaitedForInput;
                StopRequested = saved.StopRequested;
                View = saved.View;
                Pending = saved.Active is null ? new HumanMovementDecision.IdleInput(saved.Observer)
                    : new HumanMovementDecision.Active(new ActiveUnitDecision.PlayerInput(saved.Observer));
                failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            }
            restoredActive = saved?.Active;
            steps = parent.Execute(this, starts, inputs, call, saved).GetEnumerator();
        }
        private readonly ActiveUnitInputState? restoredActive;
        public HumanMovementInputState CaptureInput()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            int observer = Pending switch
            {
                HumanMovementDecision.IdleInput idle => idle.Observer,
                HumanMovementDecision.Active { Value: ActiveUnitDecision.PlayerInput active } => active.Observer,
                _ => -1
            };
            if (faulted || Completed || observer < 0)
            { throw new InvalidOperationException("Human movement state requires an input boundary"); }
            return new(inputBound, inputIteration, observer, WaitedForInput, StopRequested, View,
                Pending is HumanMovementDecision.Active ? ActiveInput?.CaptureInput() ?? restoredActive
                    ?? throw new InvalidOperationException("Missing active-unit input state") : null,
                new(failures.Select(error => error.Message)));
        }
        internal void RememberInput(int bound, int iteration) { inputBound = bound; inputIteration = iteration; }

        /// <summary>Ends this phase after an accepted child completes. This is a host stop,
        /// not U04's End Player Turn command, which only exhausts the local units.</summary>
        public void RequestStop() => StopRequested = true;
        internal HumanMovementReply? TakeReply() { var answer = reply; reply = null; return answer; }
        internal void Report(IEnumerable<Exception> errors) => failures.AddRange(errors);
        internal void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public HumanMovementDecision? Resume(HumanMovementView view, HumanMovementReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted)
            { throw new InvalidOperationException("Failed human movement phase cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                View = view;
                if (StopRequested && Pending is HumanMovementDecision.IdleInput)
                { answer = new HumanMovementReply.InputHandled(); }
                if (StopRequested && Pending is HumanMovementDecision.Active { Value: ActiveUnitDecision.PlayerInput })
                { answer = new HumanMovementReply.Active(new ActiveUnitReply.InputHandled()); }
                if (Pending is not null && answer is null)
                { return Pending; }
                if (Pending is HumanMovementDecision.IdleInput && answer is not HumanMovementReply.InputHandled
                    || Pending is HumanMovementDecision.Contact && answer is not HumanMovementReply.Contact
                    || Pending is HumanMovementDecision.Active && answer is not HumanMovementReply.Active)
                { throw new InvalidOperationException("Reply does not match the human movement boundary"); }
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

    private IEnumerable<HumanMovementDecision?> Execute(Operation op, StartingPositions starts, MovementDispatchInputs inputs, string call, HumanMovementInputState? saved)
    {
        if (saved is null)
        {
            world.Globals.ActiveUnit = null;
            op.Present(effects.FocusInput);
            world.PlayerPhaseActive = true;
        }
        int previousBound = saved?.PreviousBound ?? -1, iteration = saved?.Iteration ?? 0;
        while (true)
        {
            string step = call + "/iteration-" + iteration;
            if (saved is null && world.MovementMode == MovementMode.MoveUnits)
            {
                if (previousBound != world.Entities.Units.End
                    || !UnitActivation.Selectable(world, rules, world.Globals.ActiveUnit?.Value ?? -1))
                {
                    using var child = selection.BeginNext(op.View.Cursor, 0, world.Multiplayer.LocalHuman, step + "/select");
                    while (!child.Completed)
                    {
                        var pending = child.Resume((op.TakeReply() as HumanMovementReply.Contact)?.Value);
                        if (pending is not null)
                        { yield return new HumanMovementDecision.Contact(pending); }
                        else if (!child.Completed)
                        { yield return null; }
                    }
                    op.Report(child.PresentationFailures);
                }
                else
                {
                    using var child = focus.Begin(op.View.Cursor, 0, world.Multiplayer.LocalHuman, step + "/focus");
                    while (!child.Completed)
                    {
                        var pending = child.Resume((op.TakeReply() as HumanMovementReply.Contact)?.Value);
                        if (pending is not null)
                        { yield return new HumanMovementDecision.Contact(pending); }
                        else if (!child.Completed)
                        { yield return null; }
                    }
                    op.Report(child.PresentationFailures);
                }
            }
            if (saved is null)
            { previousBound = world.Entities.Units.End; }
            bool automatic = false;
            if (saved is null && world.Globals.ActiveUnit is null)
            {
                world.Globals.TransientFlags.EndOfTurn = true;
                op.Present(() => effects.EndOfTurn(world.MovementMode == MovementMode.MoveUnits));
                automatic = op.WaitedForInput && !world.Globals.GameOptions.Wait && !world.Globals.TransientFlags.CityWindowOpened;
            }
            if (automatic)
            {
                op.AutomaticallyEnded = true;
                world.PlayerPhaseActive = false;
            }
            else
            {
                if (saved is null)
                { world.Globals.TransientFlags.CityWindowOpened = false; }
                if (saved is not null ? saved.Active is null : world.Globals.ActiveUnit is null)
                {
                    if (saved is not null)
                    { op.TakeReply(); saved = null; }
                    else
                    {
                        // An event-driven host waits without spinning the original empty native pump.
                        // This scheduling boundary does not manufacture the active-cycle waited flag.
                        if (!op.StopRequested && world.PlayerPhaseActive && world.TurnLoopActive
                            && world.Globals.HumanPlayers.Contains(world.Multiplayer.LocalHuman))
                        {
                            op.RememberInput(previousBound, iteration);
                            yield return new HumanMovementDecision.IdleInput(world.Multiplayer.LocalHuman);
                            op.TakeReply();
                        }
                    }
                }
                else
                {
                    if (saved is null)
                    { world.Globals.TransientFlags.EndOfTurn = false; }
                    using var child = saved?.Active is { } restored
                        ? cycle.RestoreInput(starts, inputs, step + "/active", restored)
                        : cycle.Begin(starts, inputs, step + "/active");
                    saved = null;
                    op.ActiveInput = child;
                    while (!child.Completed)
                    {
                        if (op.StopRequested)
                        { child.RequestStop(); }
                        var pending = child.Resume((op.TakeReply() as HumanMovementReply.Active)?.Value);
                        if (pending is not null)
                        {
                            op.RememberInput(previousBound, iteration);
                            yield return new HumanMovementDecision.Active(pending);
                        }
                        else if (!child.Completed)
                        { yield return null; }
                    }
                    op.ActiveInput = null;
                    op.Report(child.PresentationFailures);
                    op.WaitedForInput |= child.WaitedForInput;
                }
                if (op.View.SelectedCity is null)
                { world.Globals.TransientFlags.CityWindowOpened = false; }
                // F04 deliberately returns here on session stop, before the common phase tail.
                if (!world.TurnLoopActive)
                { op.Completed = true; yield break; }
                if (world.Globals.TransientFlags.CityWindowOpened)
                { op.WaitedForInput = false; }
            }
            if (op.StopRequested || !world.TurnLoopActive || !world.PlayerPhaseActive
                || !world.Globals.HumanPlayers.Contains(world.Multiplayer.LocalHuman))
            {
                if (op.View.SelectedCity is { } city && world.Entities.Cities.Live(city)
                    && world.Entities.Cities.At(city).Owner.Value != world.Multiplayer.LocalHuman)
                { op.Present(() => effects.CloseCity(city)); }
                op.Present(effects.FlushInput);
                world.PlayerPhaseActive = false;
                op.Completed = true;
                yield break;
            }
            iteration = unchecked(iteration + 1);
            yield return null;
        }
    }
}
