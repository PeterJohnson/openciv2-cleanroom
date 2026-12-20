using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class DiplomaticDemands
{
    public sealed partial class Operation : IDisposable
    {
        private readonly DiplomaticDemands parent;
        private readonly int a, b, proposal;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private DiplomaticDemandPhase phase;
        private int moved;
        private IEnumerator<bool>? resolution;
        private DiplomaticTechnology.Operation? exchange;
        private ResearchGrants.Operation? grant;
        private bool disposed, faulted, advancing;
        public bool Completed => phase == DiplomaticDemandPhase.Completed;
        public bool EndsAudience { get; internal set; }
        public DiplomaticDemandDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(DiplomaticDemands parent, int a, int b, int proposal, string call, DiplomaticDemandState? saved = null)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.a = a;
            this.b = b;
            this.proposal = proposal;
            this.call = call;
            if (saved is not null)
            { RestoreSaved(saved); }
        }
        internal void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        internal void BeginExchange(int mode, int moved)
        {
            this.moved = moved;
            exchange = parent.Technology.Begin(a, b, mode, default, call + "/exchange");
            phase = DiplomaticDemandPhase.Exchange;
        }
        internal void BeginGrant(int advance)
        {
            grant = parent.Grants.Begin(a, advance, b, false, call + "/grant");
            phase = DiplomaticDemandPhase.Grant;
        }
        public DiplomaticDemandDecision? Resume(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing diplomatic demand cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && reply is null)
                { return Pending; }
                if (Pending is null)
                { reply = null; }
                Pending = null;
                advancing = true;
                return Pending = Advance(reply);
            }
            catch { faulted = true; DisposeChildren(); throw; }
            finally { advancing = false; }
        }
        private DiplomaticDemandDecision? Advance(ResearchReply? reply)
        {
            while (!Completed)
            {
                switch (phase)
                {
                    case DiplomaticDemandPhase.Initial:
                        resolution ??= parent.Start(this, a, b, proposal, call);
                        if (resolution.MoveNext())
                        { return null; }
                        resolution.Dispose();
                        resolution = null;
                        break;
                    case DiplomaticDemandPhase.Exchange:
                        var exchanged = exchange!.Resume(reply);
                        reply = null;
                        if (!exchange.Completed)
                        { return exchanged is null ? null : new DiplomaticDemandDecision.Technology(exchanged); }
                        int? result = exchange.Result;
                        failures.AddRange(exchange.PresentationFailures);
                        exchange.Dispose();
                        exchange = null;
                        if (result != 0)
                        { Complete(); }
                        else
                        {
                            resolution = parent.FinishExchange(this, a, b, proposal, moved);
                            phase = DiplomaticDemandPhase.Initial;
                        }
                        break;
                    case DiplomaticDemandPhase.Grant:
                        var granted = grant!.Resume(reply?.Selected);
                        reply = null;
                        if (!grant.Completed)
                        { return granted is null ? null : new DiplomaticDemandDecision.Grant(granted); }
                        failures.AddRange(grant.PresentationFailures);
                        grant.Dispose();
                        grant = null;
                        parent.E.WantedTechnology = null;
                        parent.FinishPayment(a, b);
                        Complete();
                        break;
                    default:
                        throw new InvalidOperationException("Unknown diplomatic demand phase");
                }
            }
            return null;
        }
        internal void Complete() { phase = DiplomaticDemandPhase.Completed; moved = 0; }
        private void DisposeChildren() { resolution?.Dispose(); exchange?.Dispose(); grant?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
