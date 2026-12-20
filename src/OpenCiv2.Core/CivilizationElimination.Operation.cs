using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class CivilizationElimination
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CivilizationElimination parent;
        private readonly EspionageIncidents? incidents;
        private readonly int candidateBudget;
        private readonly bool synchronous;
        private readonly List<Frame> frames = [];
        private readonly List<Exception> presentationFailures = [];
        private bool faulted, disposed, advancing;
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        public int? Result { get; private set; }
        public LifecycleDecision? Pending => Result is null && frames.Count != 0 ? frames[^1].Pending : null;

        private Operation(CivilizationElimination parent, EspionageIncidents? incidents, int candidateBudget, bool synchronous = false)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(candidateBudget);
            if (!synchronous)
            {
                ArgumentNullException.ThrowIfNull(incidents);
            }

            this.parent = parent;
            this.incidents = incidents;
            this.candidateBudget = candidateBudget;
            this.synchronous = synchronous;
        }
        private static Operation Start(CivilizationElimination parent, EspionageIncidents? incidents, int budget, Frame root, bool synchronous = false)
        {
            var op = new Operation(parent, incidents, budget, synchronous);
            op.frames.Add(root);
            return op;
        }
        internal static Operation ForCheck(CivilizationElimination parent, int civilization, int killer, string call,
            EspionageIncidents? incidents, int candidateBudget, bool synchronous = false) =>
            Start(parent, incidents, candidateBudget, new CheckFrame(new(civilization, killer, call)), synchronous);
        internal static Operation ForEscape(CivilizationElimination parent, int unit, int mode, int victim, string call,
            EspionageIncidents incidents, int candidateBudget, bool caught = false) => Start(parent, incidents, candidateBudget,
                new EscapeFrame(call, caught ? parent.Escape.BeginCaught(unit, victim, call) : parent.Escape.BeginResolve(unit, mode, victim, call)));
        internal static Operation ForDeletion(CivilizationElimination parent, UnitLoss? loss, int unit, bool notify, string call,
            EspionageIncidents incidents, int candidateBudget) => Start(parent, incidents, candidateBudget,
                loss is null ? new DeletionFrame(call, parent.Deletion.BeginErase(unit, notify)) : new LossFrame(call, loss.BeginDestroyAndRedraw(unit, true)));
        internal static Operation ForStack(CivilizationElimination parent, UnitLoss loss, int unit, string call,
            EspionageIncidents incidents, int candidateBudget, bool cargo = false) => Start(parent, incidents, candidateBudget,
                new LossFrame(call, cargo ? loss.BeginEraseWithCargo(unit, true) : loss.BeginEraseStack(unit, true)));
        internal static Operation ForCityLoss(CivilizationElimination parent, CityRemoval removal, int city, int? oldOwner,
            string call, EspionageIncidents incidents, int candidateBudget) => Start(parent, incidents, candidateBudget,
                new CityFrame(call, oldOwner is { } owner ? removal.BeginSupportedUnits(city, owner) : removal.BeginDelete(city)));

        public LifecycleDecision? Resume(int? reply = null) => ResumeDecision(reply is { } value ? new(value) : null);
        /// <summary>A null decision with no Result is a bounded search slice. A reply belongs only to the current leaf.</summary>
        public LifecycleDecision? ResumeDecision(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("Failed or executing lifecycle operation cannot resume");
            }

            if (Result is not null)
            {
                return null;
            }

            advancing = true;
            try
            {
                if (frames[0] is not CheckFrame { Civilization: 0 })
                {
                    parent.RequireLocal();
                }

                while (true)
                {
                    var frame = frames[^1];
                    var step = frame.Advance(this, reply);
                    reply = null;
                    if (step.Child is { } child)
                    { frames.Add(child); continue; }
                    if (step.Check is { } check)
                    {
                        if (synchronous)
                        {
                            if (frame is EscapeFrame)
                            {
                                parent.Escape.CompleteCheck(check);
                            }
                            else
                            {
                                parent.Deletion.CompleteCheck(check);
                            }
                        }
                        else
                        {
                            frames.Add(new CheckFrame(new(check.Owner, check.Killer, frame.Call + "/unit/" + check.Unit + "/check")));
                        }

                        continue;
                    }
                    if (step.Yield)
                    {
                        if (synchronous && frame.Pending is not null)
                        {
                            throw new InvalidOperationException("A retained catch-up decision requires the lifecycle continuation");
                        }

                        return frame.Pending;
                    }
                    if (frame.Result is null)
                    {
                        throw new InvalidOperationException("Lifecycle frame did not yield or complete");
                    }

                    if (frames.Count == 1)
                    { Result = frame.Result; return null; }
                    frames.RemoveAt(frames.Count - 1);
                    frame.Dispose();
                }
            }
            catch { faulted = true; Release(); throw; }
            finally { advancing = false; }
        }
        private void Release() { for (int i = frames.Count - 1; i >= 0; --i) { frames[i].Dispose(); } frames.Clear(); }
        public void Dispose() { if (disposed) { return; } disposed = true; Release(); }

        private readonly record struct Step(Frame? Child = null, CivilizationCheck? Check = null, bool Yield = false);
        private abstract class Frame(string call) : IDisposable
        {
            public string Call { get; } = call;
            public abstract int? Result { get; }
            public virtual LifecycleDecision? Pending => null;
            public abstract bool CanCapture { get; }
            public abstract CivilizationEliminationFrame Capture();
            public abstract Step Advance(Operation owner, ResearchReply? reply);
            public abstract void Dispose();
        }
        private sealed class DeletionFrame(string call, UnitDeletion.Operation child) : Frame(call)
        {
            private bool remoteDone;
            public override int? Result => remoteDone || child.Completed ? 1 : null;
            public override bool CanCapture => child.CanCapture;
            public override CivilizationEliminationFrame Capture() => new EliminationDeletionFrame(Call, child.Capture());
            public override Step Advance(Operation owner, ResearchReply? reply)
            {
                ArgumentException.ThrowIfNullOrEmpty(Call);
                if (owner.parent.World.RemoteEntities is { } client)
                {
                    int slot = child.Capture().Slot;
                    remoteDone = slot < 0 || client.DeleteUnit(new(checked((ushort)slot)));
                    return new(Yield: !remoteDone);
                }
                return new(Check: child.Advance());
            }
            public override void Dispose() => child.Dispose();
        }
        private sealed class LossFrame(string call, UnitLoss.Operation child) : Frame(call)
        {
            private bool remoteDone;
            private int? member;
            private int? next;
            public override int? Result => remoteDone || child.Completed ? 1 : null;
            public override bool CanCapture => child.CanCapture && member == null;
            public override CivilizationEliminationFrame Capture() => new EliminationLossFrame(Call, child.Capture());
            public override Step Advance(Operation owner, ResearchReply? reply)
            {
                ArgumentException.ThrowIfNullOrEmpty(Call);
                var world = owner.parent.World;
                if (world.RemoteEntities is not { } client)
                { return new(Check: child.Advance()); }
                var state = child.Capture();
                if (state.Kind == UnitLossKind.Stack)
                {
                    member ??= child.First;
                    while (member >= 0)
                    {
                        // The host's deletion may detach this record. Read its successor first.
                        next ??= child.Next(member.Value);
                        if (!client.DeleteUnit(new(checked((ushort)member.Value))))
                        { return new(Yield: true); }
                        member = next;
                        next = null;
                    }
                    if (state.Sync)
                    { world.NetworkMovement?.Synchronize(); }
                    remoteDone = true;
                }
                else
                {
                    var slot = new UnitSlot(checked((ushort)state.Slot));
                    remoteDone = state.Kind == UnitLossKind.Cargo ? client.EraseCargo(slot) : client.Destroy(slot);
                }
                return new(Yield: !remoteDone);
            }
            public override void Dispose() => child.Dispose();
        }
        private sealed class CityFrame(string call, CityRemoval.Operation child) : Frame(call)
        {
            public override int? Result => child.Completed ? 1 : null;
            public override bool CanCapture => child.CanCapture;
            public override CivilizationEliminationFrame Capture() => new EliminationCityFrame(Call, child.Capture());
            public override Step Advance(Operation owner, ResearchReply? reply)
            { ArgumentException.ThrowIfNullOrEmpty(Call); return new(Check: child.Advance()); }
            public override void Dispose() => child.Dispose();
        }
        private sealed class EscapeFrame(string call, SpyEscape.Operation child,
            EspionageIncidents.Operation? incident = null, bool completed = false) : Frame(call)
        {
            public override int? Result => completed ? child.Result!.Lost ? 1 : 0 : null;
            public override LifecycleDecision? Pending => incident?.Pending;
            public override bool CanCapture => child.CanCapture && (incident?.CanCapture ?? true);
            public override CivilizationEliminationFrame Capture() => new EliminationEscapeFrame(Call, child.Capture(), incident?.Capture(), completed);
            public override Step Advance(Operation owner, ResearchReply? reply)
            {
                if (completed)
                {
                    return default;
                }

                if (!child.Completed && child.Advance() is { } check)
                {
                    return new(Check: check);
                }

                if (!child.Completed)
                { return new(Yield: true); }

                if (child.Result!.Incident is { } request)
                {
                    if (owner.synchronous)
                    {
                        owner.parent.Escape.CompleteIncident(request);
                    }
                    else
                    {
                        incident ??= owner.incidents!.Begin(request.Actor, request.Victim, Call + "/incident");
                        incident.Resume(reply?.Selected);
                        if (!incident.Completed)
                        {
                            return new(Yield: true);
                        }

                        incident = null;
                    }
                }
                completed = true;
                return default;
            }
            public override void Dispose() => child.Dispose();
        }
    }
}
