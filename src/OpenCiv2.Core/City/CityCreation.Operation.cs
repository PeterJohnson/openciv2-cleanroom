using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

public sealed partial class CityCreation
{
    public sealed partial class Operation : IDisposable
    {
        private readonly CityCreation parent;
        private readonly CivilizationSlot owner;
        private readonly MapPoint position;
        private readonly string call;
        private readonly bool retained;
        private readonly List<Exception> failures = [];
        private CitySlot? allocated;
        private UnitCreation.Operation? child;
        private bool started, disposed, faulted, advancing;
        public bool Completed { get; private set; }
        public CitySlot? Result { get; private set; }
        public DiplomaticContactDecision? Pending => child?.Pending;
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(CityCreation parent, CivilizationSlot owner, MapPoint position, string call, bool retained)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.owner = owner;
            this.position = position;
            this.call = call;
            this.retained = retained;
        }
        public DiplomaticContactDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("Failed or executing city creation cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (parent.World.RemoteEntities is { } client)
                {
                    if (client.CreateCity(position, owner.Value) is int result)
                    {
                        Result = result < 0 ? null : new CitySlot(checked((ushort)result));
                        Completed = true;
                    }
                    return null;
                }
                if (Pending is not null && answer is null)
                {
                    return Pending;
                }

                answer = Pending is null ? null : answer;
                if (!started)
                {
                    started = true;
                    allocated = parent.Initialize(owner, position, out bool firstAi);
                    if (allocated is not { } slot)
                    { Completed = true; return null; }
                    if (firstAi && parent.FirstAiCity(slot, owner, position) is { } defender)
                    {
                        if (retained)
                        {
                            child = parent.Units.Begin(defender, owner, position, call + "/defender");
                        }
                        else
                        {
                            parent.Units.Create(defender, owner, position);
                        }
                    }
                }
                if (child is not null)
                {
                    var pending = child.Resume(answer);
                    if (!child.Completed)
                    {
                        return pending;
                    }

                    failures.AddRange(child.PresentationFailures);
                    child.Dispose();
                    child = null;
                }
                parent.Finish(allocated!.Value, position);
                parent.World.NetworkMovement?.Synchronize();
                Result = allocated;
                Completed = true;
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { disposed = true; child?.Dispose(); }
    }
}
