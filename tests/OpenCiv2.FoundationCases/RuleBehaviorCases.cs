using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static JsonNode BehaviorDocument() => ContentJson.Parse(GameplayContent.BuiltinBytes("behaviors.json"), "authored behaviors")!;
    private static byte[] BehaviorBytes(JsonNode node) => Encoding.UTF8.GetBytes(node.ToJsonString());
    private static BundleInput BehaviorBundle(JsonNode? document = null)
    {
        var input = new BundleInput();
        input.Manifest["format"] = "openciv2-gameplay/2";
        input.Files["behaviors.json"] = document is null ? GameplayContent.BuiltinBytes("behaviors.json") : BehaviorBytes(document);
        input.Manifest["behaviors"] = new JsonObject { ["path"] = "behaviors.json", ["sha256"] = ContentIdentity.Sha256(input.Files["behaviors.json"]) };
        input.Manifest["hooks"] = new JsonArray();
        return input;
    }

    // M4a-01: exact bytes, explicit v1 mapping and semantic identity; no adjacent discovery.
    private static void RuleBehaviorBundleSelection()
    {
        var old = new BundleInput(); old.Files["behaviors.json"] = Encoding.UTF8.GetBytes("malformed nearby file");
        var v1 = old.Load(); Equal(6, old.Requests.Count); Equal(RuleBehaviorContent.ClassicSha256, v1.BehaviorSha256);
        var input = BehaviorBundle(); var v2 = input.Load(true);
        Equal(7, input.Requests.Count); Equal(true, v2.ClassicValues); Equal(false, v2.CustomMode);
        Equal(v1.Behaviors, v2.Behaviors); Equal(false, v1.SemanticSha256 == v2.SemanticSha256);
        Equal(RuleBehaviorContent.ClassicSha256, RuleBehaviorContent.Fingerprint(GameplayContent.BuiltinBytes("behaviors.json")));
        var custom = BehaviorDocument(); custom["requirements"]!["terrain.fortress.technology"] = new JsonObject { ["knowsAdvance"] = "advance.radio" };
        var changed = BehaviorBundle(custom); ContentError("classic-values-required", () => changed.Load());
        changed.Custom(); var loaded = changed.Load(); Equal(false, loaded.ClassicValues); Equal(true, loaded.CustomMode);
        Equal(false, loaded.BehaviorSha256 == v1.BehaviorSha256);
        ContentError("classic-values-required", () => changed.Load(true));
        input.Files["behaviors.json"][0] ^= 1;
        ContentError("hash-mismatch", () => input.Load());
        var pristine = BehaviorBundle().Load(); Equal(v2.Behaviors, pristine.Behaviors);
    }

    // Declared sites reject unavailable facts and unresolved or conflicting identities before use.
    private static void RuleBehaviorBindingAdmission()
    {
        var definitions = new RuleDefinitions();
        var bound = RuleBehaviorContent.Bind(RuleBehaviorContent.Builtin, definitions);
        Equal(AdvanceIds.Construction, bound.Requirements[(int)RuleRequirementSite.FortressTechnology].Reference);
        var custom = BehaviorDocument();
        custom["requirements"]!["terrain.fortress.technology"] = new JsonObject { ["knowsAdvance"] = "authored.masonry" };
        var parsed = RuleBehaviorContent.Parse(BehaviorBytes(custom));
        ContentError("unresolved-reference", () => RuleBehaviorContent.Bind(parsed, definitions));
        var advances = definitions.Advances.ToArray(); advances[47] = advances[47] with { Identity = new("authored.masonry", "Localized stonework") };
        var customRules = definitions with { Advances = new(advances) };
        Equal(47, RuleBehaviorContent.Bind(parsed, customRules).Requirements[0].Reference);
        advances[47] = advances[47] with { Identity = new("advance.radio", "Misleading canonical name") };
        ContentError("identity-conflict", () => RuleBehaviorContent.Bind(RuleBehaviorContent.Builtin, customRules with { Advances = new(advances) }));
        custom["requirements"]!["terrain.fortress.technology"] = new JsonObject { ["hasBuilding"] = "building.palace" };
        ContentError("unsupported-input", () => RuleBehaviorContent.Bind(RuleBehaviorContent.Parse(BehaviorBytes(custom)), definitions));
        custom = BehaviorDocument(); custom["modifiers"]!["building.colosseum.technology-content"]!["when"] = new JsonObject { ["knowsEnabledAdvance"] = "advance.mobile-warfare" };
        ContentError("unsupported-input", () => RuleBehaviorContent.Bind(RuleBehaviorContent.Parse(BehaviorBytes(custom)), definitions));
        custom = BehaviorDocument(); custom["buildings"]![1]!["building"] = "building.palace";
        ContentError("duplicate-identity", () => RuleBehaviorContent.Bind(RuleBehaviorContent.Parse(BehaviorBytes(custom)), definitions));
    }

    // Owner contracts: live prerequisite reads, short-circuit failures and distinct disabled walks.
    private static void RuleBehaviorOrderedLiveEvaluation()
    {
        var f = new AvailabilityFixture(); var d = f.Data;
        var bound = RuleBehaviorContent.Bind(RuleBehaviorContent.Builtin, new());
        var actor = new RuleBehaviorContext(d.World, d.Rules, 1);
        var city = actor with { City = new(0) };
        var fortress = bound.Requirements[(int)RuleRequirementSite.FortressTechnology];
        Equal(new RuleRejection("requires_advance", "advance.construction") { Reference = new(RuleReferenceKind.Advance, AdvanceIds.Construction) }, RuleBehaviorEvaluation.Check(fortress, actor));
        d.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Construction);
        Equal(null, RuleBehaviorEvaluation.Check(fortress, actor));
        var bank = bound.Buildings[BuildingIds.Bank].Dependencies;
        f.Has(BuildingIds.Marketplace); d.Rules.Improvements[BuildingIds.Marketplace] = d.Rules.Improvements[BuildingIds.Marketplace] with { Prerequisite = (AdvanceReference)5 };
        Equal(false, RuleBehaviorEvaluation.Evaluate(bank, city));
        d.World.Civilizations[1].Advances = d.World.Civilizations[1].Advances.With(5);
        Equal(true, RuleBehaviorEvaluation.Evaluate(bank, city));
        d.Rules.Improvements[BuildingIds.Marketplace] = d.Rules.Improvements[BuildingIds.Marketplace] with { Prerequisite = AdvanceReference.Never };
        Equal(false, RuleBehaviorEvaluation.Evaluate(bank, city));
        var no = new BoundRuleCondition(RuleFact.False, -1, null, new([]));
        var yes = no with { Fact = RuleFact.True };
        var has = new BoundRuleCondition(RuleFact.HasBuilding, BuildingIds.Palace, "building.palace", new([]));
        Equal(false, RuleBehaviorEvaluation.Evaluate(new(RuleFact.All, -1, null, new([no, has])), actor));
        Equal(true, RuleBehaviorEvaluation.Evaluate(new(RuleFact.Any, -1, null, new([yes, has])), actor));
        Throws<InvalidOperationException>(() => RuleBehaviorEvaluation.Evaluate(new(RuleFact.All, -1, null, new([yes, has])), actor));
        var upkeep = bound.Modifiers[(int)RuleModifierSite.BarracksMobileWarfareUpkeep];
        d.Rules.Advances[AdvanceIds.MobileWarfare] = new() { Enabled = false, Prerequisites = new([(AdvanceReference)5, AdvanceReference.None]) };
        d.Rules.Advances[5] = new() { Enabled = true };
        Equal(1, RuleBehaviorEvaluation.Operand(upkeep, actor));
        Equal(false, RuleBehaviorEvaluation.Evaluate(upkeep.When with { Fact = RuleFact.KnowsAdvance }, actor));
        d.Rules.Advances[5] = new() { Enabled = false, Prerequisites = new([(AdvanceReference)AdvanceIds.MobileWarfare, AdvanceReference.None]) };
        Throws<InvalidOperationException>(() => RuleBehaviorEvaluation.Operand(upkeep, actor));
        for (int repeat = 0; repeat < 10; ++repeat) Equal(null, RuleBehaviorEvaluation.Check(fortress, actor));
        Equal(default(AdvanceSet).With(AdvanceIds.Construction).With(5), d.World.Civilizations[1].Advances);
    }

    private static void RuleBehaviorDocumentAdmission()
    {
        var document = BehaviorDocument(); document["unknown"] = true;
        ContentError("invalid-content", () => RuleBehaviorContent.Parse(BehaviorBytes(document)));
        document = BehaviorDocument(); document["requirements"]!["terrain.worker.role"] = new JsonObject { ["execute"] = "script.lua" };
        ContentError("invalid-content", () => RuleBehaviorContent.Parse(BehaviorBytes(document)));
        document = BehaviorDocument(); document["requirements"]!["terrain.worker.role"] = new JsonObject { ["all"] = new JsonArray() };
        ContentError("invalid-content", () => RuleBehaviorContent.Parse(BehaviorBytes(document)));
        document = BehaviorDocument(); document["modifiers"]!["building.temple.oracle-factor"]!["then"] = 1.5;
        ContentError("invalid-integer", () => RuleBehaviorContent.Parse(BehaviorBytes(document)));
        var first = BehaviorDocument(); var second = BehaviorDocument();
        first["requirements"]!["terrain.fortress.technology"] = new JsonObject { ["all"] = new JsonArray(true, false) };
        second["requirements"]!["terrain.fortress.technology"] = new JsonObject { ["all"] = new JsonArray(false, true) };
        Equal(false, RuleBehaviorContent.Fingerprint(BehaviorBytes(first)) == RuleBehaviorContent.Fingerprint(BehaviorBytes(second)));
        var input = BehaviorBundle(); input.Manifest["hooks"] = new JsonArray(new JsonObject { ["source"] = "unqualified.lua" });
        ContentError("invalid-content", () => input.Load());
    }
}
