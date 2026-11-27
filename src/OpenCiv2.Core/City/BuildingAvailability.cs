using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.City;

/// <summary>C06 wonder and nonunit eligibility. A missing city skips every city-specific gate;
/// availability never substitutes active effects for stored facility presence.</summary>
public static class BuildingAvailability
{
    public static bool Wonder(GameState world, RuleTables rules, int owner, int wonder)
    {
        // C06: these are effects of existing S01 settings, independent of
        // ObjectiveVictory and the scenario WholeMapReveal flag.
        if (world.Globals.Status.Scenario && world.Globals.RevealMap == 0
            && world.Scenario.Flags.WonderObjectives)
        {
            if (!(world.Scenario.Flags.HistoricalAi && wonder == WonderIds.Manhattan))
            {
                return false;
            }
        }
        return world.Globals.WonderCity[wonder] == BuildingQueries.Unbuilt
            && CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, (int)rules.Improvements[39 + wonder].Prerequisite);
    }

    public static bool Improvement(GameState world, RuleTables rules, int owner, CitySlot? city, int item)
        => Improvement(world, rules, owner, city, item, false, out _);

    /// <summary>The same ordered query with a configured reason for an admitted player.</summary>
    public static RuleRejection? CheckImprovement(GameState world, RuleTables rules, int owner, CitySlot? city, int item)
    {
        return Improvement(world, rules, owner, city, item, true, out var rejection)
            ? null : rejection ?? new("production_not_available");
    }

    private static bool Improvement(GameState world, RuleTables rules, int owner, CitySlot? city, int item,
        bool explain, out RuleRejection? rejection)
    {
        rejection = null;
        if (item > BuildingIds.Capitalization)
        {
            return Wonder(world, rules, owner, item - 39);
        }

        bool Knows(int building) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, (int)rules.Improvements[building].Prerequisite);
        if (!Knows(item))
        {
            if (explain)
            {
                rejection = new("requires_building_advance", rules.Improvements[item].Identity.Id)
                { Reference = new(RuleReferenceKind.BuildingPrerequisite, item) };
            }

            return false;
        }

        if (city is not { } slot)
        {
            return true;
        }

        bool Has(int building) => BuildingQueries.HasBuilding(world, slot, building);
        if (Has(item))
        {
            if (explain)
            {
                rejection = new("already_building", rules.Improvements[item].Identity.Id)
                { Reference = new(RuleReferenceKind.Building, item) };
            }

            return false;
        }

        var behavior = rules.Behaviors.Buildings[item];
        var context = new RuleBehaviorContext(world, rules, owner, slot);
        if (!Allows(behavior.Location, context, explain, out rejection)
            || !Allows(behavior.Dependencies, context, explain, out rejection)
            || !Allows(behavior.Plant, context, explain, out rejection))
        {
            return false;
        }
        if (item is >= BuildingIds.Structural and <= BuildingIds.Module)
        {
            return !world.Globals.Rules.Bloodlust && world.Globals.WonderCity[WonderIds.Apollo] != BuildingQueries.Unbuilt
                && (world.Globals.Year > 0 || world.Globals.Status.HasScenario) && !world.Civilizations[owner].SpaceshipFlags.Launched;
        }

        return true;
    }

    private static bool Allows(BoundRuleCondition condition, in RuleBehaviorContext context, bool explain, out RuleRejection? rejection)
    {
        rejection = explain ? RuleBehaviorEvaluation.Check(condition, context) : null;
        return explain ? rejection is null : RuleBehaviorEvaluation.Evaluate(condition, context);
    }
}
