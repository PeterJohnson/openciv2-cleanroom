using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public enum OpeningTreatyPhase
{
    Initial, Emissary, AllianceOffer, AllianceReply, SolidarityReply,
    Ceasefire, CeasefireOffer, CeasefireReply, TechnologyReply, Cash, GoldReply,
    Grovel, GrovelReply, GrovelScan, Grant, ConcessionAccepted,
    Peace, PeaceOffer, PeaceReply, PeaceGoldReply, Completed
}
/// <summary>V05 §6 retained offer and actual child continuation. The matching world/RNG
/// owns live treaty, treasury and diplomacy workspace reads.</summary>
public sealed record OpeningTreatyState(int Actor, int Other, MapPoint? Focus, OpeningTreatyInputs Inputs,
    string Call, OpeningTreatyPhase Phase, OpeningTreatyResult Progress, OwnedList<string> PresentationFailures)
{
    public OpeningTreatyPhase ResumePhase { get; init; }
    public int NextAdvance { get; init; }
    public OpeningTreatyOffer? Offer { get; init; }
    public EmissaryReceptionState? Emissary { get; init; }
    public ResearchGrantState? Grant { get; init; }
}

public sealed partial class OpeningTreaties
{
    private static bool CheckpointPhase(OpeningTreatyPhase phase) => phase is OpeningTreatyPhase.Initial
        or OpeningTreatyPhase.Emissary or OpeningTreatyPhase.AllianceReply or OpeningTreatyPhase.SolidarityReply
        or OpeningTreatyPhase.CeasefireReply or OpeningTreatyPhase.TechnologyReply or OpeningTreatyPhase.GoldReply
        or OpeningTreatyPhase.GrovelReply or OpeningTreatyPhase.Grant or OpeningTreatyPhase.PeaceReply
        or OpeningTreatyPhase.PeaceGoldReply or OpeningTreatyPhase.Completed;
    private static string EmissarySuffix(OpeningTreatyPhase next) => next switch
    {
        OpeningTreatyPhase.AllianceOffer => "/alliance-emissary",
        OpeningTreatyPhase.CeasefireOffer => "/ceasefire-emissary",
        OpeningTreatyPhase.PeaceOffer => "/peace-emissary",
        _ => throw new ArgumentException("Invalid opening emissary return stage")
    };
    private static bool OfferPhase(OpeningTreatyPhase phase) => phase is OpeningTreatyPhase.AllianceReply
        or OpeningTreatyPhase.SolidarityReply or OpeningTreatyPhase.CeasefireReply or OpeningTreatyPhase.TechnologyReply
        or OpeningTreatyPhase.GoldReply or OpeningTreatyPhase.GrovelReply or OpeningTreatyPhase.PeaceReply or OpeningTreatyPhase.PeaceGoldReply;
    public Operation Restore(OpeningTreatyState saved)
    {
        ValidateState(saved);
        return new(this, saved.Actor, saved.Other, saved.Focus, saved.Inputs, saved.Call, saved);
    }
    public static void ValidateState(OpeningTreatyState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool grovel = saved.Phase == OpeningTreatyPhase.Grant && saved.ResumePhase == OpeningTreatyPhase.GrovelScan;
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Other is < 0 or >= EntityLimits.Civilizations
            || saved.Inputs is null || string.IsNullOrEmpty(saved.Call) || !CheckpointPhase(saved.Phase)
            || saved.Progress is null || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || (saved.Phase == OpeningTreatyPhase.Emissary) != (saved.Emissary is not null)
            || (saved.Phase == OpeningTreatyPhase.Grant) != (saved.Grant is not null)
            || OfferPhase(saved.Phase) != (saved.Offer is not null)
            || saved.Phase is not (OpeningTreatyPhase.Emissary or OpeningTreatyPhase.Grant) && saved.ResumePhase != OpeningTreatyPhase.Initial
            || (grovel ? saved.NextAdvance is < 1 or > RuleLimits.Advances || !saved.Progress.Conceded : saved.NextAdvance != 0)
            || saved.Progress.EndsAudience && saved.Phase != OpeningTreatyPhase.Completed
            || saved.Phase == OpeningTreatyPhase.Initial && (saved.Progress != new OpeningTreatyResult(false, false, false, false)
                || saved.PresentationFailures.Count != 0))
        { throw new ArgumentException("Invalid opening treaty checkpoint"); }
        if (saved.Emissary is { } emissary)
        {
            EmissaryReception.ValidateState(emissary);
            if (emissary.Actor != saved.Actor || emissary.Counterpart != saved.Other || emissary.Focus != saved.Focus
                || emissary.Call != saved.Call + EmissarySuffix(saved.ResumePhase) || emissary.Accepted is not null || emissary.Pending is null)
            { throw new ArgumentException("Invalid opening emissary child"); }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (saved.ResumePhase is not (OpeningTreatyPhase.ConcessionAccepted or OpeningTreatyPhase.GrovelScan)
                || grant.Civilization != saved.Actor || grant.Source != saved.Other || grant.SkipPedia
                || grant.Call != saved.Call + (grovel ? "/grovel/" + (saved.NextAdvance - 1) : "/concession")
                || grovel && grant.Advance != saved.NextAdvance - 1 || grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Invalid opening grant child"); }
        }
        if (saved.Offer is { } offer)
        {
            bool kind = saved.Phase switch
            {
                OpeningTreatyPhase.AllianceReply => offer.Kind == OpeningTreatyOfferKind.Alliance,
                OpeningTreatyPhase.SolidarityReply => offer.Kind == OpeningTreatyOfferKind.Solidarity,
                OpeningTreatyPhase.CeasefireReply => saved.Inputs.Paid ? offer.Kind == OpeningTreatyOfferKind.GrantCease
                    : saved.Inputs.Hostile ? offer.Kind == OpeningTreatyOfferKind.WallCease
                    : offer.Kind is OpeningTreatyOfferKind.WallCease or OpeningTreatyOfferKind.Ceasefire,
                OpeningTreatyPhase.TechnologyReply => offer.Kind == OpeningTreatyOfferKind.Technology,
                OpeningTreatyPhase.GoldReply => offer.Kind == OpeningTreatyOfferKind.Gold,
                OpeningTreatyPhase.GrovelReply => offer.Kind == OpeningTreatyOfferKind.Grovel,
                OpeningTreatyPhase.PeaceReply => offer.Kind == OpeningTreatyOfferKind.Peace,
                OpeningTreatyPhase.PeaceGoldReply => offer.Kind == OpeningTreatyOfferKind.GoldForPeace,
                _ => false
            };
            int reaction = offer.Kind switch
            {
                OpeningTreatyOfferKind.Solidarity => 3,
                OpeningTreatyOfferKind.Technology or OpeningTreatyOfferKind.Gold or OpeningTreatyOfferKind.Grovel => 4,
                _ => 0
            };
            if (!kind || offer.Recipient != saved.Actor || !ValidParty(offer.Partner) || offer.Partner.Civilization != saved.Other
                || offer.Reaction != reaction || (offer.Kind == OpeningTreatyOfferKind.Solidarity) != (offer.Target is not null)
                || offer.Target is not null && !ValidParty(offer.Target)
                || (offer.Kind == OpeningTreatyOfferKind.Technology) != (offer.Advance is not null)
                || offer.Advance is { } advance && (advance.Identity is < 0 or >= RuleLimits.Advances || advance.Name is null
                    || advance.FutureNumber is not null || advance.Prerequisite is not null || advance.PrerequisiteName is not null)
                || (offer.Kind is OpeningTreatyOfferKind.Gold or OpeningTreatyOfferKind.GoldForPeace ? offer.Gold == 0
                    : offer.Kind != OpeningTreatyOfferKind.Grovel && offer.Gold != 0))
            { throw new ArgumentException("Invalid retained opening treaty offer"); }
        }
        static bool ValidParty(DiplomaticParty? party) => party is not null && party.Civilization is >= 0 and < EntityLimits.Civilizations
            && party.Plural is not null && party.Adjective is not null;
    }
    public sealed partial class Operation
    {
        public bool CanCapture => declaration == null && !disposed && !faulted && !advancing && CheckpointPhase(phase)
            && a is >= 0 and < EntityLimits.Civilizations && b is >= 0 and < EntityLimits.Civilizations
            && (emissary?.CanCapture ?? true) && (grant?.CanCapture ?? true);
        public OpeningTreatyState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Opening treaty has no checkpoint boundary"); }
            var saved = new OpeningTreatyState(a, b, focus, inputs, call, phase, Progress, new(failures.Select(error => error.Message)))
            {
                ResumePhase = resumePhase,
                NextAdvance = nextAdvance,
                Offer = (Pending as OpeningTreatyDecision.Offer)?.Value,
                Emissary = emissary?.Capture(),
                Grant = grant?.Capture()
            };
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(OpeningTreatyState saved)
        {
            phase = saved.Phase;
            resumePhase = saved.ResumePhase;
            nextAdvance = saved.NextAdvance;
            treatyMade = saved.Progress.TreatyMade;
            conceded = saved.Progress.Conceded;
            senateBlocked = saved.Progress.SenateBlocked;
            endsAudience = saved.Progress.EndsAudience;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Emissary is { } received)
            {
                emissary = parent.Emissaries.Restore(received);
                Pending = new OpeningTreatyDecision.Emissary(emissary.Pending!);
            }
            if (saved.Grant is { } granted)
            {
                grant = parent.Grants.Restore(granted);
                Pending = grant.Pending is { } pending ? new OpeningTreatyDecision.Grant(pending) : null;
            }
            if (saved.Offer is { } offer)
            { Pending = new OpeningTreatyDecision.Offer(offer); }
        }
    }
}
