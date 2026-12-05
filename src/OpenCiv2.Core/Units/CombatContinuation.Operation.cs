using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;

namespace OpenCiv2.Core.Units;

public sealed partial class CombatContinuation
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CombatContinuation parent;
        private readonly PreparedCombat combat;
        private readonly bool delivery;
        private readonly string call;
        private CombatContinuationPhase phase;
        private UnitSlot? actor;
        private bool aiCity;
        private NuclearEffects.Operation? detonation;
        private CivilizationElimination.Operation? deletion;
        private AttackResponse.Operation? reaction;
        private readonly List<Exception> failures = [];
        private bool disposed, faulted, advancing;
        public int? Result { get; private set; }
        public bool Completed => Result is not null;
        public CombatContinuationDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(CombatContinuation parent, PreparedCombat combat, bool nuclear, string call)
        { ArgumentException.ThrowIfNullOrEmpty(call); this.parent = parent; this.combat = combat; delivery = nuclear; this.call = call; }
        private void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        private CombatContinuationDecision? Complete(int result) { Result = result; phase = CombatContinuationPhase.Completed; return Pending = null; }
        private void Respond() { reaction = parent.Respond(combat, call); phase = CombatContinuationPhase.Response; }
        public CombatContinuationDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing combat continuation cannot resume"); }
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
                        case CombatContinuationPhase.Initial:
                            if (delivery)
                            { detonation = parent.BeginNuclear(combat, call); phase = CombatContinuationPhase.Nuclear; break; }
                            var route = parent.StartSurvivor(combat, out var selected, out aiCity);
                            actor = selected;
                            if (route == SurvivorRoute.Survived)
                            { return Complete(1); }
                            if (route == SurvivorRoute.Delete)
                            { deletion = parent.Delete(selected, call); phase = CombatContinuationPhase.Deletion; }
                            else
                            { Respond(); }
                            break;
                        case CombatContinuationPhase.Nuclear:
                            var nuclearDecision = detonation!.ResumeDecision(answer);
                            answer = null;
                            if (detonation.Result is null)
                            { return Pending = LossDecision(nuclearDecision); }
                            int result = detonation.Result.Value;
                            failures.AddRange(detonation.PresentationFailures);
                            detonation.Dispose();
                            detonation = null;
                            if (result == 0)
                            { deletion = parent.Delete(combat.Attacker, call); phase = CombatContinuationPhase.Deletion; }
                            else if (parent.AfterNuclear(combat))
                            { Respond(); }
                            else
                            { return Complete(0); }
                            break;
                        case CombatContinuationPhase.Deletion:
                            var lossDecision = deletion!.ResumeDecision(answer);
                            answer = null;
                            if (deletion.Result is null)
                            { return Pending = LossDecision(lossDecision); }
                            failures.AddRange(deletion.PresentationFailures);
                            deletion.Dispose();
                            deletion = null;
                            if (delivery)
                            { Present(() => parent.DrawOrigin(combat)); return Complete(0); }
                            if (!aiCity)
                            { return Complete(0); }
                            Present(() => parent.DrawNeighbors(combat));
                            Respond();
                            break;
                        case CombatContinuationPhase.Response:
                            var responseDecision = reaction!.Resume(answer);
                            answer = null;
                            if (!reaction.Completed)
                            { return Pending = ResponseDecision(responseDecision); }
                            failures.AddRange(reaction.PresentationFailures);
                            reaction.Dispose();
                            reaction = null;
                            return Complete(0);
                        default:
                            throw new InvalidOperationException("Unknown combat continuation phase");
                    }
                }
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private static CombatContinuationDecision? LossDecision(LifecycleDecision? decision) => decision is null ? null : new CombatContinuationDecision.Lifecycle(decision);
        private static CombatContinuationDecision? ResponseDecision(ParadropDecision? decision) => decision is null ? null : new CombatContinuationDecision.Response(decision);
        private void DisposeChildren() { detonation?.Dispose(); deletion?.Dispose(); reaction?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
