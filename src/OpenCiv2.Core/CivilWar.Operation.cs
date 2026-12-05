using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class CivilWar
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CivilWar service;
        private readonly int parent;
        private readonly string call;
        private CivilWarPhase phase;
        private CivilWarSelection? selection;
        private ScenarioPermissionActions.Operation? permission;
        private CivilizationCreation? creation;
        private int transferred, target;
        private bool faulted, disposed, advancing;
        private readonly List<Exception> presentationFailures = [];
        public IReadOnlyList<Exception> PresentationFailures => presentationFailures.AsReadOnly();
        public LifecycleDecision? Pending => permission?.Pending ?? creation?.Pending;
        public int? Result { get; private set; }
        internal Operation(CivilWar service, int parent, string call)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(parent);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(parent, EntityLimits.Civilizations);
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.service = service;
            this.parent = parent;
            this.call = call;
        }
        /// <summary>Null is a pending child or completed fallback city transfer. The candidate budget applies to this call.</summary>
        public int? Advance(int candidateBudget = 64, int? answer = null) => AdvanceDecision(candidateBudget, answer is { } value ? new(value) : null);
        public int? AdvanceDecision(int candidateBudget = 64, ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(candidateBudget);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing civil war cannot resume"); }
            if (Result is not null)
            { return Result; }
            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(service.World);
                if (Pending is not null && answer is null)
                { return null; }
                answer = Pending is null ? null : answer;
                if (phase == CivilWarPhase.Initial)
                {
                    if (service.retainedEvents is { } events)
                    {
                        permission = events.BeginSchism(parent, call + "/permission");
                        phase = CivilWarPhase.Permission;
                    }
                    else if (!service.AllowSchism(parent))
                    { return Complete(0); }
                    else if (!BeginCreation())
                    { return Complete(0); }
                }
                if (phase == CivilWarPhase.Permission)
                {
                    permission!.Resume(answer);
                    answer = null;
                    if (permission.Allowed is null)
                    { return null; }
                    bool allowed = permission.Allowed.Value;
                    presentationFailures.AddRange(permission.PresentationFailures);
                    permission.Dispose();
                    permission = null;
                    if (!allowed || !BeginCreation())
                    { return Complete(0); }
                }
                if (phase == CivilWarPhase.Creation)
                {
                    if (creation!.AdvanceDecision(candidateBudget, answer) is null)
                    { return null; }
                    int created = creation.Result!.Value;
                    presentationFailures.AddRange(creation.PresentationFailures);
                    creation.Dispose();
                    creation = null;
                    if (created == 0)
                    { return Complete(0); }
                    if (service.Partition(parent, selection!) is { } fallback)
                    { target = fallback; phase = CivilWarPhase.Transfer; }
                    else
                    { service.Finish(parent, selection!); return Complete(1); }
                }
                if (service.TransferNext(parent, selection!, target, ref transferred))
                { return null; }
                service.Finish(parent, selection!);
                return Complete(1);
            }
            catch { faulted = true; permission?.Dispose(); creation?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private bool BeginCreation()
        {
            selection = service.Select(parent);
            if (selection is null)
            { return false; }
            service.ClearRebel(selection.Rebel);
            creation = service.Create(selection.Rebel, call + "/creation");
            phase = CivilWarPhase.Creation;
            return true;
        }
        private int Complete(int result)
        {
            phase = CivilWarPhase.Completed;
            Result = result;
            selection = null;
            transferred = target = 0;
            return result;
        }
        public void Dispose() { disposed = true; permission?.Dispose(); creation?.Dispose(); }
    }
}
