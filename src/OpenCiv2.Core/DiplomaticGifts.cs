using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record GiftCityOption(CitySlot City, string Name);
public sealed record GiftUnitOption(UnitSlot Unit, string Name);
public abstract record DiplomaticGiftDecision
{
    public sealed record Menu(int Recipient, DiplomaticParty Counterpart) : DiplomaticGiftDecision;
    public sealed record Technology(int Recipient, ResearchOption Best, ResearchOption? Second) : DiplomaticGiftDecision;
    public sealed record Gold(int Recipient, OwnedList<int> Amounts) : DiplomaticGiftDecision;
    public sealed record City(int Recipient, OwnedList<GiftCityOption> Options) : DiplomaticGiftDecision;
    public sealed record Unit(int Recipient, OwnedList<GiftUnitOption> Options) : DiplomaticGiftDecision;
    public sealed record Grant(ResearchGrantDecision Decision) : DiplomaticGiftDecision;
}
public enum DiplomaticGiftNoticeKind { KnowNo, Wasting, Accept, MilitaryNone, MilitaryNo, Breakthrough }
public sealed record DiplomaticGiftNotice(DiplomaticGiftNoticeKind Kind, int Recipient,
    DiplomaticParty Counterpart, int Reaction, ResearchOption? Advance = null);
public interface IDiplomaticGiftEffects
{
    void Notice(DiplomaticGiftNotice notice);
    void RefreshStatus();
    void RefreshCity(CitySlot city);
}

/// <summary>V05 §4 local gift menu with actual technology survey, grants and U01 stack transfer.</summary>
public sealed partial class DiplomaticGifts(GameState world, RuleState rules, GameplayRandom random,
    DiplomaticTechnology technology, ResearchGrants grants, StackOperations stacks, IDiplomaticGiftEffects effects)
{
    private GameState World => world;
    private DiplomacyWorkspace E => world.Diplomacy;
    private bool Knows(int c, int a) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, c, a);
    private ResearchOption Advance(int a) => new(a, rules.Definitions.Advances[a].Identity.Name);
    private DiplomaticParty Party(int c) => new(c, CivilizationText.Plural(world, rules, c), CivilizationText.Adjective(world, rules, c));
    private static int Required(int? a) => a ?? throw new InvalidOperationException("The gift technology is absent");
    private void Request(int c, int amount) => world.Civilizations[c].DiploRequestCount =
        unchecked((sbyte)(world.Civilizations[c].DiploRequestCount + amount));
    private void Notice(DiplomaticGiftNoticeKind kind, int a, int b, int reaction = 0, int? advance = null) =>
        effects.Notice(new(kind, a, Party(b), reaction, advance is { } tech ? Advance(tech) : null));

    public static int GoldValue(int gold)
    {
        int value = 0, divisor = 10, step = 50;
        while (gold > 0)
        {
            value = unchecked(value + Arithmetic.ClampAB(gold, 0, step) / divisor);
            divisor += 5;
            gold -= step;
            step = 100;
        }
        return value;
    }

    public Operation Begin(int actor, int other, string call) => new(this, actor, other, call);
    private DiplomaticTechnology Technology => technology;
    private ResearchGrants Grants => grants;
    private StackOperations Stacks => stacks;
    private RuleState Rules => rules;
    private GameplayRandom Random => random;
    private IDiplomaticGiftEffects Effects => effects;
    private void Accept(int a, int b)
    {
        Notice(DiplomaticGiftNoticeKind.Accept, a, b, 2);
        Request(b, unchecked(-((sbyte)E.GiftsThisMeeting + 2)));
        E.GiftsThisMeeting = unchecked(E.GiftsThisMeeting + 1);
    }

}
