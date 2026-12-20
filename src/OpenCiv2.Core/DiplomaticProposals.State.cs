using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum DiplomaticProposalPhase { Initial, Treaty, Demand, Completed }
public sealed record DiplomaticProposalState(int Actor, int Other, int Proposal, string Call, DiplomaticProposalPhase Phase,
    bool EndsAudience, OwnedList<string> PresentationFailures)
{
    public TreatyNegotiationState? Treaty { get; init; }
    public DiplomaticDemandState? Demand { get; init; }
}
public sealed partial class DiplomaticProposals
{
    public Operation Restore(DiplomaticProposalState saved)
    {
        ValidateState(saved);
        return new(this, saved.Actor, saved.Other, saved.Proposal, saved.Call, saved);
    }
    public static void ValidateState(DiplomaticProposalState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Other is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.EndsAudience && (saved.Phase != DiplomaticProposalPhase.Completed || saved.Proposal is < 1 or > 5)
            || (saved.Phase == DiplomaticProposalPhase.Treaty) != (saved.Treaty is not null)
            || (saved.Phase == DiplomaticProposalPhase.Demand) != (saved.Demand is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == DiplomaticProposalPhase.Initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid diplomatic proposal checkpoint"); }
        if (saved.Treaty is { } treaty)
        {
            TreatyNegotiation.ValidateState(treaty);
            if (saved.Proposal is not (1 or 2) || treaty.Actor != saved.Actor || treaty.Other != saved.Other || treaty.Alliance != (saved.Proposal == 1)
                || treaty.Call != saved.Call + "/treaty" || treaty.Phase is TreatyNegotiationPhase.Initial or TreatyNegotiationPhase.Completed)
            { throw new ArgumentException("Invalid proposal treaty child"); }
        }
        if (saved.Demand is { } demand)
        {
            DiplomaticDemands.ValidateState(demand);
            if (demand.Actor != saved.Actor || demand.Other != saved.Other || demand.Proposal != saved.Proposal
                || demand.Call != saved.Call + "/demand" || demand.Phase is DiplomaticDemandPhase.Initial or DiplomaticDemandPhase.Completed)
            { throw new ArgumentException("Invalid proposal demand child"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => cancellation == null && !disposed && !faulted && !advancing
            && a is >= 0 and < EntityLimits.Civilizations && b is >= 0 and < EntityLimits.Civilizations
            && (treaty?.CanCapture ?? true) && (demand?.CanCapture ?? true);
        public DiplomaticProposalState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Diplomatic proposal has no checkpoint boundary"); }
            var saved = new DiplomaticProposalState(a, b, proposal, call, phase, EndsAudience, new(failures.Select(error => error.Message)))
            { Treaty = treaty?.Capture(), Demand = demand?.Capture() };
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(DiplomaticProposalState saved)
        {
            phase = saved.Phase;
            EndsAudience = saved.EndsAudience;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Treaty is { } retainedTreaty)
            {
                treaty = parent.Treaties.Restore(retainedTreaty);
                Pending = treaty.Pending is { } pending ? new DiplomaticProposalDecision.Treaty(pending) : null;
            }
            if (saved.Demand is { } retainedDemand)
            {
                demand = parent.Demands.Restore(retainedDemand);
                Pending = demand.Pending is { } pending ? new DiplomaticProposalDecision.Demand(pending) : null;
            }
        }
    }
}
