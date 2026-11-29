using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public enum TechnologyPhase { Initial, Survey, Emissary, ExchangeReply, SaleReply, SaleChild, Grant, Take, Completed }
public enum TechnologyGrantPurpose { None, Sale, Gift, Exchange }
public enum TechnologySaleReason { None, Medium, NotNow, Unavailable }
public sealed record DiplomaticTechnologyState(int Actor, int Other, int Mode, MapPoint Focus, string Call,
    bool SelectionOnly, bool DirectSale, TechnologyPhase Phase, bool Allied, int Iteration, TechnologySurvey? Survey,
    int Benefit, TechnologyGrantPurpose Purpose, TechnologySaleReason SaleReason, int? Result, OwnedList<string> PresentationFailures)
{
    public TechnologyNegotiationDecision? Offer { get; init; }
    public EmissaryReceptionState? Emissary { get; init; }
    public ResearchGrantState? Grant { get; init; }
    public CapturedTechnologyState? Captured { get; init; }
    public DiplomaticTechnologyState? Sale { get; init; }
}

public sealed partial class DiplomaticTechnology
{
    public Operation Restore(DiplomaticTechnologyState saved)
    {
        ValidateState(saved);
        return new(this, saved.Actor, saved.Other, saved.Mode, saved.Focus, saved.Call, saved.SelectionOnly, saved.DirectSale, saved);
    }
    public static void ValidateState(DiplomaticTechnologyState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Other is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase) || saved.Phase == TechnologyPhase.Survey
            || !Enum.IsDefined(saved.Purpose) || !Enum.IsDefined(saved.SaleReason)
            || (saved.Phase == TechnologyPhase.Emissary) != (saved.Emissary is not null)
            || (saved.Phase == TechnologyPhase.Grant) != (saved.Grant is not null)
            || (saved.Phase == TechnologyPhase.Take) != (saved.Captured is not null)
            || (saved.Phase == TechnologyPhase.SaleChild) != (saved.Sale is not null)
            || (saved.Phase is TechnologyPhase.ExchangeReply or TechnologyPhase.SaleReply) != (saved.Offer is not null)
            || (saved.Phase == TechnologyPhase.Grant) != (saved.Purpose != TechnologyGrantPurpose.None)
            || (saved.Phase == TechnologyPhase.SaleChild) != (saved.SaleReason != TechnologySaleReason.None)
            || (saved.Phase == TechnologyPhase.Initial) != (saved.Result is null)
            || saved.Phase is not (TechnologyPhase.Initial or TechnologyPhase.Completed) && saved.Result != 0
            || saved.Result is { } result && result != 0 && result != 1 && (saved.DirectSale || result != saved.Mode)
            || saved.SelectionOnly && saved.Phase is not (TechnologyPhase.Initial or TechnologyPhase.Completed)
            || saved.DirectSale && (saved.SelectionOnly || saved.Focus != default || saved.Allied || saved.Iteration != 0 || saved.Benefit != 0
                || saved.Survey is not null || saved.Phase is not (TechnologyPhase.Initial or TechnologyPhase.SaleReply or TechnologyPhase.Grant or TechnologyPhase.Completed)
                || saved.Phase == TechnologyPhase.Grant && saved.Purpose != TechnologyGrantPurpose.Sale)
            || !saved.DirectSale && (saved.Phase == TechnologyPhase.SaleReply || saved.Purpose == TechnologyGrantPurpose.Sale
                || (saved.Phase != TechnologyPhase.Initial) != (saved.Survey is not null))
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase == TechnologyPhase.Initial && (saved.Allied || saved.Iteration != 0 || saved.Benefit != 0 || saved.PresentationFailures.Count != 0))
        {
            throw new ArgumentException("Invalid diplomatic technology checkpoint");
        }

        if (saved.Survey is { } survey && (survey.ActorKnown is < 0 or > RuleLimits.Advances || survey.OtherKnown is < 0 or > RuleLimits.Advances
            || survey.BestScore < 0 || survey.SecondScore < 0 || survey.WantedScore < 0
            || survey.FirstKnown is < 0 or >= RuleLimits.Advances || survey.BlockingWonder is < 0 or >= RuleLimits.Wonders))
        {
            throw new ArgumentException("Invalid retained technology survey");
        }

        string round = saved.Call + "/round-" + saved.Iteration;
        if (saved.Emissary is { } emissary)
        {
            EmissaryReception.ValidateState(emissary);
            if (emissary.Actor != saved.Actor || emissary.Counterpart != saved.Other || emissary.Focus != saved.Focus
                || emissary.Call != round + "/emissary" || emissary.Accepted is not null || emissary.Pending is null)
            {
                throw new ArgumentException("Invalid exchange emissary child");
            }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            bool exchange = saved.Purpose == TechnologyGrantPurpose.Exchange;
            string grantCall = saved.Purpose == TechnologyGrantPurpose.Sale ? saved.Call + "/grant" : round + (exchange ? "/give" : "/gift");
            if (grant.Civilization != (exchange ? saved.Other : saved.Actor) || grant.Source != (exchange ? saved.Actor : saved.Other)
                || grant.SkipPedia || grant.Call != grantCall || grant.Phase == ResearchGrantPhase.Completed)
            {
                throw new ArgumentException("Invalid exchange grant child");
            }
        }
        if (saved.Captured is { } captured)
        {
            CapturedTechnology.ValidateState(captured);
            if (captured.Civilization != saved.Actor || captured.Victim != saved.Other || captured.Call != round + "/take"
                || captured.Phase is CapturedTechnologyPhase.Initial or CapturedTechnologyPhase.Completed)
            {
                throw new ArgumentException("Invalid exchange captured-technology child");
            }
        }
        if (saved.Sale is { } sale)
        {
            if (!sale.DirectSale || sale.Sale is not null || sale.Actor != saved.Actor || sale.Other != saved.Other || sale.Mode != saved.Mode
                || sale.Call != round + "/sale" || sale.Phase is TechnologyPhase.Initial or TechnologyPhase.Completed)
            {
                throw new ArgumentException("Invalid exchange sale child");
            }

            ValidateState(sale);
        }
        switch (saved.Offer)
        {
            case null:
                break;
            case TechnologyNegotiationDecision.Exchange exchange when saved.Phase == TechnologyPhase.ExchangeReply:
                var offer = exchange.Offer;
                if (offer is null || offer.Recipient != saved.Actor || !PartyValid(offer.Counterpart, saved.Other)
                    || !OptionValid(offer.Wanted) || !OptionValid(offer.Best) || offer.Alternative is not null && !OptionValid(offer.Alternative))
                {
                    throw new ArgumentException("Invalid retained exchange offer");
                }

                break;
            case TechnologyNegotiationDecision.Sale selling when saved.Phase == TechnologyPhase.SaleReply:
                var price = selling.Offer;
                if (price is null || price.Recipient != saved.Actor || !PartyValid(price.Counterpart, saved.Other)
                    || !OptionValid(price.Advance) || price.Price < 100 || price.Mode != saved.Mode)
                {
                    throw new ArgumentException("Invalid retained sale offer");
                }

                break;
            default:
                throw new ArgumentException("Invalid retained technology offer");
        }
        static bool PartyValid(DiplomaticParty? party, int civilization) => party is not null && party.Civilization == civilization
            && party.Plural is not null && party.Adjective is not null;
        static bool OptionValid(ResearchOption? option) => option is not null && option.Identity is >= 0 and < RuleLimits.Advances
            && option.Name is not null && option.FutureNumber is null && option.Prerequisite is null && option.PrerequisiteName is null;
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && phase != TechnologyPhase.Survey
            && actor is >= 0 and < EntityLimits.Civilizations && other is >= 0 and < EntityLimits.Civilizations
            && (reception?.CanCapture ?? true) && (grant?.CanCapture ?? true) && (take?.CanCapture ?? true) && (sale?.CanCapture ?? true);
        public DiplomaticTechnologyState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            {
                throw new InvalidOperationException("Diplomatic technology has no checkpoint boundary");
            }

            var saved = new DiplomaticTechnologyState(actor, other, mode, focus, call, selectionOnly, directSale, phase,
                allied, iteration, survey, benefit, purpose, saleReason, Result, new(failures.Select(error => error.Message)))
            {
                Offer = phase is TechnologyPhase.ExchangeReply or TechnologyPhase.SaleReply ? Pending : null,
                Emissary = reception?.Capture(),
                Grant = grant?.Capture(),
                Captured = take?.Capture(),
                Sale = sale?.Capture()
            };
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(DiplomaticTechnologyState saved)
        {
            phase = saved.Phase;
            allied = saved.Allied;
            iteration = saved.Iteration;
            survey = saved.Survey;
            benefit = saved.Benefit;
            purpose = saved.Purpose;
            saleReason = saved.SaleReason;
            Result = saved.Result;
            Pending = saved.Offer;
            failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
            if (saved.Emissary is { } received)
            { reception = parent.Emissaries.Restore(received); Pending = new TechnologyNegotiationDecision.Emissary(reception.Pending!); }
            if (saved.Grant is { } given)
            { grant = parent.Grants.Restore(given); Pending = grant.Pending is { } pending ? new TechnologyNegotiationDecision.Grant(pending) : null; }
            if (saved.Captured is { } taking)
            { take = parent.Captured.Restore(taking); Pending = take.Pending is { } pending ? new TechnologyNegotiationDecision.Captured(pending) : null; }
            if (saved.Sale is { } selling)
            { sale = parent.Restore(selling); Pending = sale.Pending; }
        }
    }
}
