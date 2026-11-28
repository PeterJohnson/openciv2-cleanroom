using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats.Content;

/// <summary>M4a behavior document admission. No source execution or implicit adjacent-file discovery.</summary>
public static class RuleBehaviorContent
{
    public const string ClassicSha256 = "3e52015f0e088cdac8b3b8405f2950fd565e2ad586381a20775ced5aba12318a";
    private static readonly Lazy<RuleBehaviorDefinitions> BuiltinValue = new(() =>
    {
        var bytes = GameplayContent.BuiltinBytes("behaviors.json");
        if (Fingerprint(bytes) != ClassicSha256)
        {
            throw new ContentException("classic-values-required", "builtin behaviors", "trusted behavior fingerprint differs");
        }
        return Parse(bytes);
    });
    public static RuleBehaviorDefinitions Builtin => BuiltinValue.Value;

    public static string Fingerprint(ReadOnlySpan<byte> bytes, string source = "behaviors.json")
    {
        _ = Parse(bytes, source);
        var node = (JsonObject)ContentJson.Parse(bytes, source)!;
        node.Remove("extensions");
        return ContentIdentity.Sha256(ContentJson.CanonicalBytes(node));
    }
    public const int MaximumBytes = 256 * 1024;
    public const int MaximumNodes = 2048;
    public const int MaximumDepth = 8;
    public const int MaximumChildren = 32;

    private static readonly Dictionary<string, RuleFact> Facts = new(StringComparer.Ordinal)
    {
        ["knowsAdvance"] = RuleFact.KnowsAdvance,
        ["knowsBuildingPrerequisite"] = RuleFact.KnowsBuildingPrerequisite,
        ["hasBuilding"] = RuleFact.HasBuilding,
        ["hasActiveWonder"] = RuleFact.HasActiveWonder,
        ["wonderExists"] = RuleFact.WonderExists,
        ["government"] = RuleFact.Government,
        ["unitRole"] = RuleFact.UnitRole,
        ["unitType"] = RuleFact.UnitType,
        ["locationFlag"] = RuleFact.LocationFlag,
        ["knowsEnabledAdvance"] = RuleFact.KnowsEnabledAdvance
    };

    public static RuleBehaviorDefinitions Parse(ReadOnlySpan<byte> bytes, string source = "behaviors.json")
    {
        if (bytes.Length > MaximumBytes)
        {
            throw new ContentException("resource-limit", source, "behavior document exceeds 256 KiB");
        }

        var root = new ContentReader(ContentJson.Parse(bytes, source), source);
        bool extended = root.At("format").Text() == "openciv2-rule-behaviors/2";
        root.Fields(extended ? ["format", "requirements", "buildings", "modifiers", "scenario"] : ["format", "requirements", "buildings", "modifiers"], true);
        root.At("format").Constant(extended ? "openciv2-rule-behaviors/2" : "openciv2-rule-behaviors/1");
        ScenarioVariableSchema? scenario = extended ? Schema(root.At("scenario")) : null;
        int nodes = 0;
        RuleCondition Condition(ContentReader value, int depth = 0)
        {
            if (++nodes > MaximumNodes || depth > MaximumDepth)
            {
                throw new ContentException("resource-limit", value.Path, "condition tree exceeds node/depth budget");
            }

            if (value.Value is JsonValue scalar && scalar.TryGetValue<bool>(out bool constant))
            {
                return RuleCondition.Leaf(constant ? RuleFact.True : RuleFact.False);
            }

            if (value.Value is not JsonObject obj || obj.Count != 1)
            { value.Error("condition must be a Boolean or a single operator"); return null!; }
            string key = obj.First().Key;
            if (key is "scenarioEquals" or "scenarioAtLeast")
            {
                if (!extended)
                { value.Error("scenario conditions require behavior format 2"); }
                return ScenarioCondition(value, key);
            }
            var child = value.At(key);
            if (key is "all" or "any")
            {
                int count = child.ArraySize();
                if (count < 1 || count > MaximumChildren)
                {
                    child.Error("expected 1..32 ordered conditions");
                }

                return new(key == "all" ? RuleFact.All : RuleFact.Any, null,
                    new(Enumerable.Range(0, count).Select(i => Condition(child.Element(i), depth + 1))));
            }
            if (key == "not")
            {
                return new(RuleFact.Not, null, new([Condition(child, depth + 1)]));
            }

            if (!Facts.TryGetValue(key, out var fact))
            { child.Error("unknown condition operator"); }
            return RuleCondition.Leaf(fact, child.Id());
        }
        var requirements = root.At("requirements");
        requirements.Fields(RuleBehaviorSites.Requirements);
        var conditions = new OwnedList<RuleCondition>(RuleBehaviorSites.Requirements.Select(name => Condition(requirements.At(name))));
        var buildings = root.At("buildings");
        if (buildings.ArraySize() != BuildingIds.Capitalization)
        {
            buildings.Error("expected a complete set of 38 ordinary production identities");
        }

        List<BuildingBehavior> policies = [];
        for (int i = 0; i < buildings.ArraySize(); ++i)
        {
            var row = buildings.Element(i);
            row.Fields(["building", "location", "dependencies", "plant"]);
            policies.Add(new(row.At("building").Id(), Condition(row.At("location")),
                Condition(row.At("dependencies")), Condition(row.At("plant"))));
        }
        var modifiers = root.At("modifiers");
        modifiers.Fields(RuleBehaviorSites.Modifiers);
        var operands = new OwnedList<RuleOperand>(RuleBehaviorSites.Modifiers.Select(name =>
        {
            var row = modifiers.At(name);
            row.Fields(["when", "then", "otherwise"]);
            return new RuleOperand(Condition(row.At("when")), row.At("then").Integer(), row.At("otherwise").Integer());
        }));
        return new(conditions, new(policies), operands) { Scenario = scenario };
    }

