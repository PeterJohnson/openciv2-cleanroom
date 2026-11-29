using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record AllyHelpRequest(int Recipient, DiplomaticParty Ally, DiplomaticParty Enemy, int Payment = 0);
public abstract record AllyHelpDecision
{
    public sealed record Emissary(EmissaryDecision Decision) : AllyHelpDecision;
    public sealed record Demand(AllyHelpRequest Request) : AllyHelpDecision;
    public sealed record Bonus(AllyHelpRequest Request) : AllyHelpDecision;
}
public interface IAllyHelpEffects
{
    void DidNotHelp(AllyHelpRequest request);
    void RefreshStatus();
}

/// <summary>V05 §5 ally-demand-help, composed with actual emissary, attitude and V04 war/expulsion.
/// Captures the local recipient once; paid offers retain their price across the decision.</summary>
public sealed partial class AllyHelp(GameState world, RuleState rules, EmissaryReception emissaries, DiplomaticWar war, IAllyHelpEffects effects)
{
    private GameState World => world;
    private EmissaryReception Emissaries => emissaries;
    private DiplomaticWar War => war;
    private IAllyHelpEffects Effects => effects;
    private DiplomaticParty Party(int owner) => new(owner, CivilizationText.Plural(world, rules, owner), CivilizationText.Adjective(world, rules, owner));
    public Operation Begin(int ally, int enemy, string call) => new(this, ally, enemy, call);

    private int Payment(int ally, int enemy)
    {
        int threat = 0;
        // V05's help offer excludes region zero and region 63.
        for (int region = 1; region < MapLimits.Regions - 1; ++region)
        {
            int military = world.Civilizations[ally].ContinentMilitary[region];
            int attack = world.Civilizations[enemy].ContinentAttack[region];
            if ((world.Civilizations[ally].CityCount > 1 ? 1 : 0) < world.Civilizations[ally].ContinentCities[region] && military < attack)
            { threat = unchecked(threat + attack * (world.Globals.Difficulty == Difficulty.Chieftain ? 4 : 2) / (military + 1)); }
        }
        return threat == 0 ? 0 : unchecked(Arithmetic.ClampAB(threat, 0, world.Civilizations[ally].Gold / 50) * 50);
    }
}
