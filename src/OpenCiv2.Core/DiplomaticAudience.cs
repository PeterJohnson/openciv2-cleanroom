using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum AudienceOfferKind { JoinWar, Tribute, Technology, OverABarrel }
public sealed record AudienceOffer(AudienceOfferKind Kind, int Recipient, DiplomaticParty Partner, int Reaction,
    int Variant = 0, int Gold = 0, ResearchOption? Advance = null, DiplomaticParty? Target = null,
    bool Aggressive = false, bool Allied = false);
public enum AudienceNoticeKind { OutaHere, OutaHereAlly, Begone, Provoke, Reject, Rid, AccursedWall, AccursedUN }
public sealed record AudienceNotice(AudienceNoticeKind Kind, int Recipient, DiplomaticParty Partner, int Reaction, int Variant = 0);
public abstract record DiplomaticAudienceDecision
{
    public sealed record Scenario(LifecycleDecision Value) : DiplomaticAudienceDecision;
    public sealed record Offer(AudienceOffer Value) : DiplomaticAudienceDecision;
    public sealed record Emissary(EmissaryDecision Value) : DiplomaticAudienceDecision;
    public sealed record Technology(TechnologyNegotiationDecision Value) : DiplomaticAudienceDecision;
    public sealed record Grant(ResearchGrantDecision Value) : DiplomaticAudienceDecision;
    public sealed record Treaty(OpeningTreatyDecision Value) : DiplomaticAudienceDecision;
    public sealed record Conversation(DiplomaticConversationDecision Value) : DiplomaticAudienceDecision;
}
public interface IDiplomaticAudienceEffects
{
    void Notice(AudienceNotice notice);
    void RefreshStatus();
}

/// <summary>V05 §6 local AI/player audience from entry through common cleanup. Composes the
/// actual A08 evaluation, V05 exchanges/offers/conversation and V03/V04 gameplay children.
/// Loaded scenario actions can retain actual S02 child decisions before audience initialization.</summary>
public sealed partial class DiplomaticAudience(GameState world, RuleState rules, GameplayRandom random,
    DiplomaticStance stance, EmissaryReception emissaries, DiplomaticTechnology technology, ResearchGrants grants,
    DiplomaticWar war, OpeningTreaties treaties, DiplomaticConversation conversation,
    Action<Event> executeEvent, IDiplomaticAudienceEffects effects)
{
    private readonly ScenarioPermissionActions? retainedEvents;
    public DiplomaticAudience(GameState world, RuleState rules, GameplayRandom random,
        DiplomaticStance stance, EmissaryReception emissaries, DiplomaticTechnology technology, ResearchGrants grants,
        DiplomaticWar war, OpeningTreaties treaties, DiplomaticConversation conversation,
        ScenarioPermissionActions events, IDiplomaticAudienceEffects effects)
        : this(world, rules, random, stance, emissaries, technology, grants, war, treaties, conversation,
            _ => throw new InvalidOperationException("Retained scenario events require their continuation"), effects)
    { retainedEvents = events; }
    private GameState World => world;
    private GameplayRandom Random => random;
    private EmissaryReception Emissaries => emissaries;
    private DiplomaticTechnology Technology => technology;
    private ResearchGrants Grants => grants;
    private DiplomaticWar War => war;
    private OpeningTreaties Treaties => treaties;
    private DiplomaticConversation Conversation => conversation;
    private DiplomaticStance Stance => stance;
    private IDiplomaticAudienceEffects Effects => effects;
    private bool AllowNegotiation(int a, int b) => ScenarioPermissions.AllowNegotiation(world, a, b, executeEvent);
    private DiplomacyWorkspace E => world.Diplomacy;
    private Relationship Relation(int a, int b) => world.Civilizations[a].Treaties[b];
    private int Rank(int c) => world.Globals.PowerRank[c];
    private int Strength(int c) => world.Civilizations[c].MilitaryStrength;
    private int Distrust(int a, int b) => world.Civilizations[a].Reputation - world.Civilizations[b].ReputationCredit[a];
    private bool Historical => world.Globals.Status.Scenario && world.Scenario.Flags.HistoricalAi;
    private bool Wonder(int c, int w) => BuildingQueries.HasWonder(world, rules.Definitions, c, w);
    private bool Knows(int c, int advance) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, c, advance);
    private DiplomaticParty Party(int c) => new(c, CivilizationText.Plural(world, rules, c), CivilizationText.Adjective(world, rules, c));
    private int Category => DiplomaticAttitudes.Category(E.Attitude);
    private static int Required(int? value) => value ?? throw new InvalidOperationException("The audience operand is absent");
    private void Request(int b, int delta) => world.Civilizations[b].DiploRequestCount = unchecked((sbyte)(world.Civilizations[b].DiploRequestCount + delta));
    private void Show(AudienceNoticeKind kind, int a, int b, int reaction = 4, int variant = 0) => effects.Notice(new(kind, a, Party(b), reaction, variant));
    private DiplomaticAudienceDecision Offer(AudienceOfferKind kind, int a, int b, int variant = 0, int? advance = null,
        int gold = 0, int? target = null) => new DiplomaticAudienceDecision.Offer(new(kind, a, Party(b), kind == AudienceOfferKind.JoinWar ? 0 : 4,
            variant, gold, advance is { } t ? new(t, rules.Definitions.Advances[t].Identity.Name) : null,
            target is { } c ? Party(c) : null, E.Aggressive, Relation(b, a).Alliance));

    public bool TechnologyGap(int a, int b)
    {
        bool gap;
        if (Knows(a, AdvanceIds.MobileWarfare) || Knows(a, AdvanceIds.AdvancedFlight))
        { gap = !Knows(b, AdvanceIds.MobileWarfare) && !Knows(b, AdvanceIds.AdvancedFlight); }
        else if (Knows(a, AdvanceIds.Conscription) || Knows(a, AdvanceIds.Tactics))
        { gap = !Knows(b, AdvanceIds.Conscription) && !Knows(b, AdvanceIds.Tactics); }
        else
        { gap = Knows(a, AdvanceIds.Gunpowder) && !Knows(b, AdvanceIds.Gunpowder); }
        return world.Civilizations[a].NumAdvances <= world.Civilizations[b].NumAdvances && Knows(b, AdvanceIds.Conscription) ? false : gap;
    }
    public Operation Begin(int actor, int other, bool playerInitiated, MapPoint focus, string call) => new(this, actor, other, playerInitiated, focus, call);
    private void RestoreCeasefire(int a, int b) { if (E.HadCeasefire) { DiplomaticRelations.Set(world, a, b, new() { Ceasefire = true }); } }
    private void ValueGift(int a, int b) => DiplomaticAttitudes.Adjust(world, b, a,
        unchecked(-(AdvanceValuation.Value(world, rules, b, Required(E.BestTechnology)) * 3 / 2)));
}
