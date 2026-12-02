using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static RuleDefinitions EncyclopediaRules() => Installed(new RulesInput().Load().Input).Definitions.Snapshot();
    private static string EncyclopediaIndices()
    {
        var text = new StringBuilder();
        foreach (var (section, count) in new[] { ("ADVANCE", 100), ("IMPROVEMENT", 39), ("WONDER", 28),
            ("UNIT", 62), ("GOVERNMENT", 7), ("TERRAIN", 33) })
        {
            text.Append("@@").Append(section).Append("_INDEX\n");
            for (int i = 0; i < count; ++i) { text.Append(i).Append('\n'); }
            text.Append("-2\n@END_").Append(section).Append('\n');
        }
        return text.Append("@CONCEPT_DESCRIPTIONS\n@@Same title\nprose\n@@Same title\nother prose\n@END\n").ToString();
    }

    private static void ClassicEncyclopediaIndices()
    {
        var input = new ClassicTextInput(); input.Files["home/DESCRIBE.TXT"] = EncyclopediaIndices();
        var rules = EncyclopediaRules();
        var advances = rules.Advances.ToArray(); advances[1] = advances[1] with { Enabled = false };
        advances[2] = advances[2] with { Identity = advances[2].Identity with { Name = advances[0].Identity.Name } };
        var buildings = rules.Improvements.ToArray(); buildings[2] = buildings[2] with { Prerequisite = AdvanceReference.Never };
        buildings[40] = buildings[40] with { Prerequisite = AdvanceReference.Never };
        var units = rules.Units.ToArray(); units[3] = units[3] with { Prerequisite = AdvanceReference.Never };
        rules = rules with { Advances = new(advances), Improvements = new(buildings), Units = new(units) };
        List<int> abbreviations = [];
        using var reader = input.Reader();
        var catalog = ClassicEncyclopediaContent.Load(reader, rules, item =>
        { abbreviations.Add(item); return item == 13 ? "Gls" : item == 14 ? "gls" : "Grs"; }, "Bouclier");
        Equal(265, catalog.Entries.Count); Equal(7, catalog.Sections.Count);
        Equal(true, catalog.Sections.All(s => s.Source == "home/DESCRIBE.TXT"));
        ClassicEncyclopediaEntry Entry(EncyclopediaKind kind, int item) => catalog.Entries.Single(e => e.Kind == kind && e.Item == item);
        Equal(1, Entry(EncyclopediaKind.Improvement, 1).Description);
        Equal(38, Entry(EncyclopediaKind.Improvement, 38).Description);
        Equal(0, Entry(EncyclopediaKind.Wonder, 39).Description); Equal(27, Entry(EncyclopediaKind.Wonder, 66).Description);
        Equal("terrain 13 Bouclier", Entry(EncyclopediaKind.Terrain, 13).Name);
        Equal("terrain 14", Entry(EncyclopediaKind.Terrain, 14).Name);
        Equal(false, abbreviations.Any(i => i < 13 || i == 24));
        Equal(false, catalog.Entries.Any(e => e.Kind == EncyclopediaKind.Terrain && e.Item == 24));
        Equal(Entry(EncyclopediaKind.Advance, 0).Name, Entry(EncyclopediaKind.Advance, 2).Name);
        Equal("Same title", Entry(EncyclopediaKind.Concept, 0).Name); Equal("Same title", Entry(EncyclopediaKind.Concept, 1).Name);
        Equal(1, Entry(EncyclopediaKind.Concept, 1).Description); Equal(false, reader.IsOpen);
        Equal("caller", input.Directories.Working); Equal("scenario", input.Directories.Search);
    }

    private static void ClassicEncyclopediaFallback()
    {
        var input = new ClassicTextInput(); input.Directories.Extension = "FRE";
        input.Files["scenario/DESCRIBE.FRE"] = "@@ADVANCE_INDEX\n-1\n0x2,tail\n-2\n@END\n";
        input.Files["home/DESCRIBE.FRE"] = EncyclopediaIndices();
        using var reader = input.Reader(); var rules = EncyclopediaRules();
        var catalog = ClassicEncyclopediaContent.Load(reader, rules, _ => "", "Shield");
        var advances = catalog.Entries.Where(e => e.Kind == EncyclopediaKind.Advance).ToArray();
        Equal(2, advances.Length); Equal(-1, advances[0].Description); Equal(2, advances[1].Description);
        Equal("scenario/DESCRIBE.FRE", catalog.Sections.Single(s => s.Kind == EncyclopediaKind.Advance).Source);
        Equal("home/DESCRIBE.FRE", catalog.Sections.Single(s => s.Kind == EncyclopediaKind.Wonder).Source);
        // No retained rows survive a new load with missing files/sections.
        input.Files.Clear();
        var missing = ClassicEncyclopediaContent.Load(reader, rules, _ => "", "Shield");
        Equal(0, missing.Entries.Count); Equal(7, missing.Sections.Count); Equal(true, missing.Sections.All(s => s.Source is null));
        Equal(171, catalog.Entries.Count); Equal(false, reader.IsOpen);
    }

    private static void ClassicEncyclopediaDescriptions()
    {
        var input = new ClassicTextInput();
        input.Files["scenario/DESCRIBE.TXT"] = "@@ADVANCE_INDEX\n1\n0\n-1\n-2\n@@Unrelated header A\n  ^* Caf\xe9  \r\n\r\n;skip\n ;literal\n@@Unrelated header B\nB %STRING0\n@STOP\n"
            + "@CONCEPT_DESCRIPTIONS\n@@Same\nFirst\n@@Same\nSecond\n@END\n";
        using var reader = input.Reader();
        var first = ClassicEncyclopediaContent.Description(reader, EncyclopediaKind.Advance, 0);
        Equal("  ^* Café  \r\n\r\n ;literal\r\n", first.Text); Equal("scenario/DESCRIBE.TXT", first.Source);
        Equal("B %STRING0\r\n", ClassicEncyclopediaContent.Description(reader, EncyclopediaKind.Advance, 1).Text);
        Equal("Second\r\n", ClassicEncyclopediaContent.Description(reader, EncyclopediaKind.Concept, 1).Text);
        Equal(null, ClassicEncyclopediaContent.Description(reader, EncyclopediaKind.Advance, 2).Text);
        int opens = input.Opens.Count;
        Equal(null, ClassicEncyclopediaContent.Description(reader, EncyclopediaKind.Advance, -1).Text); Equal(opens, input.Opens.Count);
        Throws<ArgumentOutOfRangeException>(() => ClassicEncyclopediaContent.Description(reader, EncyclopediaKind.Advance, -2));
        Throws<ArgumentOutOfRangeException>(() => ClassicEncyclopediaContent.Description(reader, (EncyclopediaKind)100, 0));
        // Raw prose is assembled across F03 provider windows, with no token/edge trimming.
        string prose = new string('x', 254) + "@inside line\n" + new string('y', 5000);
        input.Files["scenario/DESCRIBE.TXT"] = "@@UNIT_INDEX\n0\n-2\n@@Anything\n;" + new string('c', 700) + "\n" + prose;
        string expected = (new string('x', 254) + "@inside line\r\n" + new string('y', 5000))[..4095];
        Equal(expected, ClassicEncyclopediaContent.Description(reader, EncyclopediaKind.Unit, 0).Text);
        input.Files["scenario/DESCRIBE.TXT"] = "@@UNIT_INDEX\n0\n-2\n@@Anything\nlast without newline";
        Equal("last without newline", ClassicEncyclopediaContent.Description(reader, EncyclopediaKind.Unit, 0).Text);
        Equal(false, reader.IsOpen);
    }

    private static void ClassicEncyclopediaAdmission()
    {
        var rules = EncyclopediaRules();
        foreach (string text in new[] { "@@ADVANCE_INDEX\n0\n", "@@ADVANCE_INDEX\n0\n@@No sentinel\n",
            "@@ADVANCE_INDEX\n-3\n-2\n", "@@ADVANCE_INDEX\n" + string.Concat(Enumerable.Repeat("0\n", 101)) + "-2\n",
            "@@IMPROVEMENT_INDEX\n", "@CONCEPT_DESCRIPTIONS\n@@Topic\nNo end\n" })
        {
            var input = new ClassicTextInput(); input.Files["scenario/DESCRIBE.TXT"] = text;
            using var reader = input.Reader();
            ContentError("invalid-content", () => ClassicEncyclopediaContent.Load(reader, rules, _ => "", "Shield"));
            Equal(false, reader.IsOpen); Equal("caller", input.Directories.Working);
        }
        var fixture = new ClassicTextInput(); fixture.Files["scenario/DESCRIBE.TXT"] = "@@ADVANCE_INDEX\n0\n-2\n@@Topic\nProse\n@END\n";
        using var read = fixture.Reader();
        // Force a provider failure only once the selected prose is about to be read.
        fixture.Traces["scenario/DESCRIBE.TXT"] = new();
        var trace = fixture.Traces["scenario/DESCRIBE.TXT"];
        trace.OnRead = () => { if (trace.Reads == 5) { trace.Override = new(TextReadStatus.Failure, new([])); } };
        ContentError("invalid-content", () => ClassicEncyclopediaContent.Description(read, EncyclopediaKind.Advance, 0));
        Equal(false, read.IsOpen);
    }

    private static void ClassicEncyclopediaImprovementFacts()
    {
        var input = new ClassicTextInput(); input.Files["scenario/PEDIA.TXT"] = "@PEDIAIMPROVE39\n;ignore\n\n ^* First \n**^\n  * Second\n@END\n";
        input.Files["home/PEDIA.TXT"] = "@PEDIAIMPROVE1\n^Home\n@END\n";
        using var reader = input.Reader();
        var facts = ClassicEncyclopediaContent.ImprovementFacts(reader, 39);
        Equal("First  Second", facts.Text); Equal("scenario/PEDIA.TXT", facts.Source);
        Equal("Home", ClassicEncyclopediaContent.ImprovementFacts(reader, 1).Text);
        Equal("", ClassicEncyclopediaContent.ImprovementFacts(reader, 66).Text);
        input.Files["scenario/PEDIA.TXT"] = "@PEDIAIMPROVE39\n^unterminated";
        ContentError("invalid-content", () => ClassicEncyclopediaContent.ImprovementFacts(reader, 39));
        Throws<ArgumentOutOfRangeException>(() => ClassicEncyclopediaContent.ImprovementFacts(reader, 0));
        Throws<ArgumentOutOfRangeException>(() => ClassicEncyclopediaContent.ImprovementFacts(reader, 67));
        Equal(false, reader.IsOpen);
    }

    private static void ClassicEncyclopediaUnitFacts()
    {
        var input = new ClassicTextInput();
        input.Files["scenario/PEDIA.TXT"] = "@PEDIAUNITFACTS\n" + string.Concat(Enumerable.Range(0, 15).Select(i => (i % 2 == 0 ? "^" : "X") + "row" + i + "\n"));
        using var reader = input.Reader();
        for (int bit = 0; bit < 15; ++bit)
        { Equal("row" + bit + " ", ClassicEncyclopediaContent.UnitFacts(reader, StateConversion.DecodeUnitAbilities(1U << bit)).Text); }
        Equal(string.Concat(Enumerable.Range(0, 15).Select(i => "row" + i + " ")),
            ClassicEncyclopediaContent.UnitFacts(reader, StateConversion.DecodeUnitAbilities(0x7fff)).Text);
        Equal("", ClassicEncyclopediaContent.UnitFacts(reader, StateConversion.DecodeUnitAbilities(0x8000)).Text);
        input.Files["scenario/PEDIA.TXT"] = "@PEDIAUNITFACTS\n" + string.Concat(Enumerable.Repeat("^row\n", 14));
        ContentError("invalid-content", () => ClassicEncyclopediaContent.UnitFacts(reader, new())); // Reads all rows with no abilities.
        input.Files["scenario/PEDIA.TXT"] = "@PEDIAUNITFACTS\n\n" + string.Concat(Enumerable.Repeat("^row\n", 14));
        Equal("", ClassicEncyclopediaContent.UnitFacts(reader, new()).Text);
        ContentError("invalid-content", () => ClassicEncyclopediaContent.UnitFacts(reader, StateConversion.DecodeUnitAbilities(1)));
        Equal(false, reader.IsOpen);
    }

    private static void ClassicEncyclopediaAdvanceFacts()
    {
        var input = new ClassicTextInput(); input.Files["home/PEDIA.TXT"] = "@PEDIACIVFACTS\n"
            + string.Concat(Enumerable.Range(0, 12).Select(i => (i % 2 == 0 ? "^" : "*") + "Fact " + i + "\n")) + "^Expires\n";
        using var reader = input.Reader();
        var known = new Dictionary<int, int[]>
        {
            [54] = [0],
            [15] = [0, 11],
            [31] = [0],
            [71] = [0],
            [21] = [0],
            [18] = [1],
            [66] = [2],
            [67] = [3],
            [70] = [4],
            [56] = [5],
            [24] = [6],
            [89] = [7],
            [59] = [8],
            [32] = [9],
            [60] = [10]
        };
        for (int advance = 0; advance < 100; ++advance)
        {
            var facts = ClassicEncyclopediaContent.AdvanceFacts(reader, advance, true);
            int[] expected = known.GetValueOrDefault(advance, []);
            Equal(new OwnedList<int>(expected), new(facts.Facts.Select(f => f.Row)));
            Equal(new OwnedList<string>(expected.Select(i => (i % 2 == 0 ? "" : "*") + "Fact " + i)), new(facts.Facts.Select(f => f.Text)));
            Equal("Expires  ", facts.ExpirationPrefix); Equal("home/PEDIA.TXT", facts.Source);
        }
        var overridden = ClassicEncyclopediaContent.AdvanceFacts(reader, 15, false);
        Equal(0, overridden.Facts.Count); Equal("Expires  ", overridden.ExpirationPrefix);
        input.Files["home/PEDIA.TXT"] = "@PEDIACIVFACTS\n" + string.Concat(Enumerable.Repeat("^row\n", 12));
        ContentError("invalid-content", () => ClassicEncyclopediaContent.AdvanceFacts(reader, 15, false));
        input.Files["home/PEDIA.TXT"] += "Plain prefix\n";
        Equal("Plain prefix ", ClassicEncyclopediaContent.AdvanceFacts(reader, 0, true).ExpirationPrefix);
        input.Files.Clear(); var missing = ClassicEncyclopediaContent.AdvanceFacts(reader, 15, true);
        Equal(0, missing.Facts.Count); Equal(null, missing.Source); Equal(null, missing.ExpirationPrefix);
        Equal(false, reader.IsOpen);
    }
}
