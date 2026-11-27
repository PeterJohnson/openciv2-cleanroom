using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.City;

/// <summary>Shared custom C03/C04 content totals for the facility and final wonder stages.
/// Unselected classic callers retain their original lazy reads and incremental writes.</summary>
internal static class CityBuildingContent
{
    public static OwnedList<int>? Custom(GameState world, RuleTables rules, CitySlot city, int owner)
    {
        if (rules.Calculations?.Has(RuleCalculationSite.CityBuildingContent) != true)
        {
            return null;
        }

        return Invoke(world, rules, city, owner);
    }
    private static OwnedList<int> Invoke(GameState world, RuleTables rules, CitySlot city, int owner) =>
        rules.Calculations!.Invoke(RuleCalculationSite.CityBuildingContent, new(world, rules, owner, city),
            () => Builtin(world, rules, city, owner));

    private static OwnedList<int> Builtin(GameState world, RuleTables rules, CitySlot city, int owner)
    {
        bool Has(int building) => BuildingQueries.HasBuilding(world, city, building);
        bool Wonder(int wonder) => BuildingQueries.HasWonder(world, rules, owner, wonder);
        int Modifier(RuleModifierSite site) => RuleBehaviorEvaluation.Modifier(site, new(world, rules, owner, city));
        unchecked
        {
            int temple = 0, colosseum = 0, cathedral = 0;
            if (Has(BuildingIds.Temple))
            {
                temple = Modifier(RuleModifierSite.TempleMysticismContent);
                temple += Modifier(RuleModifierSite.TempleBurialContent);
                temple *= Modifier(RuleModifierSite.TempleOracleFactor);
            }
            if (Has(BuildingIds.Colosseum))
            {
                colosseum = 3 + Modifier(RuleModifierSite.ColosseumTechnologyContent);
            }

            if (RuleBehaviorEvaluation.Requirement(RuleRequirementSite.CathedralTechnology, new(world, rules, owner, city))
                && (Has(BuildingIds.Cathedral) || Wonder(WonderIds.Michelangelo)))
            {
                cathedral = Modifier(RuleModifierSite.CathedralCommunismContent) + Modifier(RuleModifierSite.CathedralTheologyContent);
            }

            return new([temple + colosseum + cathedral, Wonder(WonderIds.Bach) ? 2 : 0]);
        }
    }
}
