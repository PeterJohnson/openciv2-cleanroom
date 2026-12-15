using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.FoundationCases;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopEncyclopediaChecks
{
    internal static EncyclopediaPages Expirations(EncyclopediaContext owner, Action<bool, string> require)
    {
        var stock = ClassicRulesContent.Builtin.Rules.Definitions;
        var rules = stock with { WonderObsolescence = new(Enumerable.Range(0, 28).Select(i => i < 2 ? (AdvanceReference)15 : AdvanceReference.None)) };
        var context = owner with { Rules = rules, ScenarioMode = true, NativeCatalog = null, NativeScenarioId = null };
        EncyclopediaPages? sample = null;
        foreach (bool describe in new[] { false, true })
            foreach (string? local in new string?[] { null, "", "@OTHER\nMissing section\n@END\n", DesktopEncyclopediaFixture.Pedia.Replace("Expires", "Local prefix", StringComparison.Ordinal) })
                foreach (var mode in Enum.GetValues<ClassicBase>())
                {
                    string root = Directory.CreateTempSubdirectory("oc2-expiry-").FullName;
                    ClassicGameplayResources captured;
                    try
                    {
                        string home = Directory.CreateDirectory(Path.Combine(root, "home")).FullName;
                        string scenario = Directory.CreateDirectory(Path.Combine(root, "isles")).FullName;
                        string index = "@@ADVANCE_INDEX\n" + string.Concat(Enumerable.Repeat("-1\n", 15)) + "0\n-2\n@@Header\nIsland advance\n@END\n@@WONDER_INDEX\n0\n0\n-2\n@@Header\nIsland wonder\n@END\n";
                        File.WriteAllText(Path.Combine(home, "DESCRIBE.TXT"), index);
                        File.WriteAllText(Path.Combine(home, "PEDIA.TXT"), DesktopEncyclopediaFixture.Pedia);
                        if (describe) { File.WriteAllText(Path.Combine(scenario, "DESCRIBE.TXT"), index); }
                        if (local != null) { File.WriteAllText(Path.Combine(scenario, "PEDIA.TXT"), local); }
                        var selected = new DesktopBase((ContentMode)mode, home);
                        captured = ClassicGameplayResources.Capture(new(root), new(root, scenario, home), "GAME", new(), scenario, home)
                            .WithBases(DesktopBases.Capture(DesktopBase.Parse("default"), selected, "TXT"));
                    }
                    finally { Directory.Delete(root, true); }
                    var restored = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(captured));
                    var pages = DesktopEncyclopedia.Select(context, restored);
                    var page = pages.Prepare(pages.Link(EncyclopediaKind.Advance, 15).TopicId!);
                    var expiry = page.Rows.Where(r => r.Links.Count == 1 && r.Links[0].TopicId is { } id && pages.Find(id)?.Kind == EncyclopediaKind.Wonder && pages.Find(id)?.RuleSlot is 39 or 40).ToArray();
                    require(page.AuthoredFacts.Count == (describe && local == null ? 2 : 0), "standard facts gate " + mode);
                    require(expiry.Length == (describe ? 2 : 0), "expiration rows gate " + mode);
                    if (describe)
                    {
                        string prefix = local == DesktopEncyclopediaFixture.Pedia.Replace("Expires", "Local prefix", StringComparison.Ordinal) ? "Local prefix" :
                            mode == ClassicBase.OpenCiv2 ? new NativeEncyclopediaTextSource(ClassicContent.Builtin.Load()).Load(stock).ExpirationPrefix : "Expires";
                        require(expiry.All(r => r.Label.Trim() == prefix.Trim()), "expiration prefix " + mode);
                        require(expiry.Select(r => pages.Prepare(r.Links[0].TopicId!).Topic.RuleSlot).SequenceEqual(new int?[] { 39, 40 }), "both wonder links " + mode);
                        if (mode == ClassicBase.OpenCiv2 && local == "") { sample = pages; }
                    }
                }
        return sample!;
    }

    internal static void Run(string output)
    {
        Directory.CreateDirectory(output); int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) { throw new InvalidOperationException(message); } }
        var initial = new RuleDefinitions();
        var rules = initial with
        {
            Advances = new(initial.Advances.Select((r, i) => r with { Identity = new("advance." + i, "Advance " + i), Enabled = true })),
            Improvements = new(initial.Improvements.Select((r, i) => r with { Identity = new("building." + i, "Building " + i), Prerequisite = AdvanceReference.None })),
            Units = new(initial.Units.Select((r, i) => r with { Identity = new("unit." + i, "Twin"), Prerequisite = AdvanceReference.None, Abilities = new() { SeeTwo = true } })),
            Terrain = new(initial.Terrain.Select((r, i) => r with { Identity = new("terrain." + i, i == 13 ? "Twin" : "Terrain " + i), Work = i < 11 ? new() : null })),
            Governments = new(initial.Governments.Select((r, i) => r with { Identity = new("government." + i, "Government " + i) })),
            WonderObsolescence = new(Enumerable.Repeat((AdvanceReference)15, 28))
        };
        var identity = new ClientIdentity(new(11), new(1), new(1), new(1), new(1));
        var context = new EncyclopediaContext(identity, rules, new([]), false, null, null, new([15]));
        string describe = "@@ADVANCE_INDEX\n" + string.Concat(Enumerable.Repeat("-1\n", 15)) + "0\n-2\n@@Header\nAdvance %STRING0\n@END\n"
            + "@@IMPROVEMENT_INDEX\n0\n0\n-2\n@@Header\nFacility prose\n@END\n"
            + "@@WONDER_INDEX\n0\n-2\n@@Header\nWonder prose\n@END\n"
            + "@@UNIT_INDEX\n0\n-2\n@@Header\nUnit prose\n@END\n"
            + "@@TERRAIN_INDEX\n" + string.Concat(Enumerable.Repeat("-1\n", 13)) + "0\n-2\n@@Header\nResource prose\n@END\n"
            + "@@GOVERNMENT_INDEX\n0\n-2\n@@Header\nGovernment prose\n@END\n"
            + "@CONCEPT_DESCRIPTIONS\n@@Same\nFirst concept\n@@Same\nSecond concept\n@END\n";
        string pedia = "@PEDIACIVFACTS\n" + string.Concat(Enumerable.Range(0, 12).Select(i => "^advance fact " + i + "\n"))
            + "^Retire\n@PEDIAUNITFACTS\n" + string.Concat(Enumerable.Range(0, 15).Select(i => "~unit fact " + i + "\n"))
            + "@PEDIAIMPROVE1\n^^*Facility fact\n@PEDIAIMPROVE39\n*Wonder fact\n@END\n";
        foreach (bool hasDescribe in new[] { false, true })
            foreach (bool hasPedia in new[] { false, true })
            {
                string root = Path.Combine(Path.GetTempPath(), "oc2-encyclopedia-pages-" + Guid.NewGuid().ToString("N"));
                string home = Path.Combine(root, "home"), scenario = Path.Combine(root, "scenario");
                Directory.CreateDirectory(home); Directory.CreateDirectory(scenario);
                try
                {
                    File.WriteAllText(Path.Combine(home, "DESCRIBE.TXT"), describe, Encoding.Latin1);
                    File.WriteAllText(Path.Combine(home, "PEDIA.TXT"), pedia, Encoding.Latin1);
                    if (hasDescribe) { File.WriteAllText(Path.Combine(scenario, "DESCRIBE.TXT"), ""); }
                    if (hasPedia) { File.WriteAllText(Path.Combine(scenario, "PEDIA.TXT"), ""); }
                    var captured = ClassicGameplayResources.Capture(new(root), new(root, scenario, home), "GAME", new(), scenario, home);
                    var restored = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(captured));
                    // Capture a malformed alternative, then remove every source before preparing any page.
                    File.WriteAllText(Path.Combine(home, "PEDIA.TXT"), "@PEDIAUNITFACTS\n~only one\n", Encoding.Latin1);
                    var malformed = ClassicGameplayResources.Capture(new(root), new(root, scenario, home), "GAME", new(), scenario, home);
                    Directory.Delete(root, true);
                    foreach (bool scenarioMode in new[] { false, true })
                    {
                        var prepared = DesktopEncyclopedia.Classic(context with { ScenarioMode = scenarioMode }, restored.Encyclopedia);
                        Require(prepared.Observer == identity, "observer binding retained");
                        Require(prepared.Topics.Select(t => t.Kind).Distinct().Count() == 7, "all seven categories admitted");
                        EncyclopediaPage Page(EncyclopediaKind kind, int slot) => prepared.Prepare(prepared.Topics.Single(t => t.Kind == kind && t.RuleSlot == slot).Id);
                        var advance = Page(EncyclopediaKind.Advance, 15);
                        Require(advance.Description == (!scenarioMode || hasDescribe ? "Advance %STRING0\r\n" : null), "description policy and literal prose");
                        Require(advance.Known == true, "own knowledge joined");
                        Require(advance.AuthoredFacts.SequenceEqual(hasDescribe && !hasPedia ? new[] { "advance fact 0", "advance fact 11" } : []), "fixed facts preserve policy and order");
                        Require(advance.Rows.Count(r => r.Label == "Retire  ") == (hasDescribe ? 28 : 0), "expiration survives overridden fixed facts");
                        Require(Page(EncyclopediaKind.Improvement, 1).AuthoredFacts.Single() == "Facility fact", "building facts decoded");
                        Require(Page(EncyclopediaKind.Wonder, 39).AuthoredFacts.Single() == "Wonder fact", "wonder facts decoded");
                        var unit = Page(EncyclopediaKind.Unit, 0);
                        Require(unit.AuthoredFacts.Single() == "unit fact 0 ", "unit flag chooses PEDIA row");
                        Require(unit.Topic.Name == "Twin" && Page(EncyclopediaKind.Terrain, 13).Topic.Name == "Twin", "active duplicate names preserved");
                        Require(unit.Topic.Id != Page(EncyclopediaKind.Terrain, 13).Topic.Id, "duplicate names retain distinct category identities");
                        var concepts = prepared.Topics.Where(t => t.Kind == EncyclopediaKind.Concept).ToArray();
                        Require(concepts.Length == 2 && concepts.All(t => t.Name == "Same"), "duplicate concept names retained");
                        Require(prepared.Prepare(concepts[0].Id).Description == "First concept\r\n" && prepared.Prepare(concepts[1].Id).Description == "Second concept\r\n", "concept bodies remain available in scenarios");
                        var bad = DesktopEncyclopedia.Classic(context, malformed.Encyclopedia);
                        try { _ = bad.Prepare(unit.Topic.Id); throw new InvalidOperationException("Malformed PEDIA accepted"); }
                        catch (ContentException) { ++checks; }
                        Require(unit.AuthoredFacts.Single() == "unit fact 0 ", "failed preparation preserves owned page");
                        var renamed = rules with { Units = new(rules.Units.Select((u, i) => i == 0 ? u with { Identity = u.Identity with { Name = "New unit name" } } : u)) };
                        var next = DesktopEncyclopedia.Classic(context with { Rules = renamed }, restored.Encyclopedia);
                        Require(next.Prepare(unit.Topic.Id).Topic.Name == "New unit name" && unit.Topic.Name == "Twin", "fresh snapshot rebinds custom names without rewriting old pages");
                    }
                    FoundationSuite.WithResearchOwner(true, false, (game, runtime, observer) =>
                        {
                            var units = runtime.Process.Rules.Definitions.Units;
                            units[0] = units[0] with { Prerequisite = AdvanceReference.None };
                            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", new());
                            ClassicGameplayResources current = restored;
                            DesktopEncyclopedia.Attach(owner, () => current);
                            var first = owner.PrepareEncyclopediaPages()!;
                            Require(first.Observer == game.Player.Identity, "single-player desktop uses current authenticated context");
                            current = malformed;
                            var second = owner.PrepareEncyclopediaPages()!;
                            var unitId = first.Topics.Single(t => t.Kind == EncyclopediaKind.Unit && t.RuleSlot == 0).Id;
                            try { _ = second.Prepare(unitId); throw new InvalidOperationException("Replacement source ignored"); }
                            catch (ContentException) { ++checks; }
                            _ = first.Prepare(unitId); ++checks;
                            owner.Dispose(); Require(owner.PrepareEncyclopediaPages() is null, "disposed desktop publishes no pages");
                        });
                }
                finally { if (Directory.Exists(root)) { Directory.Delete(root, true); } }
            }
        FoundationSuite.WithNativeEncyclopediaOwner((game, runtime) =>
        {
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", new());
            DesktopEncyclopedia.Attach(owner, () => throw new InvalidOperationException("Native pages requested classic text"));
            var building = runtime.Process.Rules.Definitions.Improvements[1];
            runtime.Process.Rules.Definitions.Improvements[1] = building with { Prerequisite = AdvanceReference.None };
            byte[] before = OpenCiv2.Formats.NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
            var pages = owner.PrepareEncyclopediaPages()!;
            Require(pages.Observer == game.Player.Identity, "native desktop pages retain the current observer");
            Require(pages.Prepare("concept.0").Description == "Concept prose", "native desktop selects authored concepts");
            Require(pages.Prepare("topic.unit.0").Description is null, "native scenario description policy is applied");
            Require(pages.Prepare("topic.improvement.1").AuthoredFacts.Single() == "improvement.effect.improvements.authored.1", "native facts use semantic identities");
            Require(before.SequenceEqual(OpenCiv2.Formats.NativeWorldCodec.Encode(runtime.World, runtime.Process)), "native pages preserve world bytes");
            Require(random == runtime.GameplayRandom.Capture() && presentation == runtime.PresentationRandom.Capture(), "native pages preserve both RNGs");
            owner.Dispose(); Require(owner.PrepareEncyclopediaPages() is null, "disposed native desktop publishes no pages");
        });
        File.WriteAllText(Path.Combine(output, "desktop-encyclopedia.json"), JsonSerializer.Serialize(new { passed = true, checks, sourceFree = true, classicAndNative = true }));
        File.WriteAllText(Path.Combine(output, "desktop-encyclopedia.identity.json"), ApplicationIdentity.Read(typeof(DesktopEncyclopediaChecks).Assembly, typeof(FoundationSuite).Assembly));
        Console.WriteLine("Encyclopedia content checks passed: " + checks.ToString(CultureInfo.InvariantCulture));
    }
}
