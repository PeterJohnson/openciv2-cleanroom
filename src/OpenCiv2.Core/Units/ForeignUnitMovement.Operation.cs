using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public sealed partial class ForeignUnitMovement
{
    public sealed partial class Operation : IDisposable
    {
        private readonly ForeignUnitMovement parent;
        private readonly UnitSlot original, target;
        private readonly MovementContinuation movement;
        private readonly MovementStep step;
        private readonly bool sourceOcean;
        private readonly string incomingCityName, genericDiplomatName, argument, call;
        private readonly int roundBudget;
        private ForeignUnitPhase phase;
        private FatigueChoice? fatigue;
        private UnitExpulsion.Operation? expelled;
        private CombatExecution.Operation? attack;
        private readonly List<Exception> failures = [];
        private bool disposed, faulted, advancing;
        public ForeignUnitResult? Result { get; private set; }
        public bool Completed => Result is not null;
        public ForeignUnitDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(ForeignUnitMovement parent, UnitSlot original, UnitSlot target, MovementContinuation movement,
            MovementStep step, bool sourceOcean, string incomingCityName, string genericDiplomatName,
            string argument, string call, int roundBudget)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            ArgumentNullException.ThrowIfNull(incomingCityName);
            ArgumentNullException.ThrowIfNull(genericDiplomatName);
            ArgumentNullException.ThrowIfNull(argument);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(roundBudget);
            this.parent = parent;
            this.original = original;
            this.target = target;
            this.movement = movement;
            this.step = step;
            this.sourceOcean = sourceOcean;
            this.incomingCityName = incomingCityName;
            this.genericDiplomatName = genericDiplomatName;
            this.argument = argument;
            this.call = call;
            this.roundBudget = roundBudget;
        }
        internal void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        private ForeignUnitDecision? Complete(ForeignUnitResult result) { Result = result; phase = ForeignUnitPhase.Completed; return Pending = null; }
        private ForeignUnitDecision? Stop(int value = 0) => Complete(new(value, false, step.To));
        private void BeginCombat() { attack = parent.BeginCombat(movement, step, argument, call, roundBudget); phase = ForeignUnitPhase.Combat; }
        public ForeignUnitDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing foreign-unit movement cannot resume"); }
            if (Completed)
            { return null; }
            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                answer = Pending is null ? null : answer;
                Pending = null;
                while (true)
                {
                    switch (phase)
                    {
                        case ForeignUnitPhase.Initial:
                            var stopped = parent.Admit(this, original, target, movement, step, sourceOcean, out int victim);
                            if (stopped is { } value)
                            { return Stop(value); }
                            expelled = parent.Expulsion.Begin(original, target, movement, step, victim, incomingCityName, genericDiplomatName, call + "/expel");
                            phase = ForeignUnitPhase.Expulsion;
                            break;
                        case ForeignUnitPhase.Expulsion:
                            var offer = expelled!.Resume(answer?.Selected);
                            answer = null;
                            if (!expelled.Completed)
                            { return Pending = ExpelDecision(offer); }
                            bool stop = expelled.Stopped;
                            failures.AddRange(expelled.PresentationFailures);
                            expelled.Dispose();
                            expelled = null;
                            if (stop)
                            { return Stop(); }
                            var route = parent.CheckFatigue(original, movement, step, out fatigue);
                            if (route == FatigueRoute.Stop)
                            { return Stop(); }
                            if (route == FatigueRoute.Ask)
                            { phase = ForeignUnitPhase.Fatigue; return Pending = new ForeignUnitDecision.Fatigue(fatigue!); }
                            BeginCombat();
                            break;
                        case ForeignUnitPhase.Fatigue:
                            fatigue = null;
                            if (answer!.Value.Selected != 0)
                            { parent.RestoreOriginal(original, movement); return Stop(); }
                            answer = null;
                            BeginCombat();
                            break;
                        case ForeignUnitPhase.Combat:
                            var decision = attack!.Resume(answer);
                            answer = null;
                            if (!attack.Completed)
                            { return Pending = AttackDecision(decision); }
                            int result = attack.Result!.Value;
                            failures.AddRange(attack.PresentationFailures);
                            attack.Dispose();
                            attack = null;
                            return Complete(parent.FinishCombat(result, original, movement, step));
                        default:
                            throw new InvalidOperationException("Unknown foreign-unit movement phase");
                    }
                }
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private static ForeignUnitDecision? ExpelDecision(ExpulsionOffer? offer) => offer is null ? null : new ForeignUnitDecision.Expel(offer);
        private static ForeignUnitDecision? AttackDecision(CombatDecision? decision) => decision is null ? null : new ForeignUnitDecision.Combat(decision);
        private void DisposeChildren() { expelled?.Dispose(); attack?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
