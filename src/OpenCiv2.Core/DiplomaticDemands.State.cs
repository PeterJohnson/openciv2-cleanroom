using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum DiplomaticDemandPhase { Initial, Exchange, Grant, Completed }
public sealed record DiplomaticDemandState(int Actor, int Other, int Proposal, string Call, DiplomaticDemandPhase Phase,
    int Moved, bool EndsAudience, OwnedList<string> PresentationFailures)
{
    public DiplomaticTechnologyState? Exchange { get; init; }
    public ResearchGrantState? Grant { get; init; }
}
public sealed partial class DiplomaticDemands
{
    public Operation Restore(DiplomaticDemandState saved)
    {
        ValidateState(saved);
        return new(this, saved.Actor, saved.Other, saved.Proposal, saved.Call, saved);
    }
    public static void ValidateState(DiplomaticDemandState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Other is < 0 or >= EntityLimits.Civilizations
            || saved.Proposal is < 3 or > 5 || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.Moved < 0 || saved.Phase != DiplomaticDemandPhase.Exchange && saved.Moved != 0
            || saved.EndsAudience && saved.Phase != DiplomaticDemandPhase.Completed
            || (saved.Phase == DiplomaticDemandPhase.Exchange) != (saved.Exchange is not null)
            || (saved.Phase == DiplomaticDemandPhase.Grant) != (saved.Grant is not null)
            || saved.Proposal == 5 && (saved.Phase == DiplomaticDemandPhase.Grant || saved.Moved != 0)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == DiplomaticDemandPhase.Initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid diplomatic demand checkpoint"); }
        if (saved.Exchange is { } exchange)
        {
            DiplomaticTechnology.ValidateState(exchange);
            if (exchange.Actor != saved.Actor || exchange.Other != saved.Other || exchange.Focus != default || exchange.Mode is not (2 or 3)
                || exchange.SelectionOnly || exchange.DirectSale || exchange.Call != saved.Call + "/exchange"
                || exchange.Phase is TechnologyPhase.Initial or TechnologyPhase.Completed)
            { throw new ArgumentException("Invalid demand exchange child"); }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Civilization != saved.Actor || grant.Source != saved.Other || grant.SkipPedia
                || grant.Call != saved.Call + "/grant" || grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Invalid demand grant child"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => resolution == null && !disposed && !faulted && !advancing
            && a is >= 0 and < EntityLimits.Civilizations && b is >= 0 and < EntityLimits.Civilizations
            && (exchange?.CanCapture ?? true) && (grant?.CanCapture ?? true);
        public DiplomaticDemandState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Diplomatic demand has no checkpoint boundary"); }
            var saved = new DiplomaticDemandState(a, b, proposal, call, phase, moved, EndsAudience, new(failures.Select(error => error.Message)))
            { Exchange = exchange?.Capture(), Grant = grant?.Capture() };
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(DiplomaticDemandState saved)
        {
            phase = saved.Phase;
            moved = saved.Moved;
            EndsAudience = saved.EndsAudience;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Exchange is { } retainedExchange)
            {
                exchange = parent.Technology.Restore(retainedExchange);
                Pending = exchange.Pending is { } pending ? new DiplomaticDemandDecision.Technology(pending) : null;
            }
            if (saved.Grant is { } retainedGrant)
            {
                grant = parent.Grants.Restore(retainedGrant);
                Pending = grant.Pending is { } pending ? new DiplomaticDemandDecision.Grant(pending) : null;
            }
        }
    }
}
