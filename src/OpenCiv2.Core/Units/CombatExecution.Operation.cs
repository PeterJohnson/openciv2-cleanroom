using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public sealed partial class CombatExecution
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CombatExecution parent;
        private readonly UnitSlot attacker;
        private readonly int direction, roundBudget;
        private readonly MovementOptions movement;
        private readonly string argument, call;
        private CombatExecutionPhase phase;
        private bool won, forceWar, disposed, faulted, advancing;
        private IEnumerator<CombatOpeningResult?>? remoteOpening;
        private CombatEntry.Operation? entry;
        private CombatRounds.Operation? rounds;
        private CombatResolution.Operation? resolution;
        private CombatAftermath.Operation? aftermath;
        private CombatContinuation.Operation? continuation;
        private readonly List<Exception> failures = [];
        public PreparedCombat? Combat { get; private set; }
        public int? Result { get; private set; }
        public bool Completed => Result is not null;
        public CombatDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(CombatExecution parent, UnitSlot attacker, int direction, MovementOptions movement, string argument,
            string call, int roundBudget)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            ArgumentNullException.ThrowIfNull(argument);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(roundBudget);
            this.parent = parent;
            this.attacker = attacker;
            this.direction = direction;
            this.movement = movement;
            this.argument = argument;
            this.call = call;
            this.roundBudget = roundBudget;
        }
        private CombatDecision? Complete(int result) { Result = result; phase = CombatExecutionPhase.Completed; return Pending = null; }
        private CombatDecision? FinishBattle(int result)
        {
            if (parent.World.NetworkDecisions is { } network)
            {
                parent.World.NetworkMovement!.Synchronize();
                for (int viewer = 1; viewer < EntityLimits.Civilizations; viewer++)
                {
                    if (parent.Workspace.Seen[viewer] && viewer != parent.World.Multiplayer.LocalHuman)
                    { network.EndCombat(viewer, Combat!.Origin); }
                }
            }
            return Complete(result);
        }
        private void Resolve() { resolution = parent.Services.Resolution.Begin(Combat!, won, call + "/resolution"); phase = CombatExecutionPhase.Resolution; }
        public CombatDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing combat execution cannot resume"); }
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
                        case CombatExecutionPhase.Initial:
                            Combat = parent.Services.Preparation.Prepare(attacker, direction, true);
                            if (Combat is null)
                            { return Complete(999); }
                            entry = parent.Services.Entry.Begin(Combat, movement, call + "/entry");
                            phase = CombatExecutionPhase.Entry;
                            break;
                        case CombatExecutionPhase.Entry:
                            if (remoteOpening == null)
                            {
                                var warning = entry!.Resume(answer?.Selected);
                                answer = null;
                                if (!entry.Completed)
                                { return Pending = AttackDecision(warning); }
                                var admission = entry.Result!;
                                entry.Dispose();
                                entry = null;
                                if (admission.Cancelled)
                                { return Complete(1); }
                                Combat = admission.Combat;
                                forceWar = admission.ForceWar;
                                if (parent.World.RemoteEntities is { } client)
                                {
                                    remoteOpening = parent.Services.Opening.Remote(Combat, direction, argument, client).GetEnumerator();
                                }
                                else if (parent.Services.Opening.Present(Combat, direction, argument).PresentationFailure is { } error)
                                { failures.Add(error); }
                            }
                            if (remoteOpening != null)
                            {
                                if (remoteOpening.MoveNext())
                                {
                                    if (remoteOpening.Current == null)
                                    { return null; }
                                    if (remoteOpening.Current.PresentationFailure is { } failure)
                                    { failures.Add(failure); }
                                }
                                remoteOpening.Dispose();
                                remoteOpening = null;
                            }
                            if (parent.Services.Continuation.IsNuclear(Combat!))
                            { continuation = parent.Services.Continuation.Nuclear(Combat!, call + "/delivery"); phase = CombatExecutionPhase.Nuclear; break; }
                            parent.Workspace.ExplosionShown = false;
                            if (Combat!.AttackFirepower != 0 || Combat.DefenseFirepower != 0)
                            { rounds = parent.Services.Rounds.Begin(Combat, call + "/rounds", roundBudget); phase = CombatExecutionPhase.Rounds; }
                            else
                            { Resolve(); }
                            break;
                        case CombatExecutionPhase.Rounds:
                            if (rounds!.Advance() is null)
                            { return null; }
                            won = rounds.Result != 0;
                            rounds.Dispose();
                            rounds = null;
                            Resolve();
                            break;
                        case CombatExecutionPhase.Resolution:
                            var loss = resolution!.ResumeDecision(answer);
                            answer = null;
                            if (!resolution.Completed)
                            { return Pending = LossDecision(loss); }
                            var resolved = resolution.Result!;
                            failures.AddRange(resolution.PresentationFailures);
                            resolution.Dispose();
                            resolution = null;
                            aftermath = parent.Services.Aftermath.Begin(Combat!, resolved, forceWar, call + "/aftermath");
                            phase = CombatExecutionPhase.Aftermath;
                            break;
                        case CombatExecutionPhase.Aftermath:
                            var help = aftermath!.Resume(answer?.Selected);
                            answer = null;
                            if (!aftermath.Completed)
                            { return Pending = HelpDecision(help); }
                            failures.AddRange(aftermath.PresentationFailures);
                            aftermath.Dispose();
                            aftermath = null;
                            if (!won)
                            { return FinishBattle(0); }
                            continuation = parent.Services.Continuation.Survive(Combat!, call + "/survivor");
                            phase = CombatExecutionPhase.Survivor;
                            break;
                        case CombatExecutionPhase.Nuclear:
                        case CombatExecutionPhase.Survivor:
                            var decision = continuation!.Resume(answer);
                            answer = null;
                            if (!continuation.Completed)
                            { return Pending = ContinuationDecision(decision); }
                            int result = continuation.Result!.Value;
                            failures.AddRange(continuation.PresentationFailures);
                            continuation.Dispose();
                            continuation = null;
                            return phase == CombatExecutionPhase.Nuclear ? Complete(result) : FinishBattle(result);
                        default:
                            throw new InvalidOperationException("Unknown combat execution phase");
                    }
                }
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private CombatDecision? AttackDecision(AttackWarning? warning) => warning is null ? null :
            new CombatDecision.Attack(warning, Combat is { } prepared && parent.Services.Continuation.IsNuclear(prepared) ? prepared.Target : null);
        private static CombatDecision? LossDecision(LifecycleDecision? decision) => decision is null ? null : new CombatDecision.Lifecycle(decision);
        private static CombatDecision? HelpDecision(AllyHelpDecision? decision) => decision is null ? null : new CombatDecision.Help(decision);
        private static CombatDecision? ContinuationDecision(CombatContinuationDecision? decision) => decision is null ? null : new CombatDecision.Continuation(decision);
        private void DisposeChildren() { remoteOpening?.Dispose(); entry?.Dispose(); rounds?.Dispose(); resolution?.Dispose(); aftermath?.Dispose(); continuation?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
