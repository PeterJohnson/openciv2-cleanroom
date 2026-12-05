using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class EncyclopediaInput
    {
        public RulesInput Rules { get; } = new();
        public JsonObject Document { get; } = JsonNode.Parse("""
            {"format":"openciv2-encyclopedia/1","locale":"en","scenarioPolicies":[],"topics":[]}
            """)!.AsObject();
        public JsonArray Topics => Document["topics"]!.AsArray();
        public EncyclopediaInput()
        {
            // Independent specification domains, including improvement 38 and both edge wonders.
            foreach (var (kind, collection, first, count) in new[] {
                ("advance", "advances", 0, 100), ("improvement", "improvements", 1, 38),
                ("wonder", "improvements", 39, 28), ("unit", "units", 0, 62),
                ("terrain", "terrain", 0, 33), ("government", "governments", 0, 7) })
            {
                for (int i = first; i < first + count; ++i)
                {
                    if (kind == "terrain" && i == 24) { continue; }
                    Topics.Add((JsonNode)new JsonObject
                    {
                        ["id"] = "topic." + kind + "." + i,
                        ["kind"] = kind,
                        ["subject"] = collection + ".authored." + i,
                        ["title"] = "Authored title",
                        ["body"] = i % 2 == 0 ? null : "Literal ^* %STRING0\n  世界\n",
                        ["links"] = new JsonArray()
                    });
                }
            }
            for (int i = 0; i < 2; ++i)
            {
                Topics.Add((JsonNode)new JsonObject
                {
                    ["id"] = "concept." + i,
                    ["kind"] = "concept",
                    ["subject"] = null,
                    ["title"] = "Same title",
                    ["body"] = i == 0 ? "Concept prose" : "",
                    ["links"] = new JsonArray()
                });
            }
        }
        public JsonNode Topic(string id) => Topics.Single(t => t!["id"]!.GetValue<string>() == id)!;
        public PackInput Pack()
        {
            var pack = Rules.Pack();
            pack.Manifest["files"]!["encyclopedia"]!["en"] = pack.Source("encyclopedia.en.json", Document.ToJsonString());
            pack.Manifest["scenarios"] = JsonNode.Parse("""[{"id":"scenario.test","world":null},{"id":"scenario.default","world":null}]""");
            return pack;
        }
        public RuleDefinitions Definitions() => Installed(Rules.Load().Input).Definitions.Snapshot();
        public NativeEncyclopediaCatalog Load() => NativeEncyclopediaContent.Load(ContentPacks.Resolve(Pack().Mount()), Definitions());
    }

    private static void NativeEncyclopediaIdentities()
    {
        var input = new EncyclopediaInput();
        input.Topic("topic.advance.0")["links"] = JsonNode.Parse("""["concept.1","topic.advance.0","concept.1"]""");
        input.Topic("concept.1")["links"] = JsonNode.Parse("""["topic.advance.0"]""");
        input.Rules.Rules["advances"]![0]!["name"] = "Active rule name";
        var catalog = input.Load();
        Equal(269, catalog.Topics.Count); Equal(269, catalog.Entries.Count);
        var advance = catalog.Find(EncyclopediaKind.Advance, 0)!;
        Equal("topic.advance.0", advance.Topic.Id); Equal("Active rule name", advance.Name);
        Equal("Authored title", advance.Topic.Title); Equal(null, advance.Topic.Body);
        Equal(new OwnedList<string>(["concept.1", "topic.advance.0", "concept.1"]), advance.Topic.Links);
        Equal("Literal ^* %STRING0\n  世界\n", catalog.Find(EncyclopediaKind.Unit, 1)!.Topic.Body);
        Equal("", catalog.Find("concept.1")!.Topic.Body); Equal(null, catalog.Find("concept.0")!.RuleSlot);
        Equal("Same title", catalog.Find("concept.0")!.Name); Equal("Same title", catalog.Find("concept.1")!.Name);
        foreach (var (kind, slot) in new[] { (EncyclopediaKind.Improvement, 1), (EncyclopediaKind.Improvement, 38),
            (EncyclopediaKind.Wonder, 39), (EncyclopediaKind.Wonder, 66), (EncyclopediaKind.Terrain, 13), (EncyclopediaKind.Terrain, 32) })
        { Equal(slot, catalog.Find(kind, slot)!.RuleSlot); }
        Equal(null, catalog.Find(EncyclopediaKind.Improvement, 0)); Equal(null, catalog.Find(EncyclopediaKind.Wonder, 0));
        Equal(null, catalog.Find(EncyclopediaKind.Terrain, 24)); Equal(null, catalog.Find("missing"));
        Equal(null, catalog.Find(EncyclopediaKind.Advance, 100)); Equal(null, catalog.Find(EncyclopediaKind.Concept, 0));
        // Both JSON orderings change while semantic subjects retain their installed slots.
        input.Document["topics"] = new JsonArray(input.Topics.Reverse().Select(t => t!.DeepClone()).ToArray());
        foreach (string collection in new[] { "advances", "improvements", "units", "terrain", "governments" })
        { input.Rules.Rules[collection] = new JsonArray(input.Rules.Rules[collection]!.AsArray().Reverse().Select(t => t!.DeepClone()).ToArray()); }
        var reordered = input.Load();
        foreach (var entry in catalog.Entries)
        { Equal(entry, reordered.Find(entry.Topic.Id)); }
    }

    private static void NativeEncyclopediaAdmission()
    {
        void Reject(Action<EncyclopediaInput> change)
        { var input = new EncyclopediaInput(); change(input); ContentError("invalid-content", () => input.Load()); }
        Reject(i => i.Topics.RemoveAt(0)); // Required even when the missing body would be null.
        Reject(i => i.Topic("topic.advance.0")["subject"] = "units.authored.0");
        Reject(i => i.Topic("topic.advance.0")["subject"] = null);
        Reject(i => i.Topic("topic.advance.0")["subject"] = "unknown");
        Reject(i => i.Topic("topic.improvement.1")["subject"] = "improvements.authored.0");
        Reject(i => i.Topic("topic.improvement.1")["kind"] = "wonder");
        Reject(i => i.Topic("topic.wonder.39")["kind"] = "improvement");
        Reject(i => i.Topic("topic.terrain.13")["subject"] = "terrain.authored.24");
        Reject(i => i.Topic("topic.advance.1")["subject"] = "advances.authored.0");
        Reject(i => i.Topic("topic.advance.1")["id"] = "topic.advance.0");
        Reject(i => i.Topic("topic.advance.0")["kind"] = "Advance");
        Reject(i => i.Topic("topic.advance.0")["links"] = JsonNode.Parse("""["absent"]"""));
        Reject(i => i.Topic("topic.advance.0")["links"] = new JsonObject());
        Reject(i => i.Topic("concept.0")["subject"] = "advances.authored.0");
        Reject(i => i.Topic("concept.0")["body"] = null);
        Reject(i => i.Topic("concept.0")["title"] = 7);
        Reject(i => i.Topic("topic.advance.0")["body"] = false);
        Reject(i => i.Topic("concept.0").AsObject().Remove("links"));
        Reject(i => i.Topic("concept.0")["secret"] = "ignored?");
        Reject(i => i.Document["extra"] = true);
        Reject(i => i.Document["extensions"] = JsonNode.Parse("""{"badNamespace":{}}"""));
        var accepted = new EncyclopediaInput(); accepted.Document["extensions"] = JsonNode.Parse("""{"author.metadata":{"future":"inert"}}""");
        Equal(269, accepted.Load().Entries.Count);
    }

    private static void NativeEncyclopediaEligibility()
    {
        var input = new EncyclopediaInput();
        input.Rules.Rules["advances"]![3]!["prerequisites"]![0] = JsonNode.Parse("""{"special":"never"}""");
        foreach (var (kind, collection, slot) in new[] { ("improvement", "improvements", 2), ("wonder", "improvements", 40), ("unit", "units", 4) })
        { input.Rules.Rules[collection]![slot]!["prerequisite"] = JsonNode.Parse("""{"special":"never"}"""); }
        var pack = ContentPacks.Resolve(input.Pack().Mount());
        var rules = input.Definitions();
        var catalog = NativeEncyclopediaContent.Load(pack, rules);
        Equal(269, catalog.Topics.Count); Equal(265, catalog.Entries.Count);
        foreach (string id in new[] { "topic.advance.3", "topic.improvement.2", "topic.wonder.40", "topic.unit.4" })
        { Equal(null, catalog.Find(id)); input.Topics.Remove(input.Topic(id)); }
        Equal(265, input.Load().Topics.Count); // Ineligible prose can be retained or omitted.
        var valid = input.Load();
        input.Rules.Rules["units"]![4]!["prerequisite"] = JsonNode.Parse("""{"special":"none"}""");
        ContentError("invalid-content", () => input.Load()); // New eligibility requires an authored topic, even with null body.
        Equal(265, valid.Entries.Count); Equal(null, valid.Find(EncyclopediaKind.Unit, 4));
        Equal(rules, NativeRulesSnapshot(pack)); // Reads do not mutate the supplied rule snapshot.
        input.Topics.Add((JsonNode)new JsonObject
        {
            ["id"] = "unit.new",
            ["kind"] = "unit",
            ["subject"] = "units.authored.4",
            ["title"] = "",
            ["body"] = null,
            ["links"] = new JsonArray()
        });
        input.Rules.Rules["units"]![4]!["name"] = "Changed unit";
        Equal("Changed unit", input.Load().Find("unit.new")!.Name);
    }
    private static RuleDefinitions NativeRulesSnapshot(ResolvedPack pack) => Installed(NativeRules.Load(pack).Input).Definitions.Snapshot();

    private static void NativeEncyclopediaPolicies()
    {
        var input = new EncyclopediaInput();
        foreach (bool descriptions in new[] { true, false })
        {
            foreach (bool facts in new[] { true, false })
            {
                input.Document["scenarioPolicies"] = new JsonArray(new JsonObject
                {
                    ["scenario"] = "scenario.test",
                    ["descriptionsAvailable"] = descriptions,
                    ["showStandardAdvanceFacts"] = facts
                });
                var catalog = input.Load();
                Equal(new EncyclopediaScenarioPolicy(descriptions, facts), catalog.Policy("scenario.test"));
                Equal(EncyclopediaScenarioPolicy.Default, catalog.Policy("scenario.default"));
                Equal(EncyclopediaScenarioPolicy.Default, catalog.Policy(null));
                Equal(269, catalog.Entries.Count); Equal("Literal ^* %STRING0\n  世界\n", catalog.Find("topic.advance.1")!.Topic.Body);
            }
        }
        var policy = input.Document["scenarioPolicies"]![0]!.DeepClone();
        foreach (var change in new Action<JsonNode>[] { p => p["scenario"] = "undeclared", p => p["descriptionsAvailable"] = 0,
            p => p["showStandardAdvanceFacts"] = "false", p => p.AsObject().Remove("descriptionsAvailable"), p => p["extra"] = false })
        {
            var row = policy.DeepClone(); change(row); input.Document["scenarioPolicies"] = new JsonArray(row);
            ContentError("invalid-content", () => input.Load());
        }
        input.Document["scenarioPolicies"] = new JsonArray(policy.DeepClone(), policy.DeepClone());
        ContentError("invalid-content", () => input.Load());
    }

    private static void NativeEncyclopediaLocaleArchive()
    {
        var input = new EncyclopediaInput(); var parent = input.Pack();
        foreach (string key in ContentPacks.LocalizedComponents) { parent.Document(key, "fr", key + ".fr.json", "unused"); }
        input.Document["locale"] = "fr"; input.Topic("concept.0")["title"] = "Concept français";
        parent.Manifest["files"]!["encyclopedia"]!["fr"] = parent.Source("encyclopedia.fr.json", input.Document.ToJsonString());
        var child = new PackInput("authored.translation", false); child.Parent(parent);
        input.Topic("concept.0")["body"] = "Texte choisi";
        child.Manifest["files"]!["encyclopedia"] = new JsonObject { ["fr"] = child.Source("chosen.fr.json", input.Document.ToJsonString()) };
        var archive = ContentArchive.Capture(child.Mount(), [parent.Mount()], "fr");
        var fallback = ContentArchive.Capture(child.Mount(), [parent.Mount()], "absent");
        parent.Files.Clear(); child.Files.Clear(); input.Topics.Clear();
        var pack = archive.Load(); var definitions = NativeRulesSnapshot(pack);
        var catalog = NativeEncyclopediaContent.Load(pack, definitions);
        Equal("fr", catalog.Locale); Equal("Concept français", catalog.Find("concept.0")!.Name);
        Equal("Texte choisi", catalog.Find("concept.0")!.Topic.Body);
        Equal("authored.translation", catalog.Source.Owner.Id); Equal("chosen.fr.json", catalog.Source.Receipt.Path);
        Equal(269, catalog.Entries.Count); Equal(definitions, NativeRulesSnapshot(pack));
        var fallbackPack = fallback.Load();
        Equal("en", NativeEncyclopediaContent.Load(fallbackPack, NativeRulesSnapshot(fallbackPack)).Locale);
        Equal("Same title", NativeEncyclopediaContent.Load(fallbackPack, NativeRulesSnapshot(fallbackPack)).Find("concept.0")!.Name);
    }
}
