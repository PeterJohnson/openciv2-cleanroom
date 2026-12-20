using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public enum GiftPhase { Initial, Menu, Technology, Gold, City, Unit, Grant, Completed }
public enum GiftGrantPurpose { None, Technology, Breakthrough }
public sealed record DiplomaticGiftState(int Actor, int Other, string Call, GiftPhase Phase,
    OwnedList<string> PresentationFailures)
{
    public DiplomaticGiftDecision? Choice { get; init; }
    public CitySlot? Source { get; init; }
    public CitySlot? Target { get; init; }
    public GiftGrantPurpose Purpose { get; init; }
    public int Benefit { get; init; }
    public ResearchGrantState? Grant { get; init; }
}
public sealed partial class DiplomaticGifts
{
    private static string GrantSuffix(GiftGrantPurpose purpose) => purpose switch
    {
        GiftGrantPurpose.Technology => "/technology",
        GiftGrantPurpose.Breakthrough => "/breakthrough",
        _ => throw new ArgumentException("Invalid gift grant purpose")
    };
    public Operation Restore(DiplomaticGiftState saved)
    {
        ValidateState(saved);
        return new(this, saved.Actor, saved.Other, saved.Call, saved);
    }
    public static void ValidateState(DiplomaticGiftState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Other is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase) || !Enum.IsDefined(saved.Purpose)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == GiftPhase.Initial && saved.PresentationFailures.Count != 0
            || (saved.Phase == GiftPhase.Unit) != saved.Source.HasValue || (saved.Phase == GiftPhase.Unit) != saved.Target.HasValue
            || saved.Source is { } source && source.Value >= EntityLimits.Cities || saved.Target is { } target && target.Value >= EntityLimits.Cities
            || (saved.Phase == GiftPhase.Grant) != (saved.Grant is not null)
            || (saved.Phase == GiftPhase.Grant) != (saved.Purpose != GiftGrantPurpose.None)
            || saved.Purpose != GiftGrantPurpose.Technology && saved.Benefit != 0)
        { throw new ArgumentException("Invalid diplomatic gift checkpoint"); }
        bool choice = saved.Choice switch
        {
            null => saved.Phase is GiftPhase.Initial or GiftPhase.Grant or GiftPhase.Completed,
            DiplomaticGiftDecision.Menu menu => saved.Phase == GiftPhase.Menu && menu.Recipient == saved.Actor
                && ValidParty(menu.Counterpart) && menu.Counterpart.Civilization == saved.Other,
            DiplomaticGiftDecision.Technology offer => saved.Phase == GiftPhase.Technology && offer.Recipient == saved.Actor
                && ValidAdvance(offer.Best) && (offer.Second is null || ValidAdvance(offer.Second)),
            DiplomaticGiftDecision.Gold gold => saved.Phase == GiftPhase.Gold && gold.Recipient == saved.Actor
                && gold.Amounts is not null && gold.Amounts.Count <= 4 && gold.Amounts.All(n => n > 0 && n % 50 == 0)
                && gold.Amounts.Distinct().Count() == gold.Amounts.Count,
            DiplomaticGiftDecision.City city => saved.Phase == GiftPhase.City && city.Recipient == saved.Actor
                && city.Options is not null && city.Options.Count != 0 && city.Options.All(c => c is not null && c.City.Value < EntityLimits.Cities && c.Name is not null)
                && city.Options.Select(c => c.City).Distinct().Count() == city.Options.Count,
            DiplomaticGiftDecision.Unit unit => saved.Phase == GiftPhase.Unit && unit.Recipient == saved.Actor
                && unit.Options is not null && unit.Options.Count != 0 && unit.Options.All(u => u is not null && u.Unit.Value < EntityLimits.Units && u.Name is not null)
                && unit.Options.Select(u => u.Unit).Distinct().Count() == unit.Options.Count,
            _ => false
        };
        if (!choice)
        { throw new ArgumentException("Invalid retained gift choice"); }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Civilization != saved.Other || grant.Source != saved.Actor || grant.SkipPedia
                || grant.Call != saved.Call + GrantSuffix(saved.Purpose) || grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Invalid gift grant child"); }
        }
        static bool ValidParty(DiplomaticParty? party) => party is not null && party.Civilization is >= 0 and < EntityLimits.Civilizations
            && party.Plural is not null && party.Adjective is not null;
        static bool ValidAdvance(ResearchOption? advance) => advance is not null && advance.Identity is >= 0 and < RuleLimits.Advances
            && advance.Name is not null && advance.Prerequisite is null && advance.PrerequisiteName is null && advance.FutureNumber is null;
    }
    public sealed partial class Operation
    {
        public bool CanCapture => transferring == null && !disposed && !faulted && !advancing
            && a is >= 0 and < EntityLimits.Civilizations && b is >= 0 and < EntityLimits.Civilizations && (grant?.CanCapture ?? true);
        public DiplomaticGiftState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Gift has no checkpoint boundary"); }
            var saved = new DiplomaticGiftState(a, b, call, phase, new(failures.Select(error => error.Message)))
            {
                Choice = phase == GiftPhase.Grant ? null : Pending,
                Source = source,
                Target = target,
                Purpose = purpose,
                Benefit = benefit,
                Grant = grant?.Capture()
            };
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(DiplomaticGiftState saved)
        {
            phase = saved.Phase;
            source = saved.Source;
            target = saved.Target;
            purpose = saved.Purpose;
            benefit = saved.Benefit;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            Pending = saved.Choice;
            if (saved.Grant is { } retainedGrant)
            {
                grant = parent.Grants.Restore(retainedGrant);
                Pending = grant.Pending is { } pending ? new DiplomaticGiftDecision.Grant(pending) : null;
            }
        }
    }
}
