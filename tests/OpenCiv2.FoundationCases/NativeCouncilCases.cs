using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Independently authored Appendix C table; not generated from the implementation.
    private static readonly string[][] CouncilNamesFixture =
    [
        "unit-shortage land-capability-lag naval-capability-lag no-barracks undefended-capital ready peaceful-power".Split(' '),
        "science-lag low-science-rate research-building-shortage trade-shortage competitive-research reserved science-lead".Split(' '),
        "treasury-deficit economic-technology-needed economic-building-shortage trade-technology-needed trade-capacity-shortage low-surplus healthy-surplus".Split(' '),
        "no-contact alliance-opportunity diplomatic-technology-needed poor-relations intelligence-needed seek-exchanges relations-established".Split(' '),
        "democratic-disorder luxury-spending-needed unhappiness balanced-without-luxuries content celebrating".Split(' ')
    ];
    private sealed class CouncilInput
    {
        public JsonObject Document { get; } = new() { ["format"] = "openciv2-council/1", ["locale"] = "en", ["eras"] = new JsonArray(), ["anarchy"] = new JsonObject { ["caption"] = "Anarchy 世界" } };
        public CouncilInput()
        {
            foreach (string era in new[] { "early", "middle", "late" })
            {
                var opinions = new JsonArray();
                foreach (var (advisor, names) in new[] { "military", "science", "economic", "foreign", "domestic" }.Zip(CouncilNamesFixture))
                    foreach (string opinion in names)
                        opinions.Add((JsonNode)new JsonObject
                        {
                            ["advisor"] = advisor,
                            ["opinion"] = opinion,
                            ["opening"] = new JsonObject { ["caption"] = "* Literal ^ %STRING0 世界\n" + era + "/" + advisor + "/" + opinion },
                            ["start"] = "end",
                            ["dialogue"] = JsonNode.Parse("""{"end":{"kind":"end"}}""")
                        });
                Document["eras"]!.AsArray().Add((JsonNode)new JsonObject { ["era"] = era, ["opinions"] = opinions });
            }
        }
        public JsonNode First => Document["eras"]![0]!["opinions"]![0]!;
        public void Graph(string json, string start) { First["dialogue"] = JsonNode.Parse(json); First["start"] = start; }
        public PackInput Pack()
        {
            var pack = new PackInput();
            pack.Manifest["files"]!["council"]!["en"] = pack.Source("council.en.json", Document.ToJsonString());
            pack.Manifest["resources"] = new JsonArray(new JsonObject
            {
                ["id"] = "video.council",
                ["kind"] = "video",
                ["path"] = "council.bin",
                ["sha256"] = ContentIdentity.Sha256(new byte[] { 9, 8, 7 })
            });
            pack.Files["council.bin"] = [9, 8, 7];
            return pack;
        }
        public NativeCouncilCatalog Load() => NativeCouncilContent.Load(ContentPacks.Resolve(Pack().Mount()));
    }
    private static CouncilAdvice CouncilAdviceFixture => new(1, CouncilEra.Early, 1, 1, 1, 1, 1);
    private static OwnedList<CouncilChapter> SelectCouncil(CouncilInput input, CouncilAdvice? advice = null) =>
        input.Load().Find(CouncilEra.Early, CouncilAdvisor.Military, 1).Select(advice ?? CouncilAdviceFixture, new PresentationRandom(new ControlledChoices(new([])), "council"), "opening");

    private static void NativeCouncilNamesAndCoverage()
    {
        var input = new CouncilInput(); var catalog = input.Load(); Equal(102, catalog.Dialogues.Count);
        foreach (var era in Enum.GetValues<CouncilEra>())
            foreach (var advisor in Enum.GetValues<CouncilAdvisor>())
                for (int opinion = 1; opinion <= CouncilNamesFixture[(int)advisor].Length; ++opinion)
                {
                    string name = CouncilNamesFixture[(int)advisor][opinion - 1];
                    Equal(name, CouncilContentNames.Opinion(advisor, opinion));
                    var entry = catalog.Find(era, advisor, opinion);
                    Equal(1, entry.StepCount); Equal(advisor, entry.Opening.Advisor!.Value);
                    Equal("* Literal ^ %STRING0 世界\n" + era.ToString().ToLowerInvariant() + "/" + advisor.ToString().ToLowerInvariant() + "/" + name, entry.Opening.Caption);
                }
        Equal(null, catalog.Anarchy.Advisor); Equal("Anarchy 世界", catalog.Anarchy.Caption);
        Equal("reserved", CouncilContentNames.Opinion(CouncilAdvisor.Science, 6));
        Throws<ArgumentOutOfRangeException>(() => catalog.Find(CouncilEra.Early, CouncilAdvisor.Domestic, 7));
        Throws<ArgumentOutOfRangeException>(() => catalog.Find((CouncilEra)3, CouncilAdvisor.Military, 1));
        Throws<ArgumentOutOfRangeException>(() => CouncilContentNames.Opinion((CouncilAdvisor)9, 1));
        input.Document["eras"] = new JsonArray(input.Document["eras"]!.AsArray().Reverse().Select(n => n!.DeepClone()).ToArray());
        foreach (var era in input.Document["eras"]!.AsArray()) era!["opinions"] = new JsonArray(era["opinions"]!.AsArray().Reverse().Select(n => n!.DeepClone()).ToArray());
        var reordered = input.Load(); Sequence(catalog.Dialogues.Select(d => d.Opening), reordered.Dialogues.Select(d => d.Opening));
        input.First["opening"]!["caption"] = "changed"; Equal(false, catalog.Dialogues.Any(d => d.Opening.Caption == "changed"));
    }
    private static void NativeCouncilSchemaAdmission()
    {
        void Reject(Action<CouncilInput> change)
        { var i = new CouncilInput(); change(i); ContentError("invalid-content", () => i.Load()); }
        Reject(i => i.Document["eras"]!.AsArray().RemoveAt(2));
        Reject(i => i.Document["eras"]![2]!["era"] = "early");
        Reject(i => i.Document["eras"]![2]!["era"] = "modern");
        Reject(i => i.Document["eras"]![0]!["opinions"]!.AsArray().RemoveAt(0));
        Reject(i => i.Document["eras"]![0]!["opinions"]!.AsArray().Add(i.First.DeepClone()));
        Reject(i => i.First["advisor"] = "Military");
        Reject(i => i.First["opinion"] = "science-lag");
        Reject(i => i.First["opening"]!["caption"] = null);
        Reject(i => i.First["opening"]!["caption"] = 1);
        Reject(i => i.First["opening"]!["extra"] = true);
        Reject(i => i.Document["anarchy"] = null);
        Reject(i => i.Document["anarchy"]!["caption"] = false);
        Reject(i => i.Document["locale"] = "fr");
        Reject(i => i.Document["extra"] = true);
        Reject(i => i.Document["extensions"] = JsonNode.Parse("""{"bad":{}}"""));
        var accepted = new CouncilInput(); accepted.Document["anarchy"]!["caption"] = null;
        accepted.First["opening"]!["caption"] = ""; accepted.Document["extensions"] = JsonNode.Parse("""{"org.author":{"inert":true}}""");
        Equal(null, accepted.Load().Anarchy.Caption); Equal("", accepted.Load().Dialogues[0].Opening.Caption);
    }
    private static void NativeCouncilGraphAdmission()
    {
        foreach (var (graph, start) in new[]
        {
            ("{}", "missing"),
            ("""{"end":{"kind":"end"},"unused":{"kind":"end"}}""", "end"),
            ("""{"gate":{"kind":"chance","probability":{"numerator":1,"denominator":2},"onSuccess":"end","onFailure":"missing"},"end":{"kind":"end"}}""", "gate"),
            ("""{"gate":{"kind":"chance","probability":{"numerator":0,"denominator":1},"onSuccess":"gate","onFailure":"end"},"end":{"kind":"end"}}""", "gate"),
            ("""{"first":{"kind":"chance","probability":{"numerator":1,"denominator":1},"onSuccess":"second","onFailure":"second"},"second":{"kind":"chance","probability":{"numerator":1,"denominator":1},"onSuccess":"first","onFailure":"first"}}""", "first"),
            ("""{"end":{"kind":"end","caption":"ignored?"}}""", "end"),
            ("""{"end":{"kind":"unknown"}}""", "end"),
            ("""{"Bad Step":{"kind":"end"}}""", "Bad Step"),
            ("""{"response":{"kind":"response","advisor":"science","opinion":"unit-shortage","caption":null,"whenIncluded":"end","whenSkipped":"end"},"end":{"kind":"end"}}""", "response"),
            ("""{"response":{"kind":"response","advisor":"science","caption":null,"whenIncluded":"end","whenSkipped":"end"},"end":{"kind":"end"}}""", "response")
        })
        { var input = new CouncilInput(); input.Graph(graph, start); ContentError("invalid-content", () => input.Load()); }
        var large = new CouncilInput(); var nodes = new JsonObject();
        for (int i = 0; i < 4000; ++i) nodes["step" + i] = new JsonObject
        { ["kind"] = "response", ["advisor"] = "science", ["opinion"] = "reserved", ["caption"] = null, ["whenIncluded"] = "step" + (i + 1), ["whenSkipped"] = "step" + (i + 1) };
        nodes["step4000"] = new JsonObject { ["kind"] = "end" }; large.First["start"] = "step0"; large.First["dialogue"] = nodes;
        Equal(1, SelectCouncil(large).Count); // Iterative validation/selection, no recursion-depth limit.
    }
    private static void NativeCouncilResponsesAndLimit()
    {
        var input = new CouncilInput(); input.Graph("""
            {"repeat":{"kind":"response","advisor":"military","opinion":null,"caption":"same as opening speaker","whenIncluded":"duplicate","whenSkipped":"duplicate"},
             "duplicate":{"kind":"response","advisor":"military","opinion":null,"caption":"duplicate response","whenIncluded":"science","whenSkipped":"science"},
             "science":{"kind":"response","advisor":"science","opinion":"science-lag","caption":null,"whenIncluded":"gate","whenSkipped":"gate"},
             "gate":{"kind":"chance","probability":{"numerator":1,"denominator":1},"onSuccess":"end","onFailure":"end"},"end":{"kind":"end"}}
            """, "repeat");
        var selected = SelectCouncil(input); Equal(3, selected.Count); Equal("same as opening speaker", selected[1].Caption); Equal(null, selected[2].Caption);
        Equal(CouncilAdvisor.Science, selected[2].Advisor!.Value); // No chance draw after the third chapter.
        input.First["dialogue"]!["repeat"]!["opinion"] = "ready";
        selected = SelectCouncil(input); Equal(3, selected.Count); Equal("duplicate response", selected[1].Caption); // Skipping did not mark the advisor heard.
        input.First["dialogue"]!["gate"] = JsonNode.Parse("""{"kind":"end"}""");
        input.First["dialogue"]!.AsObject().Remove("end");
        selected = SelectCouncil(input, CouncilAdviceFixture with { Science = 6 });
        Equal(2, selected.Count); Equal("duplicate response", selected[1].Caption);
        var dialogue = input.Load().Dialogues[0]; var random = new PresentationRandom(7, "council"); var before = random.Capture();
        Throws<ArgumentException>(() => dialogue.Select(CouncilAdviceFixture with { Military = 2 }, random, "opening"));
        Throws<ArgumentException>(() => dialogue.Select(CouncilAdviceFixture with { Era = CouncilEra.Late }, random, "opening"));
        Throws<ArgumentOutOfRangeException>(() => dialogue.Select(CouncilAdviceFixture with { Domestic = 7 }, random, "opening"));
        Equal(before, random.Capture());
    }
}
