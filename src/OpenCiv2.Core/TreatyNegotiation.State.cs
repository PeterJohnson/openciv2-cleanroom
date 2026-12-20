using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;

namespace OpenCiv2.Core;

public enum TreatyNegotiationPhase { Initial, Technology, Grant, GoldOffer, Gold, SolidarityOffer, Solidarity, Agreement, Completed }
public sealed record TreatyNegotiationState(int Actor, int Other, bool Alliance, string Call, TreatyNegotiationPhase Phase,
    AllianceReasons AllianceReasons, PeaceReasons PeaceReasons, bool Willing, bool Paid, bool EndsAudience, OwnedList<string> PresentationFailures)
{
    public TreatyNegotiationDecision? Offer { get; init; }
    public ResearchGrantState? Grant { get; init; }
}
public sealed partial class TreatyNegotiation
{
    private static bool CheckpointPhase(TreatyNegotiationPhase phase) => phase is TreatyNegotiationPhase.Initial
        or TreatyNegotiationPhase.Technology or TreatyNegotiationPhase.Grant or TreatyNegotiationPhase.Gold
        or TreatyNegotiationPhase.Solidarity or TreatyNegotiationPhase.Completed;
    public Operation Restore(TreatyNegotiationState saved)
    {
        ValidateState(saved);
        return new(this, saved.Actor, saved.Other, saved.Alliance, saved.Call, saved);
    }
    public static void ValidateState(TreatyNegotiationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Other is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !CheckpointPhase(saved.Phase)
            || ((int)saved.AllianceReasons & ~7) != 0 || ((int)saved.PeaceReasons & ~15) != 0
            || (saved.Alliance ? saved.PeaceReasons != PeaceReasons.None : saved.AllianceReasons != AllianceReasons.None)
            || !saved.Alliance && saved.Willing != (saved.PeaceReasons != PeaceReasons.None)
            || saved.Phase is not (TreatyNegotiationPhase.Initial or TreatyNegotiationPhase.Completed) && !saved.Willing
            || saved.EndsAudience && (saved.Phase != TreatyNegotiationPhase.Completed || saved.Paid || !saved.Willing)
            || (saved.Phase == TreatyNegotiationPhase.Grant) != (saved.Grant is not null)
            || saved.Phase == TreatyNegotiationPhase.Grant && !saved.Paid
            || saved.Phase is TreatyNegotiationPhase.Technology or TreatyNegotiationPhase.Gold && saved.Paid
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == TreatyNegotiationPhase.Initial && (saved.Willing || saved.Paid || saved.AllianceReasons != AllianceReasons.None
                || saved.PeaceReasons != PeaceReasons.None || saved.PresentationFailures.Count != 0))
        { throw new ArgumentException("Invalid treaty negotiation checkpoint"); }
        bool offer = saved.Offer switch
        {
            null => saved.Phase is TreatyNegotiationPhase.Initial or TreatyNegotiationPhase.Grant or TreatyNegotiationPhase.Completed,
            TreatyNegotiationDecision.Technology t => saved.Phase == TreatyNegotiationPhase.Technology && t.Recipient == saved.Actor
                && ValidParty(t.Partner) && t.Partner.Civilization == saved.Other && t.Alliance == saved.Alliance && t.Variant is 0 or 1
                && t.Advance is { Identity: > 0 and < RuleLimits.Advances, Name: not null, FutureNumber: null, Prerequisite: null, PrerequisiteName: null },
            TreatyNegotiationDecision.Gold g => saved.Phase == TreatyNegotiationPhase.Gold && g.Recipient == saved.Actor
                && ValidParty(g.Partner) && g.Partner.Civilization == saved.Other && g.Alliance == saved.Alliance && g.Variant is 0 or 1
                && g.Price > 0,
            TreatyNegotiationDecision.Solidarity s => saved.Phase == TreatyNegotiationPhase.Solidarity && s.Recipient == saved.Actor
                && ValidParty(s.Partner) && s.Partner.Civilization == saved.Other && s.Alliance == saved.Alliance && ValidParty(s.Target) && s.Target.Civilization > 0,
            _ => false
        };
        if (!offer)
        { throw new ArgumentException("Invalid retained treaty offer"); }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Civilization != saved.Other || grant.Source != saved.Actor || grant.SkipPedia
                || grant.Call != saved.Call + "/technology" || grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Invalid treaty negotiation grant child"); }
        }
        static bool ValidParty(DiplomaticParty? party) => party is not null && party.Civilization is >= 0 and < EntityLimits.Civilizations
            && party.Plural is not null && party.Adjective is not null;
    }
    public sealed partial class Operation
    {
        public bool CanCapture => declaration == null && !disposed && !faulted && !advancing && CheckpointPhase(phase)
            && a is >= 0 and < EntityLimits.Civilizations && b is >= 0 and < EntityLimits.Civilizations && (grant?.CanCapture ?? true);
        public TreatyNegotiationState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Treaty negotiation has no checkpoint boundary"); }
            var saved = new TreatyNegotiationState(a, b, alliance, call, phase, allianceReasons, peaceReasons, willing, paid, EndsAudience,
                new(failures.Select(error => error.Message)))
            {
                Offer = phase is TreatyNegotiationPhase.Technology or TreatyNegotiationPhase.Gold or TreatyNegotiationPhase.Solidarity ? Pending : null,
                Grant = grant?.Capture()
            };
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(TreatyNegotiationState saved)
        {
            phase = saved.Phase;
            allianceReasons = saved.AllianceReasons;
            peaceReasons = saved.PeaceReasons;
            willing = saved.Willing;
            paid = saved.Paid;
            EndsAudience = saved.EndsAudience;
            Pending = saved.Offer;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Grant is { } child)
            {
                grant = parent.Grants.Restore(child);
                Pending = grant.Pending is { } pending ? new TreatyNegotiationDecision.Grant(pending) : null;
            }
        }
    }
}
