using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record OpeningTreatyInputs(bool DeclaredWar, bool Paid, bool NoContact, bool Hostile);
public sealed record OpeningTreatyResult(bool TreatyMade, bool Conceded, bool SenateBlocked, bool EndsAudience);
public enum OpeningTreatyOfferKind { Alliance, Solidarity, GrantCease, WallCease, Ceasefire, Technology, Gold, Grovel, Peace, GoldForPeace }
public sealed record OpeningTreatyOffer(OpeningTreatyOfferKind Kind, int Recipient, DiplomaticParty Partner,
    int Reaction = 0, DiplomaticParty? Target = null, ResearchOption? Advance = null, int Gold = 0);
public abstract record OpeningTreatyDecision
{
    public sealed record Offer(OpeningTreatyOffer Value) : OpeningTreatyDecision;
    public sealed record Emissary(EmissaryDecision Value) : OpeningTreatyDecision;
    public sealed record Grant(ResearchGrantDecision Value) : OpeningTreatyDecision;
}
public enum OpeningTreatyNoticeKind
{
    DidNotProve, ContinueUN, ContinueHawks, OverruleCease, WallOverCease, UNOverCease,
    ContinueWar, Worthless, OverrulePeace, WallOverPeace, UNOverPeace, NoPeace
}
public sealed record OpeningTreatyNotice(OpeningTreatyNoticeKind Kind, int Recipient, DiplomaticParty Partner, int Reaction);
public interface IOpeningTreatyEffects
{
    void Notice(OpeningTreatyNotice notice);
    void RefreshStatus();
}

