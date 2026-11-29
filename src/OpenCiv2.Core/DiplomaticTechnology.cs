using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record TechnologySurvey(int ActorKnown, int OtherKnown, int BestScore, int SecondScore,
    int WantedScore, int? FirstKnown, int? BlockingWonder);
public sealed record TechnologyExchangeOffer(int Recipient, DiplomaticParty Counterpart, ResearchOption Wanted,
    ResearchOption Best, ResearchOption? Alternative, bool Friendly);
public sealed record TechnologySaleOffer(int Recipient, DiplomaticParty Counterpart, ResearchOption Advance, int Price, int Mode);
public enum TechnologyNegotiationNoticeKind { RefusedMedium, RefusedMad, WonderBlocked, NotNow, Unavailable, Gift, Petty }
public sealed record TechnologyNegotiationNotice(TechnologyNegotiationNoticeKind Kind, int Recipient,
    DiplomaticParty Counterpart, int Mode, int Reaction, ResearchOption? Technology = null, string? Wonder = null);
public abstract record TechnologyNegotiationDecision
{
    public sealed record Emissary(EmissaryDecision Decision) : TechnologyNegotiationDecision;
    public sealed record Exchange(TechnologyExchangeOffer Offer) : TechnologyNegotiationDecision;
    public sealed record Sale(TechnologySaleOffer Offer) : TechnologyNegotiationDecision;
    public sealed record Grant(ResearchGrantDecision Decision) : TechnologyNegotiationDecision;
    public sealed record Captured(CapturedTechnologyDecision Decision) : TechnologyNegotiationDecision;
}
public interface IDiplomaticTechnologyEffects
{
    void Notice(TechnologyNegotiationNotice notice);
    void RefreshStatus();
}

