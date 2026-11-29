using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

[Flags]
public enum PeaceReasons { None = 0, Ordinary = 1, DangerousEnemy = 2, ExistingAlliedTarget = 4, Wonder = 8 }
public abstract record TreatyNegotiationDecision
{
    public sealed record Technology(int Recipient, DiplomaticParty Partner, bool Alliance, ResearchOption Advance, int Variant) : TreatyNegotiationDecision;
    public sealed record Gold(int Recipient, DiplomaticParty Partner, bool Alliance, int Price, int Variant) : TreatyNegotiationDecision;
    public sealed record Solidarity(int Recipient, DiplomaticParty Partner, bool Alliance, DiplomaticParty Target) : TreatyNegotiationDecision;
    public sealed record Grant(ResearchGrantDecision Decision) : TreatyNegotiationDecision;
}
public enum TreatyNegotiationNoticeKind { NoSmall, NoThanks, NoPatience, NoDislike, NoWinning, NoBetrayWeak, NoBetray, ThanksAnyway, Goodbye }
public sealed record TreatyNegotiationNotice(TreatyNegotiationNoticeKind Kind, int Recipient, DiplomaticParty Partner,
    bool Alliance, int Reaction);
public interface ITreatyNegotiationEffects
{
    void Notice(TreatyNegotiationNotice notice);
    void RefreshStatus();
}