    private static ScenarioValue Scalar(ContentReader value)
    {
        if (value.Value is JsonValue scalar)
        {
            if (scalar.TryGetValue<bool>(out bool boolean))
            { return new(Boolean: boolean); }
            if (scalar.TryGetValue<int>(out int integer))
            { return new(Integer: integer); }
            if (scalar.TryGetValue<string>(out string? text) && text is not null && text.Length <= ScenarioValue.MaximumTextLength)
            { return new(Text: text); }
        }
        throw new ContentException("invalid-scenario-value", value.Path, "expected an int32, Boolean or text of at most 256 UTF-16 units");
    }
    private static RuleCondition ScenarioCondition(ContentReader value, string key)
    {
        var row = value.At(key);
        row.Fields(["id", "value"]);
        var scalar = Scalar(row.At("value"));
        if (key == "scenarioAtLeast" && scalar.Integer is null)
        { row.Error("scenarioAtLeast requires an integer"); }
        return RuleCondition.Leaf(key == "scenarioAtLeast" ? RuleFact.ScenarioAtLeast : RuleFact.ScenarioEquals, row.At("id").Id())
        with
        { ScenarioValue = scalar };
    }
    private static ScenarioVariableSchema Schema(ContentReader value)
    {
        value.Fields(["version", "variables"]);
        uint version = (uint)value.At("version").Integer(1, int.MaxValue);
        var variables = value.At("variables");
        int count = variables.ArraySize();
        if (count is < 1 or > ScenarioVariableSchema.MaximumVariables)
        { variables.Error("expected 1..128 declared scenario variables"); }
        var definitions = new List<ScenarioVariableDefinition>();
        for (int i = 0; i < count; ++i)
        {
            var row = variables.Element(i);
            row.Fields(["id", "initial"]);
            definitions.Add(new(row.At("id").Id(), Scalar(row.At("initial"))));
        }
        var schema = new ScenarioVariableSchema(version, new(definitions.OrderBy(d => d.Id, StringComparer.Ordinal)));
        try
        { schema.Validate(); }
        catch (ArgumentException error) { value.Error(error.Message); }
        return schema;
    }

