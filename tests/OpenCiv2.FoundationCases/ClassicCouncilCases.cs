using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ClassicCouncilDefinition CompileCouncil(string body, ClassicTextInput? input = null)
    {
        input ??= new(); input.Files["home/COUNCIL0.TXT"] = "@M1\n" + body;
        using var reader = input.Reader();
        var result = ClassicCouncilContent.Read(reader, CouncilEra.Early, CouncilAdvisor.Military, 1, "video.council")!;
        Equal(false, reader.IsOpen); return result;
    }
    private static CouncilDialogue AdmitCouncil(ClassicCouncilDefinition definition)
    {
        var input = new CouncilInput(); input.Document["eras"]![0]!["opinions"]![0] = JsonNode.Parse(definition.Opinion.GetRawText());
        return input.Load().Find(CouncilEra.Early, CouncilAdvisor.Military, 1);
    }
    private static OwnedList<CouncilChapter> ClassicCouncilSelect(ClassicCouncilDefinition definition, CouncilAdvice? advice = null) =>
        AdmitCouncil(definition).Select(advice ?? CouncilAdviceFixture, new PresentationRandom(new ControlledChoices(new([])), "council"), "converted");
    private static PresentationRandom ClassicCouncilRandom(ClassicCouncilDefinition definition, int draw)
    {
        var code = ChoiceCode.Secondary((uint)((ulong)(2 * draw - 1) * uint.MaxValue / 20));
        var choices = definition.Opinion.GetProperty("dialogue").EnumerateObject().Where(p => p.Value.GetProperty("kind").GetString() == "chance")
            .Select(p => Choice.Create(new("P09.council-chance", "converted/early/military/unit-shortage/" + p.Name), new SamplingLaw.SecondaryRange(1, 10), code));
        return new(new ControlledChoices(new(choices)), "council");
    }
    private static void ClassicCouncilCaptionsAndFrames()
    {
        var definition = CompileCouncil(" 0x10, 0b11,  * Opening, Caf\xe9 ^ %STRING0 \t\r\n;comment\nM,0d9,-2, still same speaker, literal comma\ns,4294967295,+4, * suppressed\nBAD THIRD RESPONSE\n");
        var result = ClassicCouncilSelect(definition); Equal(3, result.Count);
        Equal("* Opening, Café ^ %STRING0", result[0].Caption); Equal(16, result[0].Clip!.StartFrame); Equal(3, result[0].Clip!.EndFrame);
        Equal("still same speaker, literal comma", result[1].Caption); Equal(9, result[1].Clip!.StartFrame); Equal(-2, result[1].Clip!.EndFrame);
        Equal(null, result[2].Caption); Equal(-1, result[2].Clip!.StartFrame); Equal(4, result[2].Clip!.EndFrame);
        Equal("home/COUNCIL0.TXT", definition.Source.Path);
        var emptyCaption = ClassicCouncilSelect(CompileCouncil("7,8,\nS,3,2,\nE\n"));
        Equal("", emptyCaption[0].Caption); Equal("", emptyCaption[1].Caption);
        Equal(1, ClassicCouncilSelect(CompileCouncil("1,2,only\nEnd,ignored remainder\n")).Count);
    }
    private static void ClassicCouncilAcceptedContinuation()
    {
        var definition = CompileCouncil("1,2,opening\nS2,3,4,science\nR5,#,F,5,6,guarded foreign\nA,7,8,fallback domestic\nE\n");
        Equal(2, definition.Opinion.GetProperty("dialogue").EnumerateObject().Count(p => p.Value.GetProperty("kind").GetString() == "chance"));
        foreach (int science in new[] { 1, 2 })
            for (int draw = 1; draw <= 10; ++draw)
            {
                var random = ClassicCouncilRandom(definition, draw);
                var chapters = AdmitCouncil(definition).Select(CouncilAdviceFixture with { Science = science }, random, "converted");
                Equal(science == 2 ? 3 : 2, chapters.Count);
                Equal(science == 2 && draw > 5 ? "guarded foreign" : "fallback domestic", chapters[^1].Caption);
                Equal(1, random.Capture().Trace!.Events.Count);
                Equal(draw, random.Capture().Trace!.Events[0].Result.AsInteger());
            }
        // A successful R retains false acceptance; a following '#' must skip its remainder.
        definition = CompileCouncil("1,2,opening\nS2,3,4,not selected\n#,E\nR0,#,BAD RETAINED CATEGORY\nA,5,6,after guard\nE\n");
        var controlled = ClassicCouncilRandom(definition, 10);
        var selected = AdmitCouncil(definition).Select(CouncilAdviceFixture, controlled, "converted");
        Equal("after guard", selected[^1].Caption); Equal(1, controlled.Capture().Trace!.Events.Count);
    }
    private static void ClassicCouncilRandomAndDecimal()
    {
        foreach (var (token, expected) in new[] { ("R-2147483648", "same line"), ("r2147483647", "next line"), ("R4294967296", "same line"), ("R0x9", "same line"), ("R+10junk", "next line") })
        {
            var definition = CompileCouncil("1,2,opening\n" + token + ",F,3,4,same line\nA,5,6,next line\nE\n");
            var random = ClassicCouncilRandom(definition, 5);
            var chapters = AdmitCouncil(definition).Select(CouncilAdviceFixture, random, "converted");
            Equal(expected, chapters[1].Caption); Equal(1, random.Capture().Trace!.Events.Count); random.RequireChoicesConsumed();
        }
        var nested = CompileCouncil("1,2,opening\nR0,R10,BAD NEVER EXECUTED\nF,3,4,after two draws\nE\n");
        var controlled = ClassicCouncilRandom(nested, 4);
        Equal("after two draws", AdmitCouncil(nested).Select(CouncilAdviceFixture, controlled, "converted")[1].Caption);
        Equal(2, controlled.Capture().Trace!.Events.Count); controlled.RequireChoicesConsumed();
        var never = CompileCouncil("1,2,opening\nR10,BAD NEVER EXECUTED\nE\n");
        controlled = ClassicCouncilRandom(never, 10);
        Equal(1, AdmitCouncil(never).Select(CouncilAdviceFixture, controlled, "converted").Count); controlled.RequireChoicesConsumed();
    }
    private static void ClassicCouncilSeenAndConstraints()
    {
        var definition = CompileCouncil("1,2,opening\nM2,ignored fields\nS0x2,ignored fields\nS-1,ignored fields\nM1,3,4,response\nM1,ignored duplicate\n#,BAD AFTER FALSE\nF,5,6,final\nBAD AFTER THIRD CHAPTER\n");
        var chapters = ClassicCouncilSelect(definition); Sequence(new[] { "opening", "response", "final" }, chapters.Select(c => c.Caption));
        // After S1 fails, a repeated S1 cannot succeed; only S2 can take the guarded branch.
        definition = CompileCouncil("1,2,opening\nS1,3,4,first\n#,E\nS1,ignored fields\n#,BAD IMPOSSIBLE\nS,5,6,remaining science\nE\n");
        Equal("first", ClassicCouncilSelect(definition)[1].Caption);
        Equal("remaining science", ClassicCouncilSelect(definition, CouncilAdviceFixture with { Science = 2 })[1].Caption);
    }
    private static void ClassicCouncilMalformedAndLifetime()
    {
        foreach (string body in new[] { "", "1,2,opening\n", "1,2,opening\nunknown,1,2,caption\nE\n", "1,2,opening\n\nE\n", "1,2,opening\n#\nE\n", "1,2,opening\nR0\nE\n" })
        {
            var input = new ClassicTextInput(); ContentError("invalid-content", () => CompileCouncil(body, input));
            Equal(1, input.Traces["home/COUNCIL0.TXT"].Closes);
            Equal("caller", input.Directories.Working); Equal("scenario", input.Directories.Search);
        }
        var failed = new ClassicTextInput(); failed.Traces["home/COUNCIL0.TXT"] = new();
        var trace = failed.Traces["home/COUNCIL0.TXT"]; trace.OnRead = () => { if (trace.Reads == 3) trace.Override = new(TextReadStatus.Failure, new([])); };
        ContentError("invalid-content", () => CompileCouncil("1,2,opening\nE\n", failed)); Equal(1, trace.Closes);
        using var reader = new ClassicTextInput().Reader();
        Equal(null, ClassicCouncilContent.Read(reader, CouncilEra.Early, CouncilAdvisor.Military, 1, "video.council")); Equal(false, reader.IsOpen);
        Throws<ArgumentOutOfRangeException>(() => ClassicCouncilContent.Read(reader, (CouncilEra)3, CouncilAdvisor.Military, 1, "video.council"));
    }
    private static void ClassicCouncilFallbackAndWindows()
    {
        var input = new ClassicTextInput(); input.Directories.Extension = "FRE";
        input.Files["scenario/COUNCIL0.FRE"] = "@M1\n1,2,scenario\nE\n";
        input.Files["home/COUNCIL0.FRE"] = "@M1\n1,2,home first\nE\n@M2\n1,2,home second\nE\n";
        using var reader = input.Reader();
        var first = ClassicCouncilContent.Read(reader, CouncilEra.Early, CouncilAdvisor.Military, 1, "video.council")!;
        var second = ClassicCouncilContent.Read(reader, CouncilEra.Early, CouncilAdvisor.Military, 2, "video.council")!;
        Equal("scenario/COUNCIL0.FRE", first.Source.Path); Equal("home/COUNCIL0.FRE", second.Source.Path);
        Equal("scenario", first.Opinion.GetProperty("opening").GetProperty("caption").GetString());
        Equal("caller", input.Directories.Working); Equal("scenario", input.Directories.Search); Equal(false, reader.IsOpen);
        // F03's 254-byte read windows remain distinct parser lines, including a window without newline.
        var windows = CompileCouncil("1,2,opening\n;" + new string('x', 253) + "E\nBAD NOT READ\n");
        Equal(1, ClassicCouncilSelect(windows).Count);
        var deep = CompileCouncil("1,2,opening\n" + string.Concat(Enumerable.Repeat(";,comment\n", 5000)) + "E\n");
        Equal(1, ClassicCouncilSelect(deep).Count);
    }
    private static string ClassicCouncilSourceFixture(int era)
    {
        var source = new StringBuilder();
        for (int advisor = 0; advisor < 5; ++advisor)
            for (int opinion = 1; opinion <= (advisor == 4 ? 6 : 7); ++opinion)
                source.Append('@').Append("MSTFA"[advisor]).Append(opinion).Append("\n9,1,* Café ").Append(era).Append('/').Append(advisor).Append('/').Append(opinion).Append("\nE\n");
        return source.ToString();
    }
    private static void ClassicCouncilCatalogConversion()
    {
        var input = new CouncilInput(); var pack = ContentPacks.Resolve(input.Pack().Mount());
        var sources = Enumerable.Range(0, 3).Select(i => new ContentSource("selected-" + i + ".txt", new(ByteText(ClassicCouncilSourceFixture(i))))).ToArray();
        var conversion = ContentConversions.Council(sources, pack, ["video.council", "video.council", "video.council"], TextCase.Ascii);
        var json = JsonNode.Parse(conversion.Component.ToArray())!.AsObject();
        Equal("en", json["locale"]!.GetValue<string>()); Equal(null, json["anarchy"]!["caption"]);
        var output = new CouncilInput(); foreach (var pair in json) output.Document[pair.Key] = pair.Value?.DeepClone();
        var admitted = output.Load(); Equal(102, admitted.Dialogues.Count);
        foreach (var dialogue in admitted.Dialogues)
            Equal("* Café " + (int)dialogue.Era + "/" + (int)dialogue.Advisor + "/" + dialogue.Opinion, dialogue.Opening.Caption);
        var receipt = conversion.Receipt;
        Equal(102, receipt.GetProperty("opinionCount").GetInt32()); Equal(3, receipt.GetProperty("sources").GetArrayLength());
        for (int i = 0; i < 3; ++i)
            Equal(ContentIdentity.Sha256(sources[i].Bytes.ToArray()), receipt.GetProperty("sources")[i].GetProperty("sha256").GetString());
        Equal(3, receipt.GetProperty("dependencies").GetArrayLength());
        Equal(ContentIdentity.Sha256(conversion.Component.ToArray()), receipt.GetProperty("output").GetProperty("sha256").GetString());
        ContentError("invalid-content", () => ContentConversions.Council(sources, pack, ["missing", "video.council", "video.council"], TextCase.Ascii));
        var broken = sources.ToArray(); broken[2] = new("missing-entries", new(ByteText("@M1\n1,2,only\nE\n")));
        ContentError("invalid-content", () => ContentConversions.Council(broken, pack, ["video.council", "video.council", "video.council"], TextCase.Ascii));
        var second = ContentConversions.Council(sources, pack, ["video.council", "video.council", "video.council"], TextCase.Ascii);
        Equal(conversion.Component, second.Component); Equal(conversion.Receipt.GetRawText(), second.Receipt.GetRawText());
    }
}
