using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public abstract record DiplomaticProposalDecision
{
    public sealed record Treaty(TreatyNegotiationDecision Decision) : DiplomaticProposalDecision;
    public sealed record Demand(DiplomaticDemandDecision Decision) : DiplomaticProposalDecision;
}
public interface IDiplomaticProposalEffects
{
    void ClearActiveUnitBlink();
    void CancelledAlliance(int actor, DiplomaticParty other);
}

/// <summary>V05 §5 proposal admission and response dispatch. The audience separately owns favors/gifts.</summary>
public sealed partial class DiplomaticProposals(GameState world, RuleState rules, DiplomaticStance stance, TreatyNegotiation treaties,
    DiplomaticDemands demands, DiplomaticWar war, IDiplomaticProposalEffects effects)
{
    private GameState World => world;
    private TreatyNegotiation Treaties => treaties;
    private DiplomaticDemands Demands => demands;
    private IDiplomaticProposalEffects Effects => effects;
    public OwnedList<int> Options(int actor, int other)
    {
        var relation = world.Civilizations[other].Treaties[actor];
        bool allied = relation.Alliance, peace = relation.Peace && !allied;
        List<int> choices = [0];
        if (peace)
        { choices.Add(1); }
        if (!relation.Peace && !allied)
        { choices.Add(2); }
        if (allied)
        { choices.Add(3); }
        if (!allied && unchecked((byte)world.Civilizations[actor].Government) < (byte)Government.Republic)
        { choices.Add(4); }
        if (peace && !relation.ChangedThisTurn)
        { choices.Add(5); }
        if (allied)
        { choices.Add(6); }
        choices.Add(7);
        choices.Add(8);
        return new(choices);
    }
    public Operation BeginResponse(int actor, int other, int proposal, string call) => new(this, actor, other, proposal, call);
    private IEnumerator<bool> CancelAlliance(int a, int b, string call)
    {
        DiplomaticRelations.Clear(world, a, b, new() { Alliance = true });
        DiplomaticAttitudes.Adjust(world, b, a, 50);
        stance.Evaluate(a, b, call + "/stance");
        effects.CancelledAlliance(a, new(b, CivilizationText.Plural(world, rules, b), CivilizationText.Adjective(world, rules, b)));
        world.Civilizations[a].Reputation = unchecked((byte)(world.Civilizations[a].Reputation + 1));
        return war.CancelAllianceSteps(a, b).GetEnumerator();
    }
}