/// <summary>V05 §3 local survey, sale and exchange using actual A08 valuation,
/// V05 reception, V03 grants and the captured-technology chooser.</summary>
public sealed partial class DiplomaticTechnology(GameState world, RuleState rules, GameplayRandom random,
    EmissaryReception emissaries, ResearchGrants grants, CapturedTechnology captured, IDiplomaticTechnologyEffects effects)
{
    private GameState World => world;
    private RuleState Rules => rules;
    private GameplayRandom Random => random;
    private EmissaryReception Emissaries => emissaries;
    private ResearchGrants Grants => grants;
    private CapturedTechnology Captured => captured;
    private IDiplomaticTechnologyEffects Effects => effects;
    private DiplomacyWorkspace E => world.Diplomacy;
    private bool Knows(int c, int advance) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, c, advance);
    private int Value(int c, int advance) => AdvanceValuation.Value(world, rules, c, advance);
    private ResearchOption Technology(int advance) => new(advance, rules.Definitions.Advances[advance].Identity.Name);
    private DiplomaticParty Party(int c) => new(c, CivilizationText.Plural(world, rules, c), CivilizationText.Adjective(world, rules, c));
    private int Category => DiplomaticAttitudes.Category(E.Attitude);
    private static int Required(int? choice) => choice ?? throw new InvalidOperationException("The diplomatic technology choice is absent");

    public TechnologySurvey Survey(int actor, int other)
    {
        MapKnowledge.RequireLocal(world);
        E.BestTechnology = E.SecondTechnology = E.WantedTechnology = null;
        int actorKnown = 0, otherKnown = 0, best = 0, second = 0, wanted = 0;
        int? first = null, blocking = null;
        for (int a = 0; a < RuleLimits.Advances; ++a)
        {
            var rule = rules.Definitions.Advances[a];
            if (rule.Prerequisites[0] == AdvanceReference.Never && rule.Prerequisites[1] == AdvanceReference.Never)
            { continue; }
            bool actorHas = Knows(actor, a), otherHas = Knows(other, a);
            if (actorHas)
            { ++actorKnown; first ??= a; }
            if (otherHas)
            { ++otherKnown; }
            if (otherHas && !actorHas)
            {
                for (int w = 0; w < RuleLimits.Wonders; ++w)
                {
                    int improvement = BuildingIds.Capitalization + 1 + w;
                    if ((int)rules.Definitions.Improvements[improvement].Prerequisite != a
                        || world.Globals.WonderCity[w] != BuildingQueries.Unbuilt
                        || world.Civilizations[other].WondersByGroup[w / 7] >= world.Civilizations[actor].WondersByGroup[w / 7])
                    { continue; }
                    foreach (ref readonly var city in world.Entities.Cities.Scanned)
                    {
                        if (city.Token.Occupied && city.Owner.Value == other && city.Production == -improvement)
                        { blocking = w; break; }
                    }
                }
                int score = Value(actor, a);
                if (score >= wanted)
                { wanted = score; E.WantedTechnology = a; }
            }
            if (actorHas && !otherHas)
            {
                int score = Value(other, a);
                if (score < best)
                { if (score >= second) { second = score; E.SecondTechnology = a; } }
                else
                {
                    if (E.BestTechnology is not null)
                    { second = best; E.SecondTechnology = E.BestTechnology; }
                    best = score;
                    E.BestTechnology = a;
                }
            }
        }
        return new(actorKnown, otherKnown, best, second, wanted, first, blocking);
    }

    public Operation Begin(int actor, int other, int mode, MapPoint focus, string call, bool selectionOnly = false) =>
        new(this, actor, other, mode, focus, call, selectionOnly, false);
    public Operation BeginSale(int actor, int other, int mode, string call) => new(this, actor, other, mode, default, call, false, true);

    private void Notice(TechnologyNegotiationNoticeKind kind, int actor, int other, int mode, int reaction = 0,
        int? technology = null, int? wonder = null) => effects.Notice(new(kind, actor, Party(other), mode, reaction,
            technology is { } a ? Technology(a) : null,
            wonder is { } w ? rules.Definitions.Improvements[BuildingIds.Capitalization + 1 + w].Identity.Name : null));

    private TechnologySaleOffer? SaleOffer(int actor, int other, int mode)
    {
        if (E.WantedTechnology is not { } wanted)
        { return null; }
        int price;
        unchecked
        {
            price = Value(other, wanted) * 20;
            if (E.Attitude > 50)
            { price = E.Attitude * price / 50; }
            if (world.Globals.PowerRank[actor] == 7 && world.Civilizations[actor].CityCount > 4
                && world.Globals.Turn > 200 && world.Globals.Difficulty != Difficulty.Chieftain)
            { price *= 2; }
            int divisor = world.Globals.AdvanceKnownBy[wanted].Count - 1;
            if (divisor < 2)
            { divisor = 1; }
            int q = price / divisor;
            price = q * 10;
            if (world.Civilizations[actor].Gold > 1500)
            { price = q * 30 / 2; }
            if (world.Civilizations[actor].Gold > 3000)
            { price = price * 3 / 2; }
            if (world.Civilizations[actor].Treaties[other].Alliance)
            {
                if (world.Civilizations[actor].NumAdvances < world.Civilizations[other].NumAdvances)
                { price /= 2; }
                else
                { price -= price / 4; }
                if (world.Civilizations[actor].NumAdvances + 4 < world.Civilizations[other].NumAdvances)
                { price /= 2; }
            }
            if (price < 0)
            { price = 30000; }
            if (price < 100)
            { price = 100; }
        }
        if (world.Civilizations[actor].Gold < price)
        { return null; }
        return new(actor, Party(other), Technology(wanted), price, mode);
    }

    private bool MilitaryPrerequisite(int? advance)
    {
        int comparison = advance ?? -1; // The original absent choice can match a None prerequisite.
        foreach (int unit in new[] { UnitTypeIds.Armor, UnitTypeIds.Cavalry, UnitTypeIds.Artillery, UnitTypeIds.Howitzer, UnitTypeIds.Riflemen, UnitTypeIds.Musketeers })
        { if ((int)rules.Definitions.Units[unit].Prerequisite == comparison) { return true; } }
        return advance == AdvanceIds.GuerrillaWarfare;
    }
}