    // Fixed classic identities are an explicit profile, never inferred from labels or array order.
    private static readonly Dictionary<string, int> Advances = new(StringComparer.Ordinal)
    {
        ["advance.construction"] = AdvanceIds.Construction,
        ["advance.radio"] = AdvanceIds.Radio,
        ["advance.bridge-building"] = AdvanceIds.BridgeBuilding,
        ["advance.railroad"] = AdvanceIds.Railroad,
        ["advance.refrigeration"] = AdvanceIds.Refrigeration,
        ["advance.electronics"] = AdvanceIds.Electronics,
        ["advance.mysticism"] = AdvanceIds.Mysticism,
        ["advance.ceremonial-burial"] = AdvanceIds.CeremonialBurial,
        ["advance.monotheism"] = AdvanceIds.Monotheism,
        ["advance.communism"] = AdvanceIds.Communism,
        ["advance.theology"] = AdvanceIds.Theology,
        ["advance.gunpowder"] = AdvanceIds.Gunpowder,
        ["advance.mobile-warfare"] = AdvanceIds.MobileWarfare,
        ["advance.nuclear-power"] = AdvanceIds.NuclearPower
    };
    private static readonly Dictionary<string, int> Buildings = new(StringComparer.Ordinal)
    {
        ["building.palace"] = BuildingIds.Palace,
        ["building.barracks"] = BuildingIds.Barracks,
        ["building.granary"] = BuildingIds.Granary,
        ["building.temple"] = BuildingIds.Temple,
        ["building.marketplace"] = BuildingIds.Marketplace,
        ["building.library"] = BuildingIds.Library,
        ["building.courthouse"] = BuildingIds.Courthouse,
        ["building.city-walls"] = BuildingIds.CityWalls,
        ["building.aqueduct"] = BuildingIds.Aqueduct,
        ["building.bank"] = BuildingIds.Bank,
        ["building.cathedral"] = BuildingIds.Cathedral,
        ["building.university"] = BuildingIds.University,
        ["building.mass-transit"] = BuildingIds.MassTransit,
        ["building.colosseum"] = BuildingIds.Colosseum,
        ["building.factory"] = BuildingIds.Factory,
        ["building.manufacturing-plant"] = BuildingIds.ManufacturingPlant,
        ["building.sdi-defense"] = BuildingIds.SdiDefense,
        ["building.recycling-center"] = BuildingIds.RecyclingCenter,
        ["building.power-plant"] = BuildingIds.PowerPlant,
        ["building.hydro-plant"] = BuildingIds.HydroPlant,
        ["building.nuclear-plant"] = BuildingIds.NuclearPlant,
        ["building.stock-exchange"] = BuildingIds.StockExchange,
        ["building.sewer-system"] = BuildingIds.SewerSystem,
        ["building.supermarket"] = BuildingIds.Supermarket,
        ["building.superhighways"] = BuildingIds.Superhighways,
        ["building.research-lab"] = BuildingIds.ResearchLab,
        ["building.sam-battery"] = BuildingIds.SamBattery,
        ["building.coastal-fortress"] = BuildingIds.CoastalFortress,
        ["building.solar-plant"] = BuildingIds.SolarPlant,
        ["building.harbor"] = BuildingIds.Harbor,
        ["building.offshore-platform"] = BuildingIds.OffshorePlatform,
        ["building.airport"] = BuildingIds.Airport,
        ["building.police-station"] = BuildingIds.PoliceStation,
        ["building.port-facility"] = BuildingIds.PortFacility,
        ["building.structural"] = BuildingIds.Structural,
        ["building.component"] = BuildingIds.Component,
        ["building.module"] = BuildingIds.Module,
        ["building.capitalization"] = BuildingIds.Capitalization,
    };
    private static readonly Dictionary<string, int> Wonders = new(StringComparer.Ordinal)
    {
        ["wonder.pyramids"] = WonderIds.Pyramids,
        ["wonder.michelangelo"] = WonderIds.Michelangelo,
        ["wonder.seti"] = WonderIds.Seti,
        ["wonder.womens-suffrage"] = WonderIds.WomensSuffrage,
        ["wonder.hoover-dam"] = WonderIds.HooverDam,
        ["wonder.oracle"] = WonderIds.Oracle
    };
    private static readonly string[] Roles = ["attack", "defend", "naval-superiority", "air-superiority", "sea-transport", "settle", "diplomacy", "trade"];
    private static readonly string[] Flags = ["coastal", "ocean-access", "hydro-possible", "river", "ocean", "city"];

