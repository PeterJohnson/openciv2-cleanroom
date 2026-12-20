using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public sealed partial class CombatAftermath
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CombatAftermath parent;
        private readonly PreparedCombat combat;
        private readonly ResolvedCombat resolved;
        private readonly bool forceWar;
        private readonly string call;
        private CombatAftermathPhase phase;
        internal int NextViewer = EntityLimits.Civilizations;
        private AllyHelp.Operation? request;
        private readonly List<Exception> failures = [];
        private bool disposed, faulted, advancing;
        public bool Completed => phase == CombatAftermathPhase.Completed;
        public AllyHelpDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(CombatAftermath parent, PreparedCombat combat, ResolvedCombat resolved, bool forceWar, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.combat = combat;
            this.resolved = resolved;
            this.forceWar = forceWar;
            this.call = call;
        }
        internal void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public AllyHelpDecision? Resume(int? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing combat aftermath cannot resume"); }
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
                if (phase == CombatAftermathPhase.Initial)
                {
                    request = parent.Start(this, combat, resolved, forceWar, call);
                    phase = CombatAftermathPhase.Help;
                }
                while (request != null || NextViewer < EntityLimits.Civilizations)
                {
                    request ??= parent.NetworkNotices(combat, call, ref NextViewer);
                    if (request == null)
                    { break; }
                    while (!request.Completed)
                    {
                        var decision = request.Resume(answer);
                        answer = null;
                        if (decision is not null)
                        { return Pending = decision; }
                    }
                    failures.AddRange(request.PresentationFailures);
                    request.Dispose();
                    request = null;
                }
                parent.Finish(this);
                phase = CombatAftermathPhase.Completed;
                return null;
            }
            catch { faulted = true; request?.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { disposed = true; request?.Dispose(); }
    }
}
