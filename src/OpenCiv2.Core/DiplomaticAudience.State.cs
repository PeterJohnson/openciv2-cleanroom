using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public enum AudiencePhase
{
    Initial, Permission, Setup, Emissary, AfterOpeningEmissary, Exchange,
    WarRequest, WarOffer, WarReply, AllianceRequests, TributeRequest, TributeOffer, TributeReply,
    TechnologyRequest, TechnologyOffer, TechnologyReply, Grant, AfterTechnologyGrant,
    SecondTechnologyReply, AfterSecondGrant, TechnologyPaid, Threats, AfterDismiss,
    AfterProvoke, AfterRid, AfterSuppressed, Treaties, Conversation, Completed
}
public readonly record struct AudienceProgress(bool DeclaredWar, bool Paid, bool Propose, bool Hostile,
    bool TechGap, bool NoContact, bool EmissarySent, bool Ended, bool Stop, bool Accepted);
/// <summary>Owned audience locals and supported private choice. The matching world/RNG image
/// retains the live diplomacy workspace. Unsupported nested children remain guarded.</summary>
public sealed record DiplomaticAudienceState(int Actor, int Other, bool PlayerInitiated, MapPoint Focus,
    string Call, AudiencePhase Phase, AudienceProgress Progress, bool ScenarioDenied, OwnedList<string> PresentationFailures)
{
    public AudiencePhase ResumePhase { get; init; }
    public ScenarioPermissionState? Permission { get; init; }
    public EmissaryReceptionState? Emissary { get; init; }
    public ResearchGrantState? Grant { get; init; }
    public AudienceOffer? Offer { get; init; }
    public DiplomaticTechnologyState? Exchange { get; init; }
    public OpeningTreatyState? Opening { get; init; }
    public DiplomaticConversationState? Conversation { get; init; }
}

public sealed partial class DiplomaticAudience
{
    private static bool CheckpointPhase(AudiencePhase phase) => phase is AudiencePhase.Initial or AudiencePhase.Permission
        or AudiencePhase.Emissary or AudiencePhase.WarReply or AudiencePhase.TributeReply or AudiencePhase.TechnologyReply
        or AudiencePhase.SecondTechnologyReply or AudiencePhase.Grant or AudiencePhase.Exchange or AudiencePhase.Treaties
        or AudiencePhase.Conversation or AudiencePhase.Completed;
    private static string EmissarySuffix(AudiencePhase next) => next switch
    {
        AudiencePhase.AfterOpeningEmissary => "/emissary",
        AudiencePhase.WarOffer => "/war-emissary",
        AudiencePhase.TributeOffer => "/tribute-emissary",
        AudiencePhase.TechnologyOffer => "/technology-emissary",
        AudiencePhase.AfterDismiss => "/dismiss-emissary",
        AudiencePhase.AfterProvoke => "/provoke-emissary",
        AudiencePhase.AfterRid => "/rid-emissary",
        AudiencePhase.AfterSuppressed => "/suppressed-emissary",
        _ => throw new ArgumentException("Invalid audience emissary return stage")
    };
    private static string GrantSuffix(AudiencePhase next) => next switch
    {
        AudiencePhase.AfterTechnologyGrant => "/technology",
        AudiencePhase.AfterSecondGrant => "/second-technology",
        _ => throw new ArgumentException("Invalid audience grant return stage")
    };
    private static AudienceOfferKind? OfferKind(AudiencePhase phase) => phase switch
    {
        AudiencePhase.WarReply => AudienceOfferKind.JoinWar,
        AudiencePhase.TributeReply => AudienceOfferKind.Tribute,
        AudiencePhase.TechnologyReply => AudienceOfferKind.Technology,
        AudiencePhase.SecondTechnologyReply => AudienceOfferKind.OverABarrel,
        _ => null
    };
    public Operation Restore(DiplomaticAudienceState saved)
    {
        ValidateState(saved);
        if (saved.Permission is not null && retainedEvents is null)
        {
            throw new ArgumentException("Audience restoration requires retained scenario actions");
        }

        return new(this, saved.Actor, saved.Other, saved.PlayerInitiated, saved.Focus, saved.Call, saved);
    }
    public static void ValidateState(DiplomaticAudienceState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Other is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !CheckpointPhase(saved.Phase)
            || (saved.Phase == AudiencePhase.Permission) != (saved.Permission is not null)
            || (saved.Phase == AudiencePhase.Emissary) != (saved.Emissary is not null)
            || (saved.Phase == AudiencePhase.Grant) != (saved.Grant is not null)
            || (saved.Phase == AudiencePhase.Exchange) != (saved.Exchange is not null)
            || (saved.Phase == AudiencePhase.Treaties) != (saved.Opening is not null)
            || (saved.Phase == AudiencePhase.Conversation) != (saved.Conversation is not null)
            || OfferKind(saved.Phase).HasValue != (saved.Offer is not null)
            || saved.Phase is not (AudiencePhase.Emissary or AudiencePhase.Grant) && saved.ResumePhase != AudiencePhase.Initial
            || saved.ScenarioDenied && (saved.Phase != AudiencePhase.Completed || saved.Progress != default)
            || saved.Phase is AudiencePhase.Initial or AudiencePhase.Permission && saved.Progress != default
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase is AudiencePhase.Initial or AudiencePhase.Permission && saved.PresentationFailures.Count != 0)
        {
            throw new ArgumentException("Invalid audience checkpoint");
        }

