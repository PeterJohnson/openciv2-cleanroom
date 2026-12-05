using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public sealed partial class CombatCasualties
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CombatCasualties parent;
        private readonly UnitSlot loser, opponent;
        private readonly MapPoint battle;
        private readonly string call;
        private readonly bool stack;
        private CombatCasualtyPhase phase;
        private int current = -1, next = -1, ordinal;
        private CombatDeath? death;
        private ScenarioTriggers.Operation? trigger;
        private CivilizationElimination.Operation? loss;
        private bool faulted, disposed, advancing;
        private readonly List<Exception> failures = [];
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        public bool Completed => phase == CombatCasualtyPhase.Completed;
        public LifecycleDecision? Pending { get; private set; }
        internal Operation(CombatCasualties parent, UnitSlot loser, UnitSlot opponent, MapPoint battle, string call, bool stack)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.loser = loser;
            this.opponent = opponent;
            this.battle = battle;
            this.call = call;
            this.stack = stack;
        }
        private string ChildCall => call + "/casualty/" + ordinal;
        private void BeginLoss() { loss = parent.BeginLoss(current, ChildCall); phase = CombatCasualtyPhase.Deletion; }
        /// <summary>Null without completion yields between casualties or during bounded lifecycle work.</summary>
        public LifecycleDecision? Resume(int? response = null) => ResumeDecision(response is { } value ? new(value) : null);
        public LifecycleDecision? ResumeDecision(ResearchReply? response = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing casualty operation cannot resume"); }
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
                        case CombatCasualtyPhase.Initial:
                            current = parent.Start(loser, stack);
                            phase = CombatCasualtyPhase.Next;
                            break;
                        case CombatCasualtyPhase.Next:
                            if (current < 0)
                            { phase = CombatCasualtyPhase.Completed; return null; }
                            var slot = new UnitSlot(checked((ushort)current));
                            // U06 captures the raw next link before any history, event or deletion callback.
                            next = stack ? parent.Unit(slot).Next?.Value ?? -1 : -1;
                            death = parent.Record(slot, opponent, battle);
                            if (death is { } killed)
                            { trigger = parent.BeginEvent(killed, ChildCall + "/event"); phase = CombatCasualtyPhase.Event; }
                            else
                            { BeginLoss(); }
                            break;
                        case CombatCasualtyPhase.Event:
                            var eventDecision = trigger!.Resume(response);
                            response = null;
                            if (trigger.Result is null)
                            { return Pending = eventDecision; }
                            failures.AddRange(trigger.PresentationFailures);
                            trigger.Dispose();
                            trigger = null;
                            death = null;
                            BeginLoss();
                            break;
                        case CombatCasualtyPhase.Deletion:
                            var incident = loss!.ResumeDecision(response);
                            response = null;
                            if (loss.Result is null)
                            { return Pending = incident; }
                            failures.AddRange(loss.PresentationFailures);
                            loss.Dispose();
                            loss = null;
                            current = next;
                            next = -1;
                            ordinal = checked(ordinal + 1);
                            phase = current >= 0 ? CombatCasualtyPhase.Next : CombatCasualtyPhase.Completed;
                            return null;
                        default:
                            throw new InvalidOperationException("Unknown casualty phase");
                    }
                }
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private void DisposeChildren() { trigger?.Dispose(); loss?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
