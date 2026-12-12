using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Content;

/// <summary>Native authoring documents for accepted live S04 edits. Unchanged source
/// operands and stable IDs survive; this is a fresh-rule installation, not a process snapshot.</summary>
public sealed record NativeRuleEdits(OwnedList<byte>? Rules, OwnedList<byte>? Compatibility)
{
    public static NativeRuleEdits Capture(ResolvedPack pack, RuleState live)
    {
        var input = NativeRules.Load(pack).Input;
        input = RuleCompatibility.PreserveUnitFlags(input, input with { Definitions = input.Definitions with { Behaviors = RuleBehaviorContent.Bind(pack.Gameplay.Bundle.Behaviors, input.Definitions) } });
        var initial = new RuleState();
        new RuleInstaller(input, initial).Load(true);
        var before = initial.Definitions.Snapshot();
        var after = live.Definitions.Snapshot();
        if (live.DoubleMovementApplied)
        { throw Unsupported("units", "export requires the single-player movement profile"); }
        if (!after.Tribes.Equals(before.Tribes))
        { throw Unsupported("tribes", "live tribe definitions differ outside the supported S04 fields"); }
        var rules = pack.Components["rules"].Read().AsObject();
        bool changed = false;
        JsonObject Row(string table, string id) => rules[table]!.AsArray().Single(r => (string?)r!["id"] == id)!.AsObject();
        void Number(JsonObject row, string field, int old, int value)
        { if (old != value) { row[field] = value; changed = true; } }
        void Text(JsonObject row, string field, string old, string value)
        { if (old != value) { row[field] = value; changed = true; } }
        void Node<T>(JsonObject row, string field, T old, T value, Func<T, JsonNode> encode)
        { if (!EqualityComparer<T>.Default.Equals(old, value)) { row[field] = encode(value); changed = true; } }
        JsonNode Advance(AdvanceReference value) => value switch
        {
            AdvanceReference.None => new JsonObject { ["special"] = "none" },
            AdvanceReference.Never => new JsonObject { ["special"] = "never" },
            _ when (short)value >= 0 && (short)value < RuleLimits.Advances => new JsonObject { ["advance"] = after.Advances[(short)value].Identity.Id },
            _ => throw Unsupported("advance", "reference is outside the native domain")
        };
        JsonNode Terrain(TerrainResult value) => value switch
        {
            TerrainResult.NoResult => new JsonObject { ["special"] = "no-result" },
            TerrainResult.ImproveInPlace => new JsonObject { ["special"] = "improve-in-place" },
            _ when (short)value >= 0 && (short)value < RuleLimits.BaseTerrains => new JsonObject { ["terrain"] = after.Terrain[(short)value].Identity.Id },
            _ => throw Unsupported("terrain", "work result is outside the native base-terrain domain")
        };
        JsonNode Work(TerrainWork value) => new JsonObject
        { ["result"] = Terrain(value.Result), ["yieldBonus"] = value.YieldBonus, ["workTurns"] = value.WorkTurns, ["aiGovernmentThreshold"] = value.AiGovernmentThreshold };
        var oldCosmic = CosmicConversion.Encode(before.Cosmic);
        var newCosmic = CosmicConversion.Encode(after.Cosmic);
        for (int i = 0; i < oldCosmic.Length; ++i)
        { Number(rules["globalRules"]!.AsObject(), NativeRules.CosmicNames[i], oldCosmic[i], newCosmic[i]); }
        for (int i = 0; i < RuleLimits.Advances; ++i)
        {
            var old = before.Advances[i];
            var value = after.Advances[i];
            var row = Row("advances", old.Identity.Id);
            Text(row, "name", old.Identity.Name, value.Identity.Name);
            Number(row, "aiValue", old.AiValue, value.AiValue);
            Number(row, "civilizedAiModifier", old.CivilizedAiModifier, value.CivilizedAiModifier);
            Node(row, "prerequisites", old.Prerequisites, value.Prerequisites, values => new JsonArray(values.Select(Advance).ToArray()));
            Node(row, "epoch", old.Epoch, value.Epoch, v => Named((byte)v, ["ancient", "renaissance", "industrial", "modern"], "advances/epoch"));
            Node(row, "category", old.Category, value.Category, v => Named((byte)v, ["military", "economic", "social", "academic", "applied"], "advances/category"));
        }
        for (int i = 0; i < RuleLimits.Improvements; ++i)
        {
            var old = before.Improvements[i];
            var value = after.Improvements[i];
            var row = Row("improvements", old.Identity.Id);
            Text(row, "name", old.Identity.Name, value.Identity.Name);
            Number(row, "costRows", old.CostRows, value.CostRows);
            Number(row, "upkeep", old.Upkeep, value.Upkeep);
            Node(row, "prerequisite", old.Prerequisite, value.Prerequisite, Advance);
        }
        for (int i = 0; i < RuleLimits.Wonders; ++i)
        {
            string id = before.Improvements[i + RuleLimits.BuildingTypes].Identity.Id;
            var row = rules["wonderObsolescence"]!.AsArray().Single(r => (string?)r!["wonder"] == id)!.AsObject();
            Node(row, "advance", before.WonderObsolescence[i], after.WonderObsolescence[i], Advance);
        }
        for (int i = 0; i < RuleLimits.UnitTypes; ++i)
        {
            var old = before.Units[i];
            var value = after.Units[i];
            var row = Row("units", old.Identity.Id);
            Text(row, "name", old.Identity.Name, value.Identity.Name);
            Node(row, "prerequisite", old.Prerequisite, value.Prerequisite, Advance);
            Node(row, "obsoleteBy", old.ObsoleteBy, value.ObsoleteBy, Advance);
            Node(row, "domain", old.Domain, value.Domain, v => Named((byte)v, ["land", "air", "sea"], "units/domain"));
            Node(row, "role", old.Role, value.Role, v => Named((byte)v,
                ["attack", "defend", "naval-superiority", "air-superiority", "sea-transport", "settle", "diplomacy", "trade"], "units/role"));
            if (RuleNormalization.Movement(input.MovementPoints[i], after.Cosmic.RoadMovementMultiplier) != value.Movement)
            {
                int points = Enumerable.Range(0, 256).FirstOrDefault(p => RuleNormalization.Movement(p, after.Cosmic.RoadMovementMultiplier) == value.Movement, -1);
                if (points < 0)
                { throw Unsupported("units/" + value.Identity.Id, "movement has no whole-point representation under the current road multiplier"); }
                row["movementPoints"] = points;
                changed = true;
            }
            Number(row, "range", old.Range, value.Range);
            Number(row, "attack", old.Attack, value.Attack);
            Number(row, "defense", old.Defense, value.Defense);
            Number(row, "hitPoints", old.HitPoints, value.HitPoints);
            Number(row, "firepower", old.Firepower, value.Firepower);
            Number(row, "costRows", old.CostRows, value.CostRows);
            Number(row, "capacity", old.Capacity, value.Capacity);
            Node(row, "abilities", old.Abilities, value.Abilities, v => new JsonArray(Enumerable.Range(0, 15)
                .Where(bit => (StateConversion.EncodeUnitAbilities(v) & (1U << bit)) != 0).Select(bit => (JsonNode)JsonValue.Create(NativeRules.AbilityNames[bit])!).ToArray()));
        }
        for (int i = 0; i < RuleLimits.Terrains; ++i)
        {
            var old = before.Terrain[i];
            var value = after.Terrain[i];
            var row = Row("terrain", old.Identity.Id);
            Text(row, "name", old.Identity.Name, value.Identity.Name);
            Number(row, "movementCost", old.MovementCost, value.MovementCost);
            Node(row, "defenseMultiplier", old.DefenseFactor, value.DefenseFactor, v => new JsonObject { ["numerator"] = v, ["denominator"] = 2 });
            Number(row, "food", old.Food, value.Food);
            Number(row, "shields", old.Shields, value.Shields);
            Number(row, "trade", old.Trade, value.Trade);
            if (i < RuleLimits.BaseTerrains)
            {
                if (value.Work is null)
                { throw Unsupported("terrain", "base terrain has no work definition"); }
                Node(row, "irrigation", old.Work!.Irrigation, value.Work.Irrigation, Work);
                Node(row, "mining", old.Work.Mining, value.Work.Mining, Work);
                Node(row, "transformation", old.Work.Transformation, value.Work.Transformation, Terrain);
            }
        }
        for (int i = 0; i < RuleLimits.Governments; ++i)
        {
            var old = before.Governments[i];
            var value = after.Governments[i];
            var row = Row("governments", old.Identity.Id);
            Text(row, "name", old.Identity.Name, value.Identity.Name);
            Text(row, "maleTitle", old.Titles.Male, value.Titles.Male);
            Text(row, "femaleTitle", old.Titles.Female, value.Titles.Female);
        }
        for (int i = 0; i < RuleLimits.Commodities; ++i)
        { Text(Row("commodities", before.Commodities[i].Id), "name", before.Commodities[i].Name, after.Commodities[i].Name); }
        var tribes = new List<TribeRule>();
        for (int i = 0; i < RuleLimits.Tribes; ++i)
        {
            var old = initial.Leaders[i];
            var value = live.Leaders[i];
            var row = Row("tribes", before.Tribes[i].Id);
            if (value.CityStyle is < 0 or > 3)
            { throw Unsupported("tribes/" + before.Tribes[i].Id, "native city style must be in 0..3"); }
            Number(row, "cityStyle", old.CityStyle, value.CityStyle);
            var personality = row["personality"]!.AsObject();
            Number(personality, "aggression", old.Attack, value.Attack);
            Number(personality, "expansion", old.Expand, value.Expand);
            Number(personality, "civilizationPreference", old.Civilize, value.Civilize);
            var titles = after.Governments.Select(g => g.Titles).ToArray();
            foreach (var title in input.TitleOverrides[i])
            { titles[(int)title.Government] = title.Titles; }
            // A new scenario installs the accepted tribe parameters as defaults. Its F06
            // world separately retains existing rulers' names/titles and naming cursors.
            tribes.Add(before.Tribes[i] with { CityStyle = (byte)value.CityStyle, Personality = new([value.Attack, value.Expand, value.Civilize]), Titles = new(titles) });
        }
        var flags = RuleCompatibility.CaptureUnitFlags(live.Definitions) ?? new(new uint[RuleLimits.UnitTypes]);
        if (flags.Any(f => (f & ~0x8000u) != 0))
        { throw Unsupported("retainedUnitFlags", "native version 1 admits only unassigned position 15"); }
        JsonObject? compatibility = null;
        if (!flags.Equals(RuleCompatibility.CaptureUnitFlags(input)))
        {
            compatibility = pack.Compatibility?.Read().AsObject()
                ?? throw Unsupported("retainedUnitFlags", "adding retained flags requires an explicit compatibility mapping");
            compatibility["retainedUnitFlags"] = new JsonArray(Enumerable.Range(0, flags.Count).Where(i => flags[i] != 0)
                .Select(i => (JsonNode)new JsonObject { ["unit"] = after.Units[i].Identity.Id, ["positions"] = new JsonArray(JsonValue.Create(15)) }).ToArray());
        }
        var edits = new NativeRuleEdits(changed ? new(ContentJson.CanonicalBytes(rules)) : null,
            compatibility is null ? null : new(ContentJson.CanonicalBytes(compatibility)));
        var restoredInput = NativeRules.Load(edits.Apply(pack)).Input;
        restoredInput = RuleCompatibility.PreserveUnitFlags(restoredInput, restoredInput with { Definitions = restoredInput.Definitions with { Behaviors = RuleBehaviorContent.Bind(pack.Gameplay.Bundle.Behaviors, restoredInput.Definitions) } });
        var restored = new RuleState();
        new RuleInstaller(restoredInput, restored).Load(true);
        if (restored.Definitions.Snapshot() != after with { Tribes = new(tribes) }
            || !TribeRuleState.Capture(restored).Equals(TribeRuleState.Capture(live))
            || !flags.Equals(RuleCompatibility.CaptureUnitFlags(restoredInput)))
        { throw Unsupported("rules", "fresh native installation cannot preserve the accepted definitions"); }
        return edits;
    }

    /// <summary>Semantic preview only. Archive publication assigns the final source ownership.</summary>
    internal ResolvedPack Apply(ResolvedPack pack)
    {
        ResolvedDocument Document(string name, OwnedList<byte> bytes)
            => new(new(pack.Manifests[^1].Pack, new(name, "export:" + name, ContentIdentity.Sha256(bytes.ToArray())), bytes), ContentJson.Parse(bytes.ToArray(), name) ?? throw Unsupported(name, "expected a document"));
        return pack with
        {
            Components = Rules is null ? pack.Components : pack.Components.SetItem("rules", Document("current-rules.json", Rules)),
            Compatibility = Compatibility is null ? pack.Compatibility : Document("current-compatibility.json", Compatibility)
        };
    }
    private static JsonNode Named(byte value, string[] names, string field) => value < names.Length
        ? JsonValue.Create(names[value])! : throw Unsupported(field, "code is outside the native named domain");
    private static ContentException Unsupported(string field, string message) => new("unsupported-native-edit", field, message);
}
