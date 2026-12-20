using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public sealed partial class CombatResolution
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CombatResolution parent;
        private readonly PreparedCombat combat;
        private readonly bool won;
        private readonly string call;
        private CombatResolutionPhase phase;
        private bool awaitingLift;
        private bool ransom;
        private CitySlot? city;
        private CombatCasualties.Operation? casualties;
        private CivilizationElimination.Operation? lifecycle;
        private readonly List<Exception> failures = [];
        private bool disposed, faulted, advancing;
        public LifecycleDecision? Pending { get; private set; }
        public ResolvedCombat? Result { get; private set; }
        public bool Completed => Result is not null;
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(CombatResolution parent, PreparedCombat combat, bool won, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.combat = combat;
            this.won = won;
            this.call = call;
        }
        private LifecycleDecision? Finish()
        {
            if (city is { } target)
            { parent.Retask(combat, target); }
            Result = new(won ? combat.AttackerOwner : combat.DefenderOwner, won ? combat.DefenderOwner : combat.AttackerOwner, ransom, city);
            phase = CombatResolutionPhase.Completed;
            return Pending = null;
        }
        public LifecycleDecision? Resume(int? response = null) => ResumeDecision(response is { } value ? new(value) : null);
        public LifecycleDecision? ResumeDecision(ResearchReply? response = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing combat resolution cannot resume"); }
            if (Completed)
            { return null; }
            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && response is null)
                { return Pending; }
                response = Pending is null ? null : response;
                Pending = null;
                while (true)
                {
                    switch (phase)
                    {
                        case CombatResolutionPhase.Initial:
                            if (!awaitingLift)
                            { parent.PrepareLoss(combat, won, call); }
                            awaitingLift = !won && parent.World.RemoteEntities is { } client && !client.Lift(combat.Attacker);
                            if (awaitingLift)
                            { return null; }
                            casualties = parent.Start(combat, won, call, out ransom);
                            phase = CombatResolutionPhase.Casualties;
                            break;
                        case CombatResolutionPhase.Casualties:
                            var casualtyDecision = casualties!.ResumeDecision(response);
                            response = null;
                            if (!casualties.Completed)
                            { return Pending = casualtyDecision; }
                            failures.AddRange(casualties.PresentationFailures);
                            casualties.Dispose();
                            casualties = null;
                            // The cached city is captured only after all casualties, including their event callbacks.
                            city = won ? parent.Workspace.City : null;
                            if (city is not { } target || !parent.ApplyPopulation(combat, target))
                            { return Finish(); }
                            lifecycle = parent.BeginRemoval(target, call + "/city");
                            phase = CombatResolutionPhase.CityRemoval;
                            break;
                        case CombatResolutionPhase.CityRemoval:
                            var removalDecision = lifecycle!.ResumeDecision(response);
                            response = null;
                            if (lifecycle.Result is null)
                            { return Pending = removalDecision; }
                            failures.AddRange(lifecycle.PresentationFailures);
                            lifecycle.Dispose();
                            lifecycle = null;
                            lifecycle = parent.AfterRemoval(combat, call + "/check");
                            phase = CombatResolutionPhase.Elimination;
                            break;
                        case CombatResolutionPhase.Elimination:
                            var checkDecision = lifecycle!.ResumeDecision(response);
                            response = null;
                            if (lifecycle.Result is null)
                            { return Pending = checkDecision; }
                            failures.AddRange(lifecycle.PresentationFailures);
                            parent.AfterElimination(lifecycle.Result.Value);
                            lifecycle.Dispose();
                            lifecycle = null;
                            return Finish();
                        default:
                            throw new InvalidOperationException("Unknown combat resolution phase");
                    }
                }
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private void DisposeChildren() { casualties?.Dispose(); lifecycle?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