        if (saved.Permission is { } permission)
        {
            ScenarioPermissionActions.ValidateState(permission);
            if (permission.First != saved.Actor || permission.Second != saved.Other || permission.Schism
                || permission.Call != saved.Call + "/permission" || permission.Allowed is not null || permission.Dispatch is null)
            {
                throw new ArgumentException("Invalid audience permission child");
            }
        }
        if (saved.Emissary is { } emissary)
        {
            EmissaryReception.ValidateState(emissary);
            if (emissary.Actor != saved.Actor || emissary.Counterpart != saved.Other || emissary.Focus != saved.Focus
                || emissary.Call != saved.Call + EmissarySuffix(saved.ResumePhase) || emissary.Accepted is not null || emissary.Pending is null)
            {
                throw new ArgumentException("Invalid audience emissary child");
            }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Civilization != saved.Other || grant.Source != saved.Actor || grant.SkipPedia
                || grant.Call != saved.Call + GrantSuffix(saved.ResumePhase) || grant.Phase == ResearchGrantPhase.Completed)
            {
                throw new ArgumentException("Invalid audience grant child");
            }
        }
        if (saved.Exchange is { } exchange)
        {
            DiplomaticTechnology.ValidateState(exchange);
            if (exchange.Actor != saved.Actor || exchange.Other != saved.Other || exchange.Mode != 1
                || exchange.Focus != saved.Focus || exchange.Call != saved.Call + "/exchange" || exchange.DirectSale || exchange.SelectionOnly
                || exchange.Phase is TechnologyPhase.Initial or TechnologyPhase.Completed)
            {
                throw new ArgumentException("Invalid audience exchange child");
            }
        }
        if (saved.Opening is { } opening)
        {
            OpeningTreaties.ValidateState(opening);
            if (saved.Progress.Stop || opening.Actor != saved.Actor || opening.Other != saved.Other || opening.Focus != saved.Focus
                || opening.Call != saved.Call + "/treaties" || opening.Phase is OpeningTreatyPhase.Initial or OpeningTreatyPhase.Completed
                || opening.Inputs != new OpeningTreatyInputs(saved.Progress.DeclaredWar, saved.Progress.Paid, saved.Progress.NoContact, saved.Progress.Hostile))
            { throw new ArgumentException("Invalid audience opening treaty child"); }
        }
        if (saved.Conversation is { } conversation)
        {
            DiplomaticConversation.ValidateState(conversation);
            var conclusion = conversation.Opening;
            if (conversation.Actor != saved.Actor || conversation.Other != saved.Other || conversation.PlayerInitiated != saved.PlayerInitiated
                || conversation.CleanupOnly != saved.Progress.Stop || conversation.Focus != (saved.Progress.Stop ? null : saved.Focus)
                || conversation.Call != saved.Call + "/conversation" || conversation.Phase is ConversationPhase.Initial or ConversationPhase.Completed
                || conclusion.Paid != saved.Progress.Paid || conclusion.NoContact != saved.Progress.NoContact || conclusion.Hostile != saved.Progress.Hostile
                || conclusion.EmissarySent != saved.Progress.EmissarySent || conclusion.Ended != saved.Progress.Ended)
            { throw new ArgumentException("Invalid audience conversation child"); }
        }
        if (saved.Offer is { } offer)
        {
            if (offer.Kind != OfferKind(saved.Phase) || offer.Recipient != saved.Actor || !ValidParty(offer.Partner)
                || offer.Partner.Civilization != saved.Other || offer.Reaction != (offer.Kind == AudienceOfferKind.JoinWar ? 0 : 4)
                || (offer.Kind == AudienceOfferKind.JoinWar) != (offer.Target is not null)
                || offer.Target is not null && !ValidParty(offer.Target)
                || offer.Advance is not null && (offer.Kind is not (AudienceOfferKind.Technology or AudienceOfferKind.OverABarrel)
                    || offer.Advance.Identity is < 0 or >= RuleLimits.Advances || offer.Advance.Name is null
                    || offer.Advance.FutureNumber is not null || offer.Advance.Prerequisite is not null || offer.Advance.PrerequisiteName is not null))
            {
                throw new ArgumentException("Invalid retained audience offer");
            }
        }
        static bool ValidParty(DiplomaticParty? party) => party is not null && party.Civilization is >= 0 and < EntityLimits.Civilizations
            && party.Plural is not null && party.Adjective is not null;
    }
    public sealed partial class Operation
    {
        public bool CanCapture => declaration == null && dismissal == null && !disposed && !faulted && !advancing && CheckpointPhase(phase)
            && a is >= 0 and < EntityLimits.Civilizations && b is >= 0 and < EntityLimits.Civilizations
            && (permission?.CanCapture ?? true) && (emissary?.CanCapture ?? true) && (grant?.CanCapture ?? true) && (exchange?.CanCapture ?? true)
            && (opening?.CanCapture ?? true) && (conversation?.CanCapture ?? true);
        private AudienceProgress Progress => new(DeclaredWar, Paid, Propose, Hostile, TechGap, NoContact, EmissarySent, Ended, Stop, Accepted);
        public DiplomaticAudienceState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            {
                throw new InvalidOperationException("Audience has no supported checkpoint boundary");
            }

            return new(a, b, player, focus, call, phase, Progress, ScenarioDenied, new(failures.Select(error => error.Message)))
            {
                ResumePhase = resumePhase,
                Permission = permission?.Capture(),
                Emissary = emissary?.Capture(),
                Grant = grant?.Capture(),
                Offer = (Pending as DiplomaticAudienceDecision.Offer)?.Value,
                Exchange = exchange?.Capture(),
                Opening = opening?.Capture(),
                Conversation = conversation?.Capture()
            };
        }
        private void RestoreSaved(DiplomaticAudienceState saved)
        {
            phase = saved.Phase;
            resumePhase = saved.ResumePhase;
            ScenarioDenied = saved.ScenarioDenied;
            var progress = saved.Progress;
            DeclaredWar = progress.DeclaredWar;
            Paid = progress.Paid;
            Propose = progress.Propose;
            Hostile = progress.Hostile;
            TechGap = progress.TechGap;
            NoContact = progress.NoContact;
            EmissarySent = progress.EmissarySent;
            Ended = progress.Ended;
            Stop = progress.Stop;
            Accepted = progress.Accepted;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Permission is { } retainedPermission)
            {
                permission = parent.retainedEvents!.Restore(retainedPermission);
                Pending = permission.Pending is { } pending ? new DiplomaticAudienceDecision.Scenario(pending) : null;
            }
            if (saved.Emissary is { } retainedEmissary)
            {
                emissary = parent.Emissaries.Restore(retainedEmissary);
                Pending = new DiplomaticAudienceDecision.Emissary(emissary.Pending!);
            }
            if (saved.Grant is { } retainedGrant)
            {
                grant = parent.Grants.Restore(retainedGrant);
                Pending = grant.Pending is { } pending ? new DiplomaticAudienceDecision.Grant(pending) : null;
            }
            if (saved.Exchange is { } retainedExchange)
            {
                exchange = parent.Technology.Restore(retainedExchange);
                Pending = exchange.Pending is { } pending ? new DiplomaticAudienceDecision.Technology(pending) : null;
            }
            if (saved.Opening is { } retainedOpening)
            {
                opening = parent.Treaties.Restore(retainedOpening);
                Pending = opening.Pending is { } pending ? new DiplomaticAudienceDecision.Treaty(pending) : null;
            }
            if (saved.Conversation is { } retainedConversation)
            {
                conversation = parent.Conversation.Restore(retainedConversation);
                Pending = conversation.Pending is { } pending ? new DiplomaticAudienceDecision.Conversation(pending) : null;
            }
            if (saved.Offer is { } offer)
            {
                Pending = new DiplomaticAudienceDecision.Offer(offer);
            }
        }
    }
}
