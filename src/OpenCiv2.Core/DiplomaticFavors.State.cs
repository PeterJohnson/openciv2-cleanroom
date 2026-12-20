using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum FavorPhase { Initial, Menu, Target, War, Exchange, FirstGrant, SecondGrant, Completed }
public sealed record DiplomaticFavorState(int Actor, int Other, MapPoint Focus, string Call, FavorPhase Phase,
    int Iteration, int? Target, OwnedList<string> PresentationFailures)
{
    public DiplomaticFavorDecision? Choice { get; init; }
    public DiplomaticTechnologyState? Exchange { get; init; }
    public ResearchGrantState? Grant { get; init; }
}
public sealed partial class DiplomaticFavors
{
    private static string GrantSuffix(FavorPhase phase) => phase switch
    {
        FavorPhase.FirstGrant => "/first",
        FavorPhase.SecondGrant => "/second",
        _ => throw new ArgumentException("Invalid favor grant phase")
    };
    public Operation Restore(DiplomaticFavorState saved)
    {
        ValidateState(saved);
        return new(this, saved.Actor, saved.Other, saved.Focus, saved.Call, saved);
    }
    public static void ValidateState(DiplomaticFavorState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Other is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase) || saved.Iteration < 0
            || saved.Target is < 1 or >= EntityLimits.Civilizations
            || (saved.Phase is FavorPhase.War or FavorPhase.FirstGrant or FavorPhase.SecondGrant) != saved.Target.HasValue
            || (saved.Phase == FavorPhase.Exchange) != (saved.Exchange is not null)
            || (saved.Phase is FavorPhase.FirstGrant or FavorPhase.SecondGrant) != (saved.Grant is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == FavorPhase.Initial && (saved.Iteration != 0 || saved.PresentationFailures.Count != 0))
        { throw new ArgumentException("Invalid diplomatic favor checkpoint"); }
        bool choice = saved.Choice switch
        {
            null => saved.Phase is FavorPhase.Initial or FavorPhase.Exchange or FavorPhase.FirstGrant or FavorPhase.SecondGrant or FavorPhase.Completed,
            DiplomaticFavorDecision.Menu menu => saved.Phase == FavorPhase.Menu && menu.Recipient == saved.Actor
                && ValidParty(menu.Partner) && menu.Partner.Civilization == saved.Other,
            DiplomaticFavorDecision.Target targets => saved.Phase == FavorPhase.Target && targets.Recipient == saved.Actor
                && targets.Options is not null && targets.Options.All(p => ValidParty(p) && p.Civilization > 0 && p.Civilization != saved.Actor && p.Civilization != saved.Other)
                && targets.Options.Select(p => p.Civilization).SequenceEqual(targets.Options.Select(p => p.Civilization).Distinct().Order()),
            DiplomaticFavorDecision.War war => saved.Phase == FavorPhase.War && war.Offer is { } offer && offer.Recipient == saved.Actor
                && ValidParty(offer.Partner) && offer.Partner.Civilization == saved.Other && ValidParty(offer.Target)
                && offer.Target.Civilization == saved.Target && (offer.Gold is { } gold
                    ? gold is >= 50 and <= 25000 && gold % 50 == 0 && offer.First is null && offer.Second is null
                    : ValidAdvance(offer.First) && ValidAdvance(offer.Second)),
            _ => false
        };
        if (!choice)
        { throw new ArgumentException("Invalid retained favor choice"); }
        string round = saved.Call + "/round-" + saved.Iteration;
        if (saved.Exchange is { } exchange)
        {
            DiplomaticTechnology.ValidateState(exchange);
            if (exchange.Actor != saved.Actor || exchange.Other != saved.Other || exchange.Focus != saved.Focus || exchange.Mode != 0
                || exchange.SelectionOnly || exchange.DirectSale || exchange.Call != round + "/exchange"
                || exchange.Phase is TechnologyPhase.Initial or TechnologyPhase.Completed)
            { throw new ArgumentException("Invalid favor exchange child"); }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Civilization != saved.Other || grant.Source != saved.Actor || grant.SkipPedia
                || grant.Call != round + GrantSuffix(saved.Phase) || grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Invalid favor grant child"); }
        }
        static bool ValidParty(DiplomaticParty? party) => party is not null && party.Civilization is >= 0 and < EntityLimits.Civilizations
            && party.Plural is not null && party.Adjective is not null;
        static bool ValidAdvance(ResearchOption? advance) => advance is not null && advance.Identity is >= 0 and < RuleLimits.Advances
            && advance.Name is not null && advance.FutureNumber is null && advance.Prerequisite is null && advance.PrerequisiteName is null;
    }
    public sealed partial class Operation
    {
        public bool CanCapture => declaration == null && !disposed && !faulted && !advancing
            && a is >= 0 and < EntityLimits.Civilizations && b is >= 0 and < EntityLimits.Civilizations
            && (exchange?.CanCapture ?? true) && (grant?.CanCapture ?? true);
        public DiplomaticFavorState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Favor has no checkpoint boundary"); }
            var saved = new DiplomaticFavorState(a, b, focus, call, phase, iteration, target, new(failures.Select(error => error.Message)))
            {
                Choice = phase is FavorPhase.Menu or FavorPhase.Target or FavorPhase.War ? Pending : null,
                Exchange = exchange?.Capture(),
                Grant = grant?.Capture()
            };
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(DiplomaticFavorState saved)
        {
            phase = saved.Phase;
            iteration = saved.Iteration;
            target = saved.Target;
            Pending = saved.Choice;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Exchange is { } retainedExchange)
            {
                exchange = parent.Technology.Restore(retainedExchange);
                Pending = exchange.Pending is { } pending ? new DiplomaticFavorDecision.Technology(pending) : null;
            }
            if (saved.Grant is { } retainedGrant)
            {
                grant = parent.Grants.Restore(retainedGrant);
                Pending = grant.Pending is { } pending ? new DiplomaticFavorDecision.Grant(pending) : null;
            }
        }
    }
}
