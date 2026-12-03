using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static EncyclopediaContext PageContext(RuleDefinitions rules, IEnumerable<string?>? labels = null, params int[] known) =>
        new(new(new(1), new(2), new(3), new(4), new(1), ControllerKind.Frontend, AccessClass.Player), rules,
            new(labels ?? []), false, null, null, new(known));
    private static EncyclopediaPageText PageText(string? description = null) => new(description, new([]), null, new([]));

    private static void EncyclopediaPageComposition()
    {
        var input = new EncyclopediaInput(); var catalog = input.Load(); var rules = input.Definitions();
        var units = rules.Units.ToArray();
        units[0] = units[0] with { Attack = 255, Defense = 8, HitPoints = 39, Firepower = 2, Movement = 8, CostRows = 128 };
        var buildings = rules.Improvements.ToArray();
        buildings[1] = buildings[1] with { CostRows = 128, Upkeep = 255, Prerequisite = (AdvanceReference)0 };
        var expiration = rules.WonderObsolescence.ToArray(); expiration[0] = (AdvanceReference)0;
        rules = rules with { Units = new(units), Improvements = new(buildings), WonderObsolescence = new(expiration) };
        string?[] labels = new string?[715]; labels[127] = "Power"; labels[128] = ""; labels[14] = "Absent";
        var context = PageContext(rules, labels, 0);
        int reads = 0;
        var topics = catalog.Entries.Select(e => new EncyclopediaPageTopic(e.Topic.Id, e.Topic.Kind, e.RuleSlot, "stale name")).ToArray();
        var pages = new EncyclopediaPages(context, topics, topic =>
        {
            ++reads;
            var entry = catalog.Find(topic.Id)!;
            return new(entry.Topic.Kind == EncyclopediaKind.Concept ? "Literal %STRING0\n<script>inert</script>" : entry.Topic.Body,
                new(["First authored fragment", "Second authored fragment"]), "Custom expires  ", new([]));
        });
        Equal(0, reads); Equal(context.Observer, pages.Observer);
        foreach (var kind in Enum.GetValues<EncyclopediaKind>())
        {
            var topic = pages.Topics.First(t => t.Kind == kind);
            var page = pages.Prepare(topic.Id);
            Equal(topic.Id, page.Topic.Id); Sequence(new[] { "First authored fragment", "Second authored fragment" }, page.AuthoredFacts);
            if (kind == EncyclopediaKind.Concept) { Equal("Literal %STRING0\n<script>inert</script>", page.Description); }
            else { Equal(catalog.Find(topic.Id)!.Name, page.Topic.Name); }
        }
        var unit = pages.Prepare(catalog.Find(EncyclopediaKind.Unit, 0)!.Topic.Id);
        Equal("-1", unit.Rows.Single(r => r.Label == "Power").Value);
        Equal("8", unit.Rows.Single(r => r.Label == "").Value);
        Equal("3", unit.Rows.Single(r => r.Label == "Hit points").Value);
        Equal("2", unit.Rows.Single(r => r.Label == "Movement rate").Value);
        Equal("Absent", unit.Rows.Single(r => r.Label == "Cost").Value); Equal(null, unit.Known);
        var building = pages.Prepare(catalog.Find(EncyclopediaKind.Improvement, 1)!.Topic.Id);
        Equal("1280", building.Rows.Single(r => r.Label == "Cost").Value);
        Equal("255", building.Rows.Single(r => r.Label == "Maintenance").Value);
        Equal(catalog.Find(EncyclopediaKind.Advance, 0)!.Topic.Id, building.Rows[0].Links.Single().TopicId);
        var wonder = pages.Prepare(catalog.Find(EncyclopediaKind.Wonder, 39)!.Topic.Id);
        Equal("Absent", wonder.Rows.Single(r => r.Label == "Expires").Value);
        Equal(true, pages.Prepare(catalog.Find(EncyclopediaKind.Advance, 0)!.Topic.Id).Known);
        Equal(false, pages.Prepare(catalog.Find(EncyclopediaKind.Advance, 1)!.Topic.Id).Known);
        labels[127] = "Changed label"; topics[0] = topics[0] with { Id = "replaced" };
        Equal("Power", pages.Prepare(unit.Topic.Id).Rows[2].Label);
        Equal(null, pages.Find("replaced"));
    }

    private static void EncyclopediaPageLinks()
    {
        var rules = EncyclopediaRules(); var advances = rules.Advances.ToArray();
        advances[0] = advances[0] with { Identity = new("a", "Same"), Prerequisites = new([(AdvanceReference)2, (AdvanceReference)2]) };
        advances[2] = advances[2] with { Identity = new("b", "Same"), Prerequisites = new([(AdvanceReference)0, AdvanceReference.None]) };
        advances[3] = advances[3] with { Identity = new("c", "Unavailable"), Prerequisites = new([(AdvanceReference)0, (AdvanceReference)2]) };
        rules = rules with { Advances = new(advances) };
        EncyclopediaPageTopic[] topics = [new("second", EncyclopediaKind.Advance, 2, "ignored"),
            new("first", EncyclopediaKind.Advance, 0, "ignored"), new("c.1", EncyclopediaKind.Concept, null, "Duplicate"), new("c.2", EncyclopediaKind.Concept, null, "Duplicate")];
        var pages = new EncyclopediaPages(PageContext(rules, known: [2]), topics, t =>
            new(t.Id == "c.1" ? "" : null, new([]), null,
                new([new("stale label", "second"), new("Removed topic", null), new("stale label", "second")])));
        var first = pages.Prepare("first");
        Sequence(new[] { "second", "second" }, first.Rows[0].Links.Select(l => l.TopicId));
        Equal(new EncyclopediaPageLink("Unavailable", null), first.Rows.SelectMany(r => r.Links).Single(l => l.Name == "Unavailable"));
        Sequence(new[] { "second", null, "second" }, first.Related.Select(l => l.TopicId));
        Equal("Same", first.Related[0].Name); Equal("Removed topic", first.Related[1].Name);
        Equal("", pages.Prepare("c.1").Description); Equal(null, pages.Prepare("c.2").Description);
        var tree = pages.PrepareTree("first");
        Sequence(new[] { 0, 2 }, tree.Select(n => n.Advance));
        Sequence(new[] { false, true }, tree.Select(n => n.Known));
        Sequence(new[] { 2, 2 }, tree[0].Prerequisites); Sequence(new[] { 0 }, tree[1].Prerequisites);
        Equal("first", tree[0].Link.TopicId); Equal("second", tree[1].Link.TopicId);
        var reversed = new EncyclopediaPages(PageContext(rules, known: [2]), topics.Reverse(), _ => PageText());
        Sequence(tree, reversed.PrepareTree("first"));
        Throws<ArgumentException>(() => pages.PrepareTree("c.1"));
    }

    private static void EncyclopediaPageTerrain()
    {
        var rules = EncyclopediaRules(); var terrain = rules.Terrain.ToArray();
        terrain[2] = terrain[2] with
        {
            Identity = new("terrain.base", "Literal %d"),
            Food = 1,
            Shields = 5,
            Trade = 2,
            MovementCost = 3,
            DefenseFactor = 5,
            Work = new(new((TerrainResult)0, 99, 6), new(TerrainResult.NoResult, 2, 0), (TerrainResult)1)
        };
        terrain[13] = terrain[13] with { Food = 3, Shields = 2, Trade = 4 };
        rules = rules with { Terrain = new(terrain) };
        string?[] labels = new string?[715]; labels[708] = "%s: %d -> %d, 100%%"; labels[710] = "%d -> %d shields"; labels[711] = "%d -> %d trade";
        EncyclopediaPageTopic[] topics = [new("base", EncyclopediaKind.Terrain, 2, ""), new("resource", EncyclopediaKind.Terrain, 13, "")];
        var pages = new EncyclopediaPages(PageContext(rules, labels), topics, _ => PageText());
        var basis = pages.Prepare("base");
        Equal("150%", basis.Rows.Single(r => r.Label == "Unit defense bonus").Value);
        Equal("0", basis.Rows.Single(r => r.Label == "Shields").Value);
        Equal("", basis.Rows.Single(r => r.Label == "Effects of irrigation").Value);
        Equal(1, basis.Rows.Single(r => r.Label == "Effects of irrigation").Links.Count);
        Equal("6", basis.Rows.Single(r => r.Label == "Time to irrigate").Value);
        Equal("+2", basis.Rows.Single(r => r.Label == "Effects of mining").Value);
        Equal("N/A", basis.Rows.Single(r => r.Label == "Time to mine").Value);
        Equal("Move cost: 1/3 of a point", basis.Rows.Single(r => r.Label == "Effects of roads").Value);
        Equal("resource", basis.Rows.Single(r => r.Label == "Possible resources").Links.Single().TopicId);
        var resource = pages.Prepare("resource");
        Sequence(new[] { "Literal %d: 1 -> 3, 100%", "0 -> 2 shields", "2 -> 4 trade" }, resource.Rows.TakeLast(3).Select(r => r.Value));
        Equal("base", resource.Rows[0].Links.Single().TopicId);
        labels[708] = "%d";
        var invalid = new EncyclopediaPages(PageContext(rules, labels), topics, _ => PageText());
        Throws<InvalidDataException>(() => invalid.Prepare("resource"));
        Equal("Literal %d: 1 -> 3, 100%", resource.Rows[^3].Value);
        labels[708] = "%s %d %d %d";
        Throws<InvalidDataException>(() => new EncyclopediaPages(PageContext(rules, labels), topics, _ => PageText()).Prepare("resource"));
        labels[708] = "%";
        Throws<InvalidDataException>(() => new EncyclopediaPages(PageContext(rules, labels), topics, _ => PageText()).Prepare("resource"));
    }

    private static void EncyclopediaPageIsolation()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var runtime = f.Loaded!; var context = game.PrepareEncyclopedia()!;
        byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
        var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
        EncyclopediaPageTopic[] topics = [new("a", EncyclopediaKind.Advance, 0, ""), new("c", EncyclopediaKind.Concept, null, "Literal")];
        bool fail = false;
        var pages = new EncyclopediaPages(context, topics, _ => fail ? throw new IOException("Malformed source") : PageText("Body"));
        var classification = ((int)context.Rules.Advances[0].Category, (int)context.Rules.Advances[0].Epoch);
        Equal(classification, pages.AdvanceClassification("a"));
        Equal(null, pages.AdvanceClassification("c")); Equal(null, pages.AdvanceClassification("missing"));
        runtime.Process.Rules.Definitions.Advances[0] = runtime.Process.Rules.Definitions.Advances[0] with
        { Category = AdvanceCategory.Applied, Epoch = AdvanceEpoch.Modern };
        Equal(classification, pages.AdvanceClassification("a"));
        runtime.Process.Rules.Definitions.Advances[0] = context.Rules.Advances[0];
        var page = pages.Prepare("a"); var tree = pages.PrepareTree("a");
        for (int i = 0; i < 4; ++i) { Equal(page, pages.Prepare("a")); Sequence(tree, pages.PrepareTree("a")); }
        fail = true; Throws<IOException>(() => pages.Prepare("a")); Equal("Body", page.Description);
        Throws<KeyNotFoundException>(() => pages.Prepare("removed"));
        Throws<ArgumentException>(() => new EncyclopediaPages(context, [topics[0], topics[0]], _ => PageText()));
        Throws<ArgumentException>(() => new EncyclopediaPages(context, [topics[0], topics[0] with { Id = "alias" }], _ => PageText()));
        Throws<ArgumentException>(() => new EncyclopediaPages(context, [topics[0] with { Kind = EncyclopediaKind.Concept }], _ => PageText()));
        Throws<ArgumentOutOfRangeException>(() => new EncyclopediaPages(context, [topics[0] with { Kind = EncyclopediaKind.Terrain, RuleSlot = 24 }], _ => PageText()));
        Throws<InvalidDataException>(() => new EncyclopediaPages(context, topics, _ =>
            new(null, new([]), null, new([new("Unknown", "missing")]))).Prepare("c"));
        Sequence(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
        Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
    }
}