    private static Func<RuleCondition, bool, bool, bool, bool, BoundRuleCondition> ConditionBinder(RuleDefinitions rules, ScenarioVariableSchema? scenario = null)
    {
        if (rules.Advances.Count != RuleLimits.Advances || rules.Improvements.Count != RuleLimits.Improvements
            || rules.Units.Count != RuleLimits.UnitTypes)
        {
            throw new ContentException("incomplete-rules", "behaviors", "selected rule catalogs must have their declared capacities");
        }

        static Dictionary<string, int> Catalog(IEnumerable<string> ids, int offset = 0)
        {
            Dictionary<string, int> result = new(StringComparer.Ordinal);
            int index = offset;
            foreach (string id in ids)
            {
                if (id.Length != 0 && !result.TryAdd(id, index))
                {
                    throw new ContentException("duplicate-identity", id, "ambiguous rule identity");
                }

                ++index;
            }
            return result;
        }
        var advances = Catalog(rules.Advances.Select(a => a.Identity.Id));
        var buildings = Catalog(rules.Improvements.Select(a => a.Identity.Id));
        var units = Catalog(rules.Units.Select(a => a.Identity.Id));
        int Resolve(RuleFact fact, string id)
        {
            int Explicit(Dictionary<string, int> custom, Dictionary<string, int> canonical, int maximum)
            {
                if (canonical.TryGetValue(id, out int fixedSlot))
                {
                    if (custom.TryGetValue(id, out int claimed) && claimed != fixedSlot)
                    {
                        throw new ContentException("identity-conflict", id, "canonical identity assigned to a different slot");
                    }

                    return fixedSlot;
                }
                if (custom.TryGetValue(id, out int slot) && slot >= 0 && slot < maximum)
                {
                    return slot;
                }

                throw new ContentException("unresolved-reference", id, "identity is not in the selected rule profile");
            }
            switch (fact)
            {
                case RuleFact.KnowsAdvance:
                case RuleFact.KnowsEnabledAdvance:
                    return Explicit(advances, Advances, RuleLimits.Advances);
                case RuleFact.HasBuilding:
                case RuleFact.KnowsBuildingPrerequisite:
                    return Explicit(buildings, Buildings, 39);
                case RuleFact.HasActiveWonder:
                case RuleFact.WonderExists:
                    var wonderRules = Catalog(rules.Improvements.Skip(39).Select(a => a.Identity.Id));
                    return Explicit(wonderRules, Wonders, RuleLimits.Wonders);
                case RuleFact.UnitType:
                    return Explicit(units, new(StringComparer.Ordinal) { ["unit.engineers"] = UnitTypeIds.Engineers }, RuleLimits.UnitTypes);
                case RuleFact.Government:
                    return Named(GameplayNames.Governments, id);
                case RuleFact.UnitRole:
                    return Named(Roles, id);
                case RuleFact.LocationFlag:
                    return Named(Flags, id);
                default:
                    throw new ContentException("invalid-condition", id, "operator has no identity operand");
            }
        }
        static int Named(IEnumerable<string> values, string id)
        {
            int slot = 0;
            foreach (string value in values)
            { if (value == id) { return slot; } ++slot; }
            throw new ContentException("unresolved-reference", id, "unknown fixed identity");
        }
        BoundRuleCondition BindCondition(RuleCondition condition, bool city, bool unit, bool location, bool walk = false)
        {
            if (condition.Fact is RuleFact.HasBuilding && !city
                || condition.Fact is RuleFact.UnitRole or RuleFact.UnitType && !unit
                || condition.Fact == RuleFact.LocationFlag && (!location || !city && condition.Reference is "coastal" or "ocean-access" or "hydro-possible")
                || condition.Fact == RuleFact.KnowsEnabledAdvance && !walk)
            {
                throw new ContentException("unsupported-input", condition.Reference ?? "condition", "fact is unavailable at this site");
            }

            if (condition.Fact is RuleFact.ScenarioEquals or RuleFact.ScenarioAtLeast)
            {
                int index = scenario?.Definitions.ToList().FindIndex(d => d.Id == condition.Reference) ?? -1;
                if (condition.Children.Count != 0 || index < 0 || condition.ScenarioValue is null || !scenario!.Definitions[index].Initial.SameType(condition.ScenarioValue)
                    || condition.Fact == RuleFact.ScenarioAtLeast && condition.ScenarioValue.Integer is null)
                { throw new ContentException("invalid-scenario-input", condition.Reference ?? "condition", "undeclared or incorrectly typed scenario fact"); }
                condition.ScenarioValue.Validate();
                return new(condition.Fact, index, condition.Reference, new([])) { ScenarioValue = condition.ScenarioValue };
            }
            if (condition.ScenarioValue is not null)
            { throw new ContentException("invalid-condition", condition.Reference ?? "condition", "only scenario facts accept a scalar operand"); }
            int reference = condition.Reference is { } id ? Resolve(condition.Fact, id) : -1;
            return new(condition.Fact, reference, condition.Reference,
                new(condition.Children.Select(c => BindCondition(c, city, unit, location, walk))));
        }
        return BindCondition;
    }

