using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Rules;

/// <summary>Borrowed inputs on the simulation lane. Definitions bind once; facts are read when reached.</summary>
public readonly record struct RuleBehaviorContext(GameState World, RuleTables Rules, int Owner,
    CitySlot? City = null, UnitSlot? Unit = null, MapPoint? Location = null, UnitType? SubjectType = null);

/// <summary>M4a ordered, pure policy evaluation. Existing mechanics own effects and significant arithmetic.</summary>
public static class RuleBehaviorEvaluation
{
    public static int Modifier(RuleModifierSite site, in RuleBehaviorContext context) =>
        context.Rules.Hooks?.Modifier(site, context) ?? Operand(context.Rules.Behaviors.Modifiers[(int)site], context);

    // U02 also accepts detached unit values, so a movement query need not invent a pool slot.
    private static UnitType Type(in RuleBehaviorContext context) => context.Unit is { } slot
        ? context.World.Entities.Units.At(slot).Type : context.SubjectType ?? throw Missing("unit");

    public static bool Requirement(RuleRequirementSite site, in RuleBehaviorContext context) =>
        context.Rules.Hooks?.Requirement(site, context) ?? Evaluate(context.Rules.Behaviors.Requirements[(int)site], context);

    public static RuleRejection? RequirementRejection(RuleRequirementSite site, in RuleBehaviorContext context) =>
        context.Rules.Hooks?.Requirement(site, context) is { } allowed
            ? allowed ? null : context.Rules.Hooks.Rejection(site)
            : Check(context.Rules.Behaviors.Requirements[(int)site], context);