/// <summary>V05 §5 alliance/peace bargaining, real A08 willingness, V03 payments and V04 treaties/war.</summary>
public sealed partial class TreatyNegotiation(GameState world, RuleState rules, GameplayRandom random,
    DiplomaticStance stance, ResearchGrants grants, NegotiatedTreaties treaties, DiplomaticWar war, ITreatyNegotiationEffects effects)
{
    private GameState World => world;
    private RuleState Rules => rules;
    private GameplayRandom Random => random;
    private DiplomaticStance Stance => stance;
    private ResearchGrants Grants => grants;
    private NegotiatedTreaties Treaties => treaties;
    private DiplomaticWar War => war;
    private ITreatyNegotiationEffects Effects => effects;
    private DiplomacyWorkspace E => world.Diplomacy;
    private int Distrust(int a, int b) => world.Civilizations[a].Reputation - world.Civilizations[b].ReputationCredit[a];
    private int Rank(int c) => world.Globals.PowerRank[c];
    private int Strength(int c) => world.Civilizations[c].MilitaryStrength;
    private bool Wonder(int c, int w) => BuildingQueries.HasWonder(world, rules.Definitions, c, w);
    private DiplomaticParty Party(int c) => new(c, CivilizationText.Plural(world, rules, c), CivilizationText.Adjective(world, rules, c));
    private ResearchOption Advance(int a) => new(a, rules.Definitions.Advances[a].Identity.Name);
    private static int Required(int? a) => a ?? throw new InvalidOperationException("The treaty negotiation choice is absent");
    private void Request(int b) => world.Civilizations[b].DiploRequestCount = unchecked((sbyte)(world.Civilizations[b].DiploRequestCount + 1));
    private void Notice(TreatyNegotiationNoticeKind kind, int a, int b, bool alliance, int reaction = 3) =>
        effects.Notice(new(kind, a, Party(b), alliance, reaction));

    public PeaceReasons PeaceWillingness(int a, int b)
    {
        MapKnowledge.RequireLocal(world);
        PeaceReasons reasons = !E.TargetIsLeader && E.Attitude < 51
            && Distrust(a, b) <= 4 + (world.Globals.Difficulty == Difficulty.Chieftain ? 2 : 0) ? PeaceReasons.Ordinary : PeaceReasons.None;
        if (E.WarTarget is > 0 and var t && !DiplomaticAttitudes.Hostile(world, a, t) && world.Civilizations[a].Treaties[t].Contact)
        {
            uint threshold = world.Civilizations[a].Treaties[t].Peace ? (uint)(3 * Strength(b) / 2) : (uint)(2 * Strength(b));
            if (world.Civilizations[b].Treaties[t].Fighting && (uint)Strength(t) >= threshold)
            { reasons = PeaceReasons.Ordinary | PeaceReasons.DangerousEnemy; }
        }
        if (E.WarTarget is > 0 and var allied && world.Civilizations[a].Treaties[allied].Alliance)
        { reasons |= PeaceReasons.ExistingAlliedTarget; }
        if (world.Civilizations[b].Treaties[a].Vendetta && Distrust(a, b) > 2 - rules.Leaders[world.Civilizations[b].Tribe].Attack
            || Distrust(a, b) > 6 || E.Attitude > 75)
        { reasons = PeaceReasons.None; }
        if (Wonder(a, WonderIds.GreatWall) || Wonder(a, WonderIds.UnitedNations))
        { reasons |= PeaceReasons.Wonder; }
        return reasons;
    }

    public int GoldPrice(int a, int b, bool alliance)
    {
        unchecked
        {
            int q = ((world.Civilizations[a].Gold / 50) * Strength(b)) / (Strength(b) + Strength(a) + 1)
                + world.Civilizations[a].Reputation * (alliance ? 2 : 1);
            int price = q * (Strength(b) < Strength(a) ? 100 : 50);
            while (price > world.Civilizations[a].Gold)
            { price -= 50; }
            return price;
        }
    }
    private bool WantsPayment(int a, int b, bool alliance) => world.Civilizations[b].DiploRequestCount > 1
        || E.Attitude > (alliance ? 25 : 50) || (alliance ? world.Civilizations[a].Reputation != 0 || E.DeclareWar : Distrust(a, b) > 1);
    public Operation Begin(int actor, int other, bool alliance, string call) => new(this, actor, other, alliance, call);

    private void Refuse(int a, int b, bool alliance)
    {
        bool vendetta = world.Civilizations[b].Treaties[a].Vendetta;
        int distrust = Distrust(a, b), category = DiplomaticAttitudes.Category(E.Attitude);
        if (!vendetta && distrust < (alliance ? 3 : 5) && (alliance ? E.CapturedCities == 0 : E.CapturedCities < 2))
        {
            TreatyNegotiationNoticeKind kind;
            if (alliance)
            {
                if (world.Civilizations[a].CityCount < 4 || Rank(a) != 7 && (Rank(a) - Rank(b) < 3 || Rank(a) < 5))
                {
                    kind = category >= 4 ? TreatyNegotiationNoticeKind.NoDislike : Rank(a) < Rank(b) ? TreatyNegotiationNoticeKind.NoSmall
                    : world.Civilizations[b].DiploRequestCount < 3 ? TreatyNegotiationNoticeKind.NoThanks : TreatyNegotiationNoticeKind.NoPatience;
                }
                else
                { kind = TreatyNegotiationNoticeKind.NoWinning; }
            }
            else
            {
                kind = E.TargetIsLeader || Rank(a) > Rank(b) + 2 ? TreatyNegotiationNoticeKind.NoWinning
                : E.Attitude < 51 && (Rank(b) <= Rank(a) || E.Attitude < 26) ? TreatyNegotiationNoticeKind.NoPatience : TreatyNegotiationNoticeKind.NoDislike;
            }
            Notice(kind, a, b, alliance, kind is TreatyNegotiationNoticeKind.NoDislike or TreatyNegotiationNoticeKind.NoWinning ? 4 : 3);
            return;
        }
        Request(b);
        // category(Boolean) is 1 for both inputs, independently of the full attitude category.
        bool weak = !vendetta && distrust > (alliance ? 2 : 4)
            && (E.Fear != 0 || DiplomaticAttitudes.Category(E.Attitude < 2 ? 1 : 0) != 0);
        Notice(weak ? TreatyNegotiationNoticeKind.NoBetrayWeak : TreatyNegotiationNoticeKind.NoBetray, a, b, alliance, weak ? 3 : 4);
    }
}
