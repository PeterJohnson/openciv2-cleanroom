using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record MercenaryOffer(int Recipient, DiplomaticParty Partner, DiplomaticParty Target,
    int? Gold, ResearchOption? First, ResearchOption? Second);
public abstract record DiplomaticFavorDecision
{
    public sealed record Menu(int Recipient, DiplomaticParty Partner) : DiplomaticFavorDecision;
    public sealed record Target(int Recipient, OwnedList<DiplomaticParty> Options) : DiplomaticFavorDecision;
    public sealed record War(MercenaryOffer Offer) : DiplomaticFavorDecision;
    public sealed record Technology(TechnologyNegotiationDecision Decision) : DiplomaticFavorDecision;
    public sealed record Grant(ResearchGrantDecision Decision) : DiplomaticFavorDecision;
}
public enum DiplomaticFavorNoticeKind { MapNo, NoContact, AtWar, RefusedWar, EternalAllies, Unaffordable, Declare, BetrayAlly, BetrayPeace }
public sealed record DiplomaticFavorNotice(DiplomaticFavorNoticeKind Kind, int Recipient,
    DiplomaticParty Partner, DiplomaticParty? Target, int Reaction);
public interface IDiplomaticFavorEffects
{
    void Notice(DiplomaticFavorNotice notice);
    void RefreshStatus();
    void Publish();
}

/// <summary>V05 §4 local favors, real technology/map exchanges and mercenary-war policy.</summary>
public sealed partial class DiplomaticFavors(GameState world, RuleState rules, GameplayRandom random,
    DiplomaticStance stance, DiplomaticTechnology technology, ResearchGrants grants,
    NegotiatedMaps maps, DiplomaticWar war, IDiplomaticFavorEffects effects)
{
    private GameState World => world;
    private DiplomacyWorkspace E => world.Diplomacy;
    private DiplomaticParty Party(int c) => new(c, CivilizationText.Plural(world, rules, c), CivilizationText.Adjective(world, rules, c));
    private ResearchOption Advance(int a) => new(a, rules.Definitions.Advances[a].Identity.Name);
    private bool Knows(int c, int a) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, c, a);
    private bool Wonder(int c, int w) => BuildingQueries.HasWonder(world, rules.Definitions, c, w);
    private static int Required(int? choice) => choice ?? throw new InvalidOperationException("The mercenary technology is absent");
    private void Notice(DiplomaticFavorNoticeKind kind, int a, int b, int? t = null, int reaction = 3) =>
        effects.Notice(new(kind, a, Party(b), t is { } target ? Party(target) : null, reaction));

    public int WarPrice(int a, int b, int t)
    {
        unchecked
        {
            int price = Arithmetic.ClampAB(((world.Civilizations[a].Reputation + world.Civilizations[b].Gold / 100
                - world.Civilizations[t].Reputation - world.Civilizations[b].ReputationCredit[a])
                * (world.Civilizations[t].MilitaryStrength >> 1)) / 50, 2, 500) * 50;
            var target = world.Civilizations[b].Treaties[t];
            if (!target.Ceasefire && !target.Peace)
            { price -= price / 3; }
            if (world.Civilizations[b].Gold < world.Civilizations[a].Gold)
            { price += price / 3; }
            if (target.Alliance)
            { price = Arithmetic.ClampAB(Math.Min(price, 7000) * 3, 500, 25000); }
            if (world.Globals.PowerRank[t] == 7 && world.Civilizations[t].CityCount > 4)
            { price /= 2; }
            if (!world.Civilizations[a].Treaties[t].War)
            { price += price / 3; }
            if (world.Civilizations[b].Treaties[a].Alliance)
            {
                bool fighting = false;
                for (int c = 1; c < EntityLimits.Civilizations; ++c)
                { if (world.Civilizations[b].Treaties[c].War) { fighting = true; break; } }
                if (!fighting)
                { price -= price / 4; }
            }
            if (world.Civilizations[t].Treaties[a].SneakAttack)
            { price -= price / 4; }
            if (world.Globals.PowerRank[a] < world.Globals.PowerRank[b])
            { price -= price / 3; }
            if (world.Civilizations[t].Treaties[a].Nuked)
            {
                if (!world.Civilizations[a].Treaties[t].Nuked)
                { price /= 2; }
                if (world.Globals.PowerRank[a] < world.Globals.PowerRank[t])
                { price /= 2; }
            }
            return Arithmetic.ClampAB(price / 100, 1, 500) * 50;
        }
    }
    public int WarDistrust(int a, int b, int t)
    {
        int distrust = world.Civilizations[a].Reputation - world.Civilizations[b].ReputationCredit[a]
            - rules.Leaders[world.Civilizations[b].Tribe].Attack;
        if (world.Civilizations[b].Treaties[a].Vendetta)
        { distrust += 2; }
        if (!world.Civilizations[a].Treaties[t].War)
        { ++distrust; }
        if (world.Globals.PowerRank[t] < world.Globals.PowerRank[a])
        { ++distrust; }
        if (world.Globals.PowerRank[b] < world.Globals.PowerRank[a])
        { ++distrust; }
        return world.Civilizations[b].Treaties[a].Alliance ? distrust / 2 : distrust;
    }

    public Operation Begin(int actor, int partner, MapPoint focus, string call) => new(this, actor, partner, focus, call);
    private DiplomaticStance Stance => stance;
    private DiplomaticTechnology Technology => technology;
    private ResearchGrants Grants => grants;
    private NegotiatedMaps Maps => maps;
    private IDiplomaticFavorEffects Effects => effects;

    private IEnumerator<bool> Mercenary(Operation op, int a, int b, int t, string call)
    {
        op.Present(effects.RefreshStatus);
        DiplomaticRelations.Set(world, b, t, new() { Contact = true, RecentContact = true, War = true });
        world.Civilizations[b].Treaties[t].Aggressor = world.Civilizations[b].Treaties[t].ExtendedAggressor = true;
        world.Civilizations[b].Treaties[a].Mercenary = true;
        world.NetworkDecisions?.PublishDiplomacy();
        effects.Publish();
        Notice(DiplomaticFavorNoticeKind.Declare, a, b, t, 0);
        if (world.NetworkDecisions is { } network)
        {
            foreach (int viewer in new[] { b, t })
            {
                if (viewer != world.Multiplayer.LocalHuman && world.Globals.HumanPlayers.Contains(viewer))
                { network.MercenaryWar(viewer, Party(b), Party(t)); }
            }
        }
        if (world.Civilizations[a].Treaties[t].Alliance)
        {
            if (random.PrimaryModulo(new ChoiceKey("V05.mercenary-betray-alliance", call), 2) == 0)
            {
                DiplomaticAttitudes.Adjust(world, t, a, 25);
                Notice(DiplomaticFavorNoticeKind.BetrayAlly, a, b, t, 4);
                foreach (bool wait in war.CancelAllianceSteps(a, t))
                { yield return wait; }
            }
        }
        else if (world.Civilizations[a].Treaties[t].Peace
            && random.PrimaryModulo(new ChoiceKey("V05.mercenary-betray-peace", call), 2) == 0)
        {
            DiplomaticAttitudes.Adjust(world, t, a, 25);
            Notice(DiplomaticFavorNoticeKind.BetrayPeace, a, b, t, 4);
            DiplomaticRelations.Set(world, a, t, new() { War = true });
            world.Civilizations[t].Treaties[a].Vendetta = true;
        }
        world.NetworkDecisions?.PublishDiplomacy();
        effects.Publish();
    }
}
