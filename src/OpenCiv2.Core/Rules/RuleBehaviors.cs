using System.Text.Json.Serialization;
using OpenCiv2.Base;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Rules;

/// <summary>M4a finite policy sites. These are operands in existing mechanics, not dispatch callbacks.</summary>
public enum RuleRequirementSite
{
    FortressTechnology, AirbaseTechnology, BridgeTechnology, RailroadTechnology,
    FarmlandTechnology, WorkerRole, TransformType, CathedralTechnology
}
public enum RuleModifierSite
{
    ColosseumTechnologyContent, TempleMysticismContent, TempleBurialContent,
    TempleOracleFactor, CathedralCommunismContent, CathedralTheologyContent,
    BarracksGunpowderUpkeep, BarracksMobileWarfareUpkeep, NavalNuclearMovement
}
public enum RuleFact
{
    True, False, All, Any, Not, KnowsAdvance, KnowsBuildingPrerequisite,
    HasBuilding, HasActiveWonder, WonderExists, Government, UnitRole, UnitType,
    LocationFlag, KnowsEnabledAdvance, ScenarioEquals, ScenarioAtLeast
}
public enum RuleLocationFlag { Coastal, OceanAccess, HydroPossible, River, Ocean, City }

/// <summary>Unbound immutable authoring values; ordered children retain short-circuit meaning.</summary>
public sealed record RuleCondition(RuleFact Fact, string? Reference, OwnedList<RuleCondition> Children)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScenarioValue? ScenarioValue { get; init; }
    public static RuleCondition Leaf(RuleFact fact, string? reference = null) => new(fact, reference, new([]));
}
public sealed record RuleOperand(RuleCondition When, int Then, int Otherwise);
public sealed record BuildingBehavior(string Building, RuleCondition Location, RuleCondition Dependencies, RuleCondition Plant);
public sealed record RuleBehaviorDefinitions(OwnedList<RuleCondition> Requirements,
    OwnedList<BuildingBehavior> Buildings, OwnedList<RuleOperand> Modifiers)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScenarioVariableSchema? Scenario { get; init; }
}

/// <summary>Resolved references are numeric; evaluation must never parse IDs or JSON.</summary>
public sealed record BoundRuleCondition(RuleFact Fact, int Reference, string? Identity, OwnedList<BoundRuleCondition> Children)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScenarioValue? ScenarioValue { get; init; }
}
public sealed record BoundRuleOperand(BoundRuleCondition When, int Then, int Otherwise);
public sealed record BoundBuildingBehavior(BoundRuleCondition Location, BoundRuleCondition Dependencies, BoundRuleCondition Plant);
public sealed record BoundRuleBehaviors(OwnedList<BoundRuleCondition> Requirements,
    OwnedList<BoundBuildingBehavior> Buildings, OwnedList<BoundRuleOperand> Modifiers)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ScenarioVariableSchema? Scenario { get; init; }
}

public static class RuleBehaviorSites
{
    public static OwnedList<string> Requirements { get; } = new([
        "terrain.fortress.technology", "terrain.airbase.technology", "terrain.bridge.technology",
        "terrain.railroad.technology", "terrain.farmland.technology", "terrain.worker.role",
        "terrain.transform.type", "building.cathedral.technology"]);
    public static OwnedList<string> Modifiers { get; } = new([
        "building.colosseum.technology-content", "building.temple.mysticism-content",
        "building.temple.burial-content", "building.temple.oracle-factor",
        "building.cathedral.communism-content", "building.cathedral.theology-content",
        "building.barracks.gunpowder-upkeep", "building.barracks.mobile-warfare-upkeep",
        "unit.naval.nuclear-movement"]);
}
