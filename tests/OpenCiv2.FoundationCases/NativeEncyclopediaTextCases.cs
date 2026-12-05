using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static JsonObject EncyclopediaTextDocument(RuleDefinitions rules)
    {
        var labels = new JsonArray(); var facts = new JsonArray();
        foreach (var binding in EncyclopediaTextProfile.Bindings(rules))
        {
            if (binding.Label is { } slot) { labels.Add((JsonNode)new JsonObject { ["id"] = binding.Id, ["text"] = "Native " + slot }); continue; }
            var parameters = new JsonObject(); var body = new JsonArray(new JsonObject { ["text"] = binding.Id });
            foreach (var parameter in binding.Parameters)
            {
                parameters[parameter.Name] = parameter.Type;
                body.Add((JsonNode)new JsonObject { ["text"] = "|" + parameter.Name + "=" });
                body.Add((JsonNode)new JsonObject { ["parameter"] = parameter.Name });
            }
            facts.Add((JsonNode)new JsonObject { ["id"] = binding.Id, ["parameters"] = parameters, ["body"] = body });
        }
        foreach (var label in NativeCalendarLabels()) labels.Add(label!.DeepClone());
        return new()
        {
            ["format"] = "openciv2-text/1",
            ["locale"] = "en",
            ["labels"] = labels,
            ["messages"] = new JsonArray(),
            ["helpTopics"] = new JsonArray(),
            ["facts"] = facts,
            ["productionAdvice"] = new JsonArray()
        };
    }
    private static PackInput EncyclopediaTextPack(EncyclopediaInput input, JsonObject text)
    {
        var pack = input.Pack(); pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", text.ToJsonString()); return pack;
    }
    private static JsonNode EncyclopediaFact(JsonObject text, string id) => text["facts"]!.AsArray().Single(r => r!["id"]!.GetValue<string>() == id)!;

    private static void NativeEncyclopediaTextRegistry()
    {
        var input = new EncyclopediaInput(); var rules = input.Definitions(); var document = EncyclopediaTextDocument(rules);
        EncyclopediaFact(document, "unit.see-two")["body"] = JsonNode.Parse("""[{"text":"^Literal %STRING0 世界"}]""");
        var pack = EncyclopediaTextPack(input, document); var archive = ContentArchive.Capture(pack.Mount()); pack.Files.Clear();
        var source = new NativeEncyclopediaTextSource(archive.Load()); var text = source.Load(rules);
        Equal(28, text.Labels.Count); Equal(101, document["facts"]!.AsArray().Count);
        Sequence(new[] { "^Literal %STRING0 世界", "unit.alpine-movement", "unit.detect-submarines" }, text.UnitFacts(StateConversion.DecodeUnitAbilities(0xc201)));
        Sequence(new[] { "advance.government-access", "advance.effect.advances.authored.15" }, text.AdvanceFacts(rules, 15, true));
        Equal(0, text.AdvanceFacts(rules, 15, false).Count); Equal(0, text.AdvanceFacts(rules, 0, true).Count);
        Equal("improvement.effect.improvements.authored.39", text.ImprovementFacts(rules, 39));
        Equal("advance.wonder-expiration", text.ExpirationPrefix);
        Equal("terrain.resource.food-increase|terrain=Plain %d|from=-2|to=5", text.ResourceComparison(708,
            new([new EncyclopediaTextValue.Text("Plain %d"), new EncyclopediaTextValue.Integer(-2), new EncyclopediaTextValue.Integer(5)])));
        Equal("terrain.resource.trade-unchanged", text.ResourceComparison(714, new([])));
        Throws<ArgumentException>(() => text.ResourceComparison(710, new([new EncyclopediaTextValue.Text("bad"), new EncyclopediaTextValue.Integer(2)])));
        Throws<ArgumentException>(() => text.ResourceComparison(708, new([])));
        Throws<ArgumentOutOfRangeException>(() => text.AdvanceFacts(rules, 100, false));
        Equal(source.TextSource.Receipt, text.TextSource.Receipt);
        Equal(source.CompatibilitySource!.Receipt, text.CompatibilitySource!.Receipt);
    }

    private static void NativeEncyclopediaTextMappings()
    {
        var input = new EncyclopediaInput(); var rules = input.Definitions(); var document = EncyclopediaTextDocument(rules);
        EncyclopediaFact(document, "unit.alpine-movement")["id"] = "custom.alpine";
        EncyclopediaFact(document, "improvement.effect.improvements.authored.1")["id"] = "custom.building";
        var mappings = JsonNode.Parse("""
            [
            {"source":{"resource":"PEDIA","section":"pediaunitfacts","index":9},"target":{"kind":"fact","id":"custom.alpine"}},
            {"source":{"resource":"PEDIA","section":"PEDIAIMPROVE1"},"target":{"kind":"fact","id":"custom.building"}},
            {"source":{"resource":"PEDIA","section":"PEDIAIMPROVE1","index":0},"target":{"kind":"fact","id":"custom.alpine"}}
            ]
            """)!.AsArray();
        input.Rules.Compatibility["textLookups"]!["en"] = mappings;
        NativeEncyclopediaText Load() => new NativeEncyclopediaTextSource(ContentPacks.Resolve(EncyclopediaTextPack(input, document).Mount())).Load(rules);
        var text = Load();
        Sequence(new[] { "unit.alpine-movement" }, text.UnitFacts(StateConversion.DecodeUnitAbilities(1 << 9)));
        Equal("improvement.effect.improvements.authored.1", text.ImprovementFacts(rules, 1));
        mappings.Add(mappings[0]!.DeepClone()); mappings[^1]!["source"]!["section"] = "PEDIAUNITFACTS";
        ContentError("invalid-content", () => Load()); mappings.RemoveAt(mappings.Count - 1);
        mappings[0]!["target"]!["kind"] = "label";
        mappings[0]!["target"]!["id"] = "encyclopedia.none";
        ContentError("invalid-content", () => Load());
        mappings[0]!["target"]!["kind"] = "fact"; mappings[0]!["target"]!["id"] = "missing.fact";
        ContentError("invalid-content", () => Load());
    }

    private static void NativeEncyclopediaTextAdmission()
    {
        void Reject(Action<JsonObject> edit, string code = "invalid-content")
        {
            var input = new EncyclopediaInput(); var rules = input.Definitions(); var text = EncyclopediaTextDocument(rules); edit(text);
            ContentError(code, () => new NativeEncyclopediaTextSource(ContentPacks.Resolve(EncyclopediaTextPack(input, text).Mount())).Load(rules));
        }
        Reject(t => t["facts"]!.AsArray().RemoveAt(0), "missing-encyclopedia-text");
        Reject(t => t["labels"]!.AsArray().RemoveAt(0), "missing-encyclopedia-text");
        Reject(t => t["facts"]!.AsArray().Add(t["facts"]![0]!.DeepClone()));
        Reject(t => EncyclopediaFact(t, "unit.see-two")["parameters"]!["invented"] = "text");
        Reject(t => EncyclopediaFact(t, "terrain.resource.food-increase")["parameters"]!["terrain"] = "integer");
        Reject(t => EncyclopediaFact(t, "terrain.resource.food-increase")["parameters"]!["from"] = "boolean");
        Reject(t => EncyclopediaFact(t, "unit.see-two")["body"] = JsonNode.Parse("""[{"parameter":"unknown"}]"""));
        Reject(t => EncyclopediaFact(t, "unit.see-two")["body"] = JsonNode.Parse("""[{"text":"literal","parameter":"unknown"}]"""));
        Reject(t => EncyclopediaFact(t, "unit.see-two")["body"] = JsonNode.Parse("""[{"execute":"anything"}]"""));
        Reject(t => t["locale"] = "fr");
        var input = new EncyclopediaInput(); var rules = input.Definitions(); var document = EncyclopediaTextDocument(rules);
        document["labels"]![0]!["text"] = ""; EncyclopediaFact(document, "unit.see-two")["body"] = new JsonArray();
        var text = new NativeEncyclopediaTextSource(ContentPacks.Resolve(EncyclopediaTextPack(input, document).Mount())).Load(rules);
        Equal("", text.Labels.Single(p => p.Key == 14).Value);
        Sequence(new[] { "" }, text.UnitFacts(StateConversion.DecodeUnitAbilities(1)));
    }

    private static void NativeEncyclopediaPagePolicies()
    {
        foreach (bool descriptions in new[] { false, true })
            foreach (bool standard in new[] { false, true })
                foreach (bool scenario in new[] { false, true })
                {
                    var input = new EncyclopediaInput(); var rules = input.Definitions();
                    input.Document["scenarioPolicies"] = new JsonArray(new JsonObject { ["scenario"] = "scenario.test", ["descriptionsAvailable"] = descriptions, ["showStandardAdvanceFacts"] = standard });
                    input.Topic("topic.advance.15")["links"] = JsonNode.Parse("""["topic.unit.1","concept.1","concept.1"]""");
                    var units = rules.Units.ToArray(); units[1] = units[1] with { Identity = units[1].Identity with { Name = "Disabled custom unit" }, Prerequisite = AdvanceReference.Never };
                    var terrain = rules.Terrain.ToArray(); terrain[2] = terrain[2] with { Identity = terrain[2].Identity with { Name = "Plain %NUMBER0" }, Food = 0, Trade = 0 };
                    terrain[13] = terrain[13] with { Food = 2, Shields = 3, Trade = 4 };
                    rules = rules with { Units = new(units), Terrain = new(terrain), WonderObsolescence = new(Enumerable.Range(0, 28).Select(i => i == 0 ? (AdvanceReference)15 : AdvanceReference.None)) };
                    var pack = ContentPacks.Resolve(EncyclopediaTextPack(input, EncyclopediaTextDocument(rules)).Mount());
                    var context = PageContext(rules, known: [15]) with { NativeCatalog = NativeEncyclopediaContent.Load(pack, rules), NativeScenarioId = "scenario.test", ScenarioMode = scenario, NativeText = new(pack) };
                    var pages = NativeEncyclopediaPages.Create(context); var page = pages.Prepare("topic.advance.15");
                    Equal(true, page.Known); Equal(descriptions && standard ? 2 : 0, page.AuthoredFacts.Count);
                    Equal(!scenario || descriptions ? "Literal ^* %STRING0\n  世界\n" : null, page.Description);
                    Equal(descriptions ? 1 : 0, page.Rows.Count(r => r.Label == "advance.wonder-expiration"));
                    Equal(new EncyclopediaPageLink("Disabled custom unit", null), page.Related[0]);
                    Sequence(new[] { "concept.1", "concept.1" }, page.Related.Skip(1).Select(l => l.TopicId));
                    Equal("Concept prose", pages.Prepare("concept.0").Description); Equal("", pages.Prepare("concept.1").Description);
                    Equal(null, pages.Find("topic.unit.1")); Equal("Native 121", page.Rows[0].Label);
                    Equal("terrain.resource.food-increase|terrain=Plain %NUMBER0|from=0|to=2", pages.Prepare("topic.terrain.13").Rows[^3].Value);
                    Equal(context.Observer, pages.Observer);
                }
    }

    private static void NativeEncyclopediaHybridSubjects()
    {
        var input = new EncyclopediaInput(); var rules = input.Definitions();
        var installed = rules with
        {
            Advances = new(rules.Advances.Select(r => r with { Identity = r.Identity with { Id = "" } })),
            Improvements = new(rules.Improvements.Select(r => r with { Identity = r.Identity with { Id = "" } })),
            Units = new(rules.Units.Select(r => r with { Identity = new("", "Hybrid name"), Attack = 77 })),
            Terrain = new(rules.Terrain.Select(r => r with { Identity = r.Identity with { Id = "" } })),
            Governments = new(rules.Governments.Select(r => r with { Identity = r.Identity with { Id = "" } }))
        };
        var pack = input.Pack(); var archive = ContentArchive.Capture(pack.Mount()); pack.Files.Clear();
        var selected = archive.Load(); var bound = NativeEncyclopediaContent.BindMissingSubjects(selected, installed);
        Equal("", installed.Units[0].Identity.Id); Equal("units.authored.0", bound.Units[0].Identity.Id);
        Equal("Hybrid name", bound.Units[0].Identity.Name); Equal((byte)77, bound.Units[0].Attack);
        Equal("Hybrid name", NativeEncyclopediaContent.Load(selected, bound).Find(EncyclopediaKind.Unit, 0)!.Name);
        Equal(true, ReferenceEquals(bound, NativeEncyclopediaContent.BindMissingSubjects(selected, bound)));
        var units = installed.Units.ToArray(); units[0] = units[0] with { Identity = new("unknown.installed", "Kept") };
        var wrong = NativeEncyclopediaContent.BindMissingSubjects(selected, installed with { Units = new(units) });
        Equal("unknown.installed", wrong.Units[0].Identity.Id);
        ContentError("invalid-content", () => NativeEncyclopediaContent.Load(selected, wrong));
    }
}
