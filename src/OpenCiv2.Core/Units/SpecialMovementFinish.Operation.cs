using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public sealed partial class SpecialMovementFinish
{
    public sealed partial class Operation : IDisposable
    {
        private readonly SpecialMovementFinish parent;
        private readonly MovementContinuation movement;
        private readonly MapPoint destination;
        private readonly int owner;
        private readonly bool coast;
        private readonly string call;
        private readonly List<Exception> presentationFailures = [];
        private CivilizationElimination.Operation? child;
        private int lossSlot = -1;
        private UnitType? type;
        private bool started, disposed, faulted, advancing;
        private bool awaitingBottom;
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        public bool Completed { get; private set; }
        public bool Stopped { get; private set; }
        public LifecycleDecision? Pending => child?.Pending;
        internal Operation(SpecialMovementFinish parent, MovementContinuation movement, MapPoint destination, int owner, bool coast, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.movement = movement;
            this.destination = destination;
            this.owner = owner;
            this.coast = coast;
            this.call = call;
        }
        internal void Present(Action action) { try { action(); } catch (Exception error) { presentationFailures.Add(error); } }
        public LifecycleDecision? Resume(int? reply = null) => ResumeDecision(reply is { } value ? new(value) : null);
        public LifecycleDecision? ResumeDecision(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("A failed or executing special movement cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && reply is null)
                {
                    return Pending;
                }

                reply = Pending is null ? null : reply;
                if (awaitingBottom)
                { return FinishBasing(); }
                if (!started)
                {
                    started = true;
                    bool lost = coast ? parent.Coast(movement, owner, destination, call) : parent.Aircraft(movement, destination);
                    if (!coast && movement.WorkFlag)
                    {
                        // U01 skips the authority boundary for a unit already at the tail.
                        awaitingBottom = parent.World.RemoteEntities != null && parent.Unit(movement.Unit.Value).Next != null;
                        if (awaitingBottom)
                        { parent.World.NetworkMovement?.SynchronizeMovement(); }
                        return FinishBasing();
                    }
                    if (!lost)
                    { Completed = true; return null; }
                    lossSlot = movement.Unit.Value;
                    if (movement.LocalHuman)
                    {
                        parent.LossSound(this, lossSlot, coast);
                    }

                    movement.Origin = parent.Unit(lossSlot).Position;
                    type = parent.Unit(lossSlot).Type;
                    child = parent.BeginLoss(lossSlot, coast, call);
                }
                var pending = child!.ResumeDecision(reply);
                if (child.Result is null)
                {
                    return pending;
                }

                presentationFailures.AddRange(child.PresentationFailures);
                parent.CompleteLoss(this, movement, type!.Value, coast);
                Stopped = true;
                Completed = true;
                child.Dispose();
                child = null;
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private LifecycleDecision? FinishBasing()
        {
            if (awaitingBottom && !parent.World.RemoteEntities!.Bottom(movement.Unit))
            { return null; }
            awaitingBottom = false;
            parent.RedrawBase(this, destination);
            Completed = true;
            return null;
        }

        public void Dispose() { disposed = true; child?.Dispose(); }
    }
}