    internal static (bool City, bool Unit, bool Location, bool Walk) HookInputs(string site)
    {
        int requirement = RuleBehaviorSites.Requirements.ToList().IndexOf(site);
        if (requirement >= 0)
        {
            return (requirement == (int)RuleRequirementSite.CathedralTechnology,
            requirement is (int)RuleRequirementSite.WorkerRole or (int)RuleRequirementSite.TransformType,
            requirement != (int)RuleRequirementSite.CathedralTechnology, false);
        }

        int modifier = RuleBehaviorSites.Modifiers.ToList().IndexOf(site);
        if (modifier >= 0)
        {
            return (modifier < 6, modifier == (int)RuleModifierSite.NavalNuclearMovement, false,
            modifier == (int)RuleModifierSite.BarracksMobileWarfareUpkeep);
        }

        throw new ContentException("unknown-hook-site", site, "site has no pure-hook input contract");
    }

    internal static BoundRuleCondition BindHookFact(RuleCondition fact, string site, RuleDefinitions rules)
    {
        var inputs = HookInputs(site);
        return ConditionBinder(rules, rules.Behaviors.Scenario)(fact, inputs.City, inputs.Unit, inputs.Location, inputs.Walk);
    }

    internal static BoundRuleCondition BindCalculationFact(RuleCondition fact, RuleDefinitions rules) =>
        ConditionBinder(rules, rules.Behaviors.Scenario)(fact, true, false, true, true);

    internal static RuleCondition ParseHookFact(ContentReader value)
    {
        if (value.Value is JsonValue scalar && scalar.TryGetValue<bool>(out bool constant))
        {
            return RuleCondition.Leaf(constant ? RuleFact.True : RuleFact.False);
        }

        if (value.Value is not JsonObject obj || obj.Count != 1)
        { value.Error("expected one declared Boolean fact"); return null!; }
        string key = obj.First().Key;
        if (key is "scenarioEquals" or "scenarioAtLeast")
        { return ScenarioCondition(value, key); }
        if (!Facts.TryGetValue(key, out var fact))
        {
            value.Error("unknown Boolean fact");
        }

        return RuleCondition.Leaf(fact, value.At(key).Id());
    }

    public static BoundRuleBehaviors Bind(RuleBehaviorDefinitions definitions, RuleDefinitions rules)
    {
        definitions.Scenario?.Validate();
        var bind = ConditionBinder(rules, definitions.Scenario);
        BoundRuleCondition BindCondition(RuleCondition condition, bool city, bool unit, bool location, bool walk = false) =>
            bind(condition, city, unit, location, walk);
        if (definitions.Requirements.Count != RuleBehaviorSites.Requirements.Count || definitions.Modifiers.Count != RuleBehaviorSites.Modifiers.Count)
        {
            throw new ContentException("incomplete-behaviors", "behaviors", "all named sites must be supplied");
        }

        var requirements = new OwnedList<BoundRuleCondition>(definitions.Requirements.Select((c, i) => BindCondition(c,
            i == (int)RuleRequirementSite.CathedralTechnology,
            i is (int)RuleRequirementSite.WorkerRole or (int)RuleRequirementSite.TransformType,
            i != (int)RuleRequirementSite.CathedralTechnology)));
        BoundBuildingBehavior[] policies = new BoundBuildingBehavior[39];
        foreach (var row in definitions.Buildings)
        {
            int item = BindCondition(RuleCondition.Leaf(RuleFact.HasBuilding, row.Building), true, false, false).Reference;
            if (item is < 1 or > 38 || policies[item] is not null)
            {
                throw new ContentException("duplicate-identity", row.Building, "expected each ordinary production identity once");
            }

            policies[item] = new(BindCondition(row.Location, true, false, true), BindCondition(row.Dependencies, true, false, true), BindCondition(row.Plant, true, false, true));
        }
        if (policies.Skip(1).Any(p => p is null))
        {
            throw new ContentException("incomplete-behaviors", "buildings", "missing ordinary production identity");
        }
        // Slot zero is the reserved non-production entry, never a configurable building.
        var yes = new BoundRuleCondition(RuleFact.True, -1, null, new([]));
        policies[0] = new(yes, yes, yes);
        var operands = new OwnedList<BoundRuleOperand>(definitions.Modifiers.Select((value, i) =>
            new BoundRuleOperand(BindCondition(value.When, i < 6, i == (int)RuleModifierSite.NavalNuclearMovement, false,
                i == (int)RuleModifierSite.BarracksMobileWarfareUpkeep), value.Then, value.Otherwise)));
        return new(requirements, new(policies), operands) { Scenario = definitions.Scenario };
    }
}