    public static bool Evaluate(BoundRuleCondition condition, in RuleBehaviorContext context)
    {
        var world = context.World;
        var rules = context.Rules;
        int owner = context.Owner;
        switch (condition.Fact)
        {
            case RuleFact.True:
                return true;
            case RuleFact.False:
                return false;
            case RuleFact.ScenarioEquals:
            case RuleFact.ScenarioAtLeast:
                if (world.ScenarioVariables.Schema != rules.Behaviors.Scenario || world.ScenarioVariables.Schema is null)
                { throw Missing("matching scenario variables"); }
                var value = world.ScenarioVariables.Read(condition.Reference);
                return condition.Fact == RuleFact.ScenarioEquals ? value == condition.ScenarioValue
                    : value.Integer!.Value >= condition.ScenarioValue!.Integer!.Value;
            case RuleFact.All:
                foreach (var child in condition.Children)
                {
                    if (!Evaluate(child, context))
                    {
                        return false;
                    }
                }

                return true;
            case RuleFact.Any:
                foreach (var child in condition.Children)
                {
                    if (Evaluate(child, context))
                    {
                        return true;
                    }
                }

                return false;
            case RuleFact.Not:
                return !Evaluate(condition.Children[0], context);
            case RuleFact.KnowsAdvance:
                return CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, condition.Reference);
            case RuleFact.KnowsBuildingPrerequisite:
                return CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, (int)rules.Improvements[condition.Reference].Prerequisite);
            case RuleFact.HasBuilding:
                return BuildingQueries.HasBuilding(world, context.City ?? throw Missing("city"), condition.Reference);
            case RuleFact.HasActiveWonder:
                return BuildingQueries.HasWonder(world, rules, owner, condition.Reference);
            case RuleFact.WonderExists:
                return world.Globals.WonderCity[condition.Reference] != BuildingQueries.Unbuilt;
            case RuleFact.Government:
                return (int)world.Civilizations[owner].Government == condition.Reference;
            case RuleFact.UnitRole:
                return (int)rules.Units[Type(context).Value].Role == condition.Reference;
            case RuleFact.UnitType:
                return Type(context).Value == condition.Reference;
            case RuleFact.LocationFlag:
                if (condition.Reference <= (int)RuleLocationFlag.HydroPossible)
                {
                    var flags = world.Entities.Cities.At(context.City ?? throw Missing("city")).Flags;
                    return (RuleLocationFlag)condition.Reference switch
                    { RuleLocationFlag.Coastal => flags.Coastal, RuleLocationFlag.OceanAccess => flags.OceanAccess, _ => flags.HydroPossible };
                }
                var point = context.Location ?? (context.City is { } city ? world.Entities.Cities.At(city).Position : throw Missing("location"));
                var tile = world.Map.TileAt(point);
                return (RuleLocationFlag)condition.Reference switch
                { RuleLocationFlag.River => tile.River, RuleLocationFlag.Ocean => tile.Ocean, RuleLocationFlag.City => tile.City, _ => throw Missing("registered location flag") };
            case RuleFact.KnowsEnabledAdvance:
                int advance = condition.Reference;
                Span<bool> visited = stackalloc bool[RuleLimits.Advances];
                visited.Clear();
                while (advance >= 0 && !rules.Advances[advance].Enabled)
                {
                    if (visited[advance])
                    {
                        throw new InvalidOperationException("Rule operand reached a disabled prerequisite cycle");
                    }

                    visited[advance] = true;
                    advance = (int)rules.Advances[advance].Prerequisites[0];
                }
                return CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, advance);
            default:
                throw Missing("registered condition");
        }
    }

    public static int Operand(BoundRuleOperand operand, in RuleBehaviorContext context) =>
        Evaluate(operand.When, context) ? operand.Then : operand.Otherwise;

    public static RuleRejection? Check(BoundRuleCondition condition, in RuleBehaviorContext context)
    {
        if (condition.Fact == RuleFact.All)
        {
            foreach (var child in condition.Children)
            {
                if (Check(child, context) is { } rejected)
                {
                    return rejected;
                }
            }

            return null;
        }
        if (Evaluate(condition, context))
        {
            return null;
        }

        if (condition.Fact == RuleFact.Not)
        {
            var excluded = condition.Children[0];
            return excluded.Fact switch
            {
                RuleFact.HasBuilding => new("excludes_building", excluded.Identity)
                { Reference = new(RuleReferenceKind.Building, excluded.Reference) },
                RuleFact.HasActiveWonder => new("excludes_wonder", excluded.Identity)
                { Reference = new(RuleReferenceKind.Wonder, excluded.Reference) },
                RuleFact.WonderExists => new("excludes_wonder_exists", excluded.Identity)
                { Reference = new(RuleReferenceKind.Wonder, excluded.Reference) },
                _ => new("rule_requirement")
            };
        }

        string code = condition.Fact switch
        {
            RuleFact.KnowsAdvance or RuleFact.KnowsEnabledAdvance => "requires_advance",
            RuleFact.HasBuilding => "requires_building",
            RuleFact.KnowsBuildingPrerequisite => "requires_building_advance",
            RuleFact.UnitType => "requires_unit_type",
            RuleFact.UnitRole => "requires_unit_role",
            RuleFact.LocationFlag => "requires_location",
            RuleFact.Government => "requires_government",
            RuleFact.HasActiveWonder => "requires_wonder",
            RuleFact.WonderExists => "requires_wonder_exists",
            _ => "rule_requirement"
        };
        RuleReference? reference = condition.Fact switch
        {
            RuleFact.KnowsAdvance or RuleFact.KnowsEnabledAdvance => new(RuleReferenceKind.Advance, condition.Reference),
            RuleFact.HasBuilding => new(RuleReferenceKind.Building, condition.Reference),
            RuleFact.KnowsBuildingPrerequisite => new(RuleReferenceKind.BuildingPrerequisite, condition.Reference),
            RuleFact.HasActiveWonder or RuleFact.WonderExists => new(RuleReferenceKind.Wonder, condition.Reference),
            RuleFact.UnitType => new(RuleReferenceKind.UnitType, condition.Reference),
            RuleFact.UnitRole => new(RuleReferenceKind.UnitRole, condition.Reference),
            RuleFact.Government => new(RuleReferenceKind.Government, condition.Reference),
            RuleFact.LocationFlag => new(RuleReferenceKind.Location, condition.Reference),
            _ => null
        };
        return new(code, condition.Identity) { Reference = reference };
    }

    private static InvalidOperationException Missing(string input) => new("Rule site has no admitted " + input + " input");
}