/// <summary>V05 §6 opening alliance, ceasefire and peace offers. Distinct from player proposal
/// bargaining; actual V03 grants and V04 war/treaty children retain their decisions and effects.</summary>
public sealed partial class OpeningTreaties(GameState world, RuleState ruleState, GameplayRandom random,
    EmissaryReception emissaries, AttackConfirmation senate, ResearchGrants grants,
    DiplomaticWar war, NegotiatedTreaties treaties, IOpeningTreatyEffects effects)
{
    private RuleTables rules => ruleState.Definitions;
    private GameState World => world;
    private DiplomacyWorkspace E => world.Diplomacy;
    private Relationship Relation(int a, int b) => world.Civilizations[a].Treaties[b];
    private int Rank(int c) => world.Globals.PowerRank[c];
    private int Distrust(int a, int b) => world.Civilizations[a].Reputation - world.Civilizations[b].ReputationCredit[a];
    private bool Wonder(int c, int w) => BuildingQueries.HasWonder(world, rules, c, w);
    private bool Knows(int c, int advance) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, c, advance);
    private DiplomaticParty Party(int c) => new(c, CivilizationText.Plural(world, ruleState, c), CivilizationText.Adjective(world, ruleState, c));
    private static int Required(int? value) => value ?? throw new InvalidOperationException("The live opening treaty operand is absent");
    private void Show(OpeningTreatyNoticeKind kind, int a, int b, int reaction = 0) => effects.Notice(new(kind, a, Party(b), reaction));
    private OpeningTreatyDecision Offer(OpeningTreatyOfferKind kind, int a, int b, int reaction = 0,
        int? target = null, int? advance = null, int gold = 0) => new OpeningTreatyDecision.Offer(new(kind, a, Party(b), reaction,
            target is { } c ? Party(c) : null, advance is { } t ? new(t, rules.Advances[t].Identity.Name) : null, gold));

    public int PeaceThreshold(int a, int b)
    {
        uint own = world.Civilizations[a].MilitaryStrength, other = world.Civilizations[b].MilitaryStrength;
        int threshold = 3;
        if (unchecked(2 * own) < other)
        { threshold = 2; }
        if (unchecked(3 * own) / 2 < other)
        { --threshold; }
        if (other < own)
        { ++threshold; }
        if (unchecked(2 * other) < own)
        { ++threshold; }
        return threshold;
    }
    public int ConcessionGold(int b)
    {
        int gold = unchecked(Arithmetic.ClampAB(unchecked(E.Fear * 2 - 4), 0, world.Civilizations[b].Gold / 50) * 50);
        return Wonder(b, WonderIds.GreatWall) || Wonder(b, WonderIds.UnitedNations) ? gold / 2 : gold;
    }
    private bool ConcessionRoll(int a, int b, string phase, string call)
    {
        int d = unchecked(Distrust(a, b) + 1);
        if (Relation(b, a).Vendetta)
        { d = unchecked(d * 2); }
        return d == 1 || unchecked(d - 1) < 0
            || random.PrimaryModulo(new ChoiceKey("V05.opening-" + phase + "-concession", call), d) == 0;
    }
    private void Hawks(int a, int b)
    {
        if (world.Civilizations[a].Government > Government.Fundamentalism
            && !(world.Globals.Status.Scenario && world.Scenario.Flags.RevolutionRestriction) && !world.Multiplayer.Saved.AutoplayActive)
        { Show(Wonder(a, WonderIds.UnitedNations) ? OpeningTreatyNoticeKind.ContinueUN : OpeningTreatyNoticeKind.ContinueHawks, a, b); }
    }
    public Operation Begin(int actor, int other, MapPoint? focus, OpeningTreatyInputs inputs, string call) => new(this, actor, other, focus, inputs, call);
    private EmissaryReception Emissaries => emissaries;
    private AttackConfirmation Senate => senate;
    private ResearchGrants Grants => grants;
    private DiplomaticWar War => war;
    private NegotiatedTreaties Treaties => treaties;
    private IOpeningTreatyEffects Effects => effects;
    private GameplayRandom Random => random;
    private bool AdmitAlliance(int a, int b, OpeningTreatyInputs inputs)
    {
        if (!Relation(b, a).Peace || Relation(b, a).Alliance || E.TargetIsLeader)
        { return false; }
        int allies = 0;
        for (int c = 1; c < EntityLimits.Civilizations; ++c)
        { if (Relation(a, c).Alliance) { ++allies; } }
        bool propose = Rank(a) < 6 && Rank(b) < 6;
        if (propose && (E.WarTarget ?? -1) < 1 && world.Globals.Turn > 200)
        {
            int? lowest = null;
            for (int c = 1; c < EntityLimits.Civilizations; ++c)
            {
                if (c == a || c == b || Rank(c) < Rank(a) || Rank(c) < Rank(b)
                    || !Relation(a, c).Contact || Relation(a, c).War || Relation(b, c).Alliance || Relation(b, c).War)
                { continue; }
                if (lowest is null || Rank(c) <= lowest.Value)
                { lowest = Rank(c); E.WarTarget = c; }
            }
        }
        bool gap = E.WarTarget is > 0 and var t && (Relation(a, t).Ceasefire || Relation(a, t).Peace || Relation(a, t).Alliance);
        if (!(E.Fear != 0 || propose || gap) || !(E.PeaceInclination > 1 || propose) || allies != 0
            || !(E.Attitude < 25 || E.Attitude < 50 && gap) || !(gap || inputs.DeclaredWar || propose)
            || Distrust(a, b) >= 4 || Relation(b, a).Ceasefire || E.CapturedCities >= 2 || !(Rank(a) < 6 || Rank(b) < 5))
        { return false; }
        return true;
    }
    private bool AdmitPeace(int a, int b, OpeningTreatyInputs inputs) => !Relation(b, a).Peace
        && (E.SuppressedAggression || (inputs.Paid || inputs.NoContact) && !Relation(b, a).Ceasefire
            || (E.Fear != 0 || DiplomaticAttitudes.Category(E.Attitude) <= PeaceThreshold(a, b)) && !E.TargetIsLeader
                && unchecked(Distrust(a, b) + E.CapturedCities) < unchecked(E.Fear + 4));
}
