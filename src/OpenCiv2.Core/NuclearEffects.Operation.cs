using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class NuclearEffects
{
    public sealed partial class Operation : IDisposable
    {
        private readonly NuclearEffects parent;
        private readonly int attacker;
        private readonly MapPoint target;
        private readonly bool checkSdi;
        private readonly string call;
        private CivilizationElimination.Operation? child;
        private Func<bool>? drained;
        private bool started, faulted, disposed, advancing;
        private int index, first = -1;
        private readonly List<Exception> failures = [];
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        public int? Result { get; private set; }
        public LifecycleDecision? Pending => child?.Pending;
        internal Operation(NuclearEffects parent, int attacker, MapPoint target, bool checkSdi, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            ArgumentOutOfRangeException.ThrowIfNegative(attacker);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(attacker, EntityLimits.Civilizations);
            this.parent = parent;
            this.attacker = attacker;
            this.target = target;
            this.checkSdi = checkSdi;
            this.call = call;
        }
        /// <summary>Returns a pending incident; null with no Result is a bounded lifecycle search slice.</summary>
        public LifecycleDecision? Resume(int? reply = null) => ResumeDecision(reply is { } value ? new(value) : null);
        public LifecycleDecision? ResumeDecision(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("A failed or executing nuclear action cannot resume");
            }

            if (Result is not null)
            {
                return null;
            }

            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (!started)
                {
                    started = true;
                    if (!parent.Start(attacker, target, checkSdi, failures))
                    { Result = 0; return null; }
                }
                while (index <= 8)
                {
                    if (child is null)
                    {
                        child = parent.BeginLoss(attacker, target, index, call, out first);
                        reply = null;
                        if (child is null)
                        { ++index; continue; }
                    }
                    var pending = child.ResumeDecision(reply);
                    reply = null;
                    if (pending is not null)
                    {
                        return pending;
                    }

                    if (child.Result is null)
                    {
                        return null;
                    }

                    child.Dispose();
                    child = null;
                    first = -1;
                    ++index;
                }
                drained ??= parent.Blast(target, call, failures);
                if (drained != null && !drained())
                { return null; }
                drained = null;
                Result = 1;
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { disposed = true; child?.Dispose(); }
    }
}
