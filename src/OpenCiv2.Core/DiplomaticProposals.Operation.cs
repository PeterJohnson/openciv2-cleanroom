using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class DiplomaticProposals
{
    public sealed partial class Operation : IDisposable
    {
        private readonly DiplomaticProposals parent;
        private readonly int a, b, proposal;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private DiplomaticProposalPhase phase;
        private TreatyNegotiation.Operation? treaty;
        private DiplomaticDemands.Operation? demand;
        private IEnumerator<bool>? cancellation;
        private bool disposed, faulted, advancing;
        public bool Completed => phase == DiplomaticProposalPhase.Completed;
        public bool EndsAudience { get; private set; }
        public DiplomaticProposalDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(DiplomaticProposals parent, int a, int b, int proposal, string call, DiplomaticProposalState? saved = null)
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
        private void Present(Action action) { try { action(); } catch (Exception error) { failures.Add(error); } }
        public DiplomaticProposalDecision? Resume(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or advancing proposal response cannot resume"); }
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
        private DiplomaticProposalDecision? Advance(ResearchReply? reply)
        {
            while (!Completed)
            {
                switch (phase)
                {
                    case DiplomaticProposalPhase.Initial:
                        if (cancellation == null)
                        { Present(parent.Effects.ClearActiveUnitBlink); }
                        if (proposal is 1 or 2)
                        {
                            treaty = parent.Treaties.Begin(a, b, proposal == 1, call + "/treaty");
                            phase = DiplomaticProposalPhase.Treaty;
                        }
                        else if (proposal is >= 3 and <= 5)
                        {
                            demand = parent.Demands.Begin(a, b, proposal, call + "/demand");
                            phase = DiplomaticProposalPhase.Demand;
                        }
                        else
                        {
                            if (proposal == 6)
                            {
                                cancellation ??= parent.CancelAlliance(a, b, call);
                                if (cancellation.MoveNext())
                                { return null; }
                                cancellation.Dispose();
                                cancellation = null;
                            }
                            phase = DiplomaticProposalPhase.Completed;
                        }
                        break;
                    case DiplomaticProposalPhase.Treaty:
                        var negotiated = treaty!.Resume(reply);
                        reply = null;
                        if (!treaty.Completed)
                        { return negotiated is null ? null : new DiplomaticProposalDecision.Treaty(negotiated); }
                        failures.AddRange(treaty.PresentationFailures);
                        EndsAudience = treaty.EndsAudience;
                        treaty.Dispose();
                        treaty = null;
                        phase = DiplomaticProposalPhase.Completed;
                        break;
                    case DiplomaticProposalPhase.Demand:
                        var demanded = demand!.Resume(reply);
                        reply = null;
                        if (!demand.Completed)
                        { return demanded is null ? null : new DiplomaticProposalDecision.Demand(demanded); }
                        failures.AddRange(demand.PresentationFailures);
                        EndsAudience = demand.EndsAudience;
                        demand.Dispose();
                        demand = null;
                        phase = DiplomaticProposalPhase.Completed;
                        break;
                    default:
                        throw new InvalidOperationException("Unknown diplomatic proposal phase");
                }
            }
            return null;
        }
        private void DisposeChildren() { cancellation?.Dispose(); treaty?.Dispose(); demand?.Dispose(); }
        public void Dispose() { disposed = true; DisposeChildren(); }
    }
}
