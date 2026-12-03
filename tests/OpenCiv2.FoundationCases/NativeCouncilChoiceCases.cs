using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CouncilInput CouncilChanceInput(int numerator, int denominator)
    {
        var input = new CouncilInput(); input.Graph("""
            {"gate":{"kind":"chance","probability":{"numerator":1,"denominator":2},"onSuccess":"yes","onFailure":"no"},
             "yes":{"kind":"response","advisor":"science","opinion":null,"caption":"success","whenIncluded":"end","whenSkipped":"end"},
             "no":{"kind":"response","advisor":"foreign","opinion":null,"caption":"failure","whenIncluded":"end","whenSkipped":"end"},
             "end":{"kind":"end"}}
            """, "gate");
        input.First["dialogue"]!["gate"]!["probability"]!["numerator"] = numerator;
        input.First["dialogue"]!["gate"]!["probability"]!["denominator"] = denominator;
        return input;
    }
    private static Choice CouncilChoice(string call, int draw) => Choice.Create(
        new("P09.council-chance", call + "/early/military/unit-shortage/gate"), new SamplingLaw.SecondaryRange(1, 10),
        ChoiceCode.Secondary((uint)((ulong)(2 * draw - 1) * uint.MaxValue / 20)));

    private static void NativeCouncilChanceLaw()
    {
        for (int tenths = 0; tenths <= 10; ++tenths)
        {
            var dialogue = CouncilChanceInput(tenths, 10).Load().Dialogues[0];
            for (int draw = 1; draw <= 10; ++draw)
            {
                var choice = CouncilChoice("opening", draw); Equal(draw, choice.Result.AsInteger());
                var random = new PresentationRandom(new ControlledChoices(new([choice])), "council");
                var result = dialogue.Select(CouncilAdviceFixture, random, "opening");
                Equal(2, result.Count); Equal(draw > 10 - tenths ? "success" : "failure", result[1].Caption);
                random.RequireChoicesConsumed(); Equal(choice, random.Capture().Trace!.Events.Single());
            }
        }
        foreach (var (n, d) in new[] { (int.MaxValue, int.MaxValue), (1_000_000_000, 2_000_000_000), (0, int.MaxValue) })
        {
            var random = new PresentationRandom(new ControlledChoices(new([CouncilChoice("opening", 6)])), "council");
            var selected = CouncilChanceInput(n, d).Load().Dialogues[0].Select(CouncilAdviceFixture, random, "opening");
            Equal(n == 0 ? "failure" : "success", selected[1].Caption); random.RequireChoicesConsumed();
        }
    }
    private static void NativeCouncilProbabilityAdmission()
    {
        foreach (var (n, d) in new[] { (-1, 10), (11, 10), (1, 0), (0, -1), (1, 3), (int.MaxValue, 1) })
            ContentError("invalid-content", () => CouncilChanceInput(n, d).Load());
        foreach (string token in new[] { "1.1", "\"1\"", "true", "null", "2147483648" })
        {
            var input = CouncilChanceInput(1, 2); input.First["dialogue"]!["gate"]!["probability"]!["numerator"] = JsonNode.Parse(token);
            ContentError(token == "1.1" ? "invalid-integer" : token == "2147483648" ? "integer-range" : "invalid-content", () => input.Load());
        }
        var exact = CouncilChanceInput(1, 2); exact.First["dialogue"]!["gate"]!["probability"]!["numerator"] = JsonNode.Parse("1e0");
        Equal(102, exact.Load().Dialogues.Count); // Mathematical integer spelling, never lossy floating conversion.
    }
    private static void NativeCouncilChoiceReplayAndOrder()
    {
        var input = CouncilChanceInput(1, 2); var first = input.Load().Dialogues[0];
        var nodes = input.First["dialogue"]!.AsObject(); input.First["dialogue"] = new JsonObject(nodes.Reverse().Select(p => KeyValuePair.Create<string, JsonNode?>(p.Key, p.Value!.DeepClone())));
        var second = input.Load().Dialogues[0];
        var random = new PresentationRandom(29, "council"); random.RecordChoices(4);
        var prefix = first.Select(CouncilAdviceFixture, random, "first"); var saved = random.Capture();
        var expected = first.Select(CouncilAdviceFixture, random, "second");
        var restored = new PresentationRandom(0, "council"); restored.Restore(RandomCheckpointCodec.Decode(RandomCheckpointCodec.Encode(saved)), 100);
        Equal(expected, second.Select(CouncilAdviceFixture, restored, "second")); Equal(random.Capture(), restored.Capture());
        var replay = new PresentationRandom(new ControlledChoices(random.Capture().Trace!.Events), "council");
        Equal(prefix, second.Select(CouncilAdviceFixture, replay, "first"));
        Equal(expected, second.Select(CouncilAdviceFixture, replay, "second")); replay.RequireChoicesConsumed();
        var missing = new PresentationRandom(new ControlledChoices(new([])), "council"); var before = missing.Capture();
        ChoiceFails(ChoiceFailure.Missing, () => first.Select(CouncilAdviceFixture, missing, "first"), new("P09.council-chance", "first/early/military/unit-shortage/gate"));
        Equal(before, missing.Capture());
    }
    private static void NativeCouncilMediaAdmission()
    {
        var input = new CouncilInput(); input.First["opening"]!["clip"] = JsonNode.Parse("""{"resource":"video.council","startFrame":19,"endFrame":-3}""");
        input.Document["anarchy"]!["caption"] = null;
        input.Document["anarchy"]!["clip"] = JsonNode.Parse("""{"resource":"video.council","startFrame":-2147483648,"endFrame":2147483647}""");
        input.Graph("""{"response":{"kind":"response","advisor":"science","opinion":null,"caption":null,"clip":{"resource":"video.council","startFrame":8,"endFrame":2},"whenIncluded":"end","whenSkipped":"end"},"end":{"kind":"end"}}""", "response");
        var catalog = input.Load(); var selected = catalog.Dialogues[0].Select(CouncilAdviceFixture, new PresentationRandom(7, "council"), "opening");
        Equal(19, selected[0].Clip!.StartFrame); Equal(-3, selected[0].Clip!.EndFrame);
        Equal(null, selected[1].Caption); Equal(8, selected[1].Clip!.StartFrame); Equal(2, selected[1].Clip!.EndFrame);
        Equal(int.MinValue, catalog.Anarchy.Clip!.StartFrame); Equal(int.MaxValue, catalog.Anarchy.Clip!.EndFrame);
        Equal(ResourceKind.Video, selected[0].Clip!.Resource.Kind); Equal(new OwnedList<byte>([9, 8, 7]), selected[0].Clip!.Resource.File.Bytes);
        foreach (var change in new Action<JsonNode>[] { c => c["resource"] = "absent",
            c => c["endFrame"] = "2", c => c.AsObject().Remove("startFrame"), c => c["extra"] = true })
        {
            var invalid = new CouncilInput(); var clip = input.First["opening"]!["clip"]!.DeepClone(); change(clip);
            invalid.First["opening"]!["clip"] = clip; ContentError("invalid-content", () => invalid.Load());
        }
        var fractional = new CouncilInput(); fractional.First["opening"]!["clip"] = JsonNode.Parse("""{"resource":"video.council","startFrame":0.5,"endFrame":1}""");
        ContentError("invalid-integer", () => fractional.Load());
        var pack = input.Pack(); pack.Manifest["resources"]![0]!["kind"] = "audio";
        ContentError("invalid-content", () => NativeCouncilContent.Load(ContentPacks.Resolve(pack.Mount())));
        input.First["opening"]!["clip"] = null; ContentError("invalid-content", () => input.Load());
        Equal(19, catalog.Dialogues[0].Opening.Clip!.StartFrame); // Failed replacement cannot alter admitted data.
    }
    private static void NativeCouncilLocaleArchive()
    {
        var input = new CouncilInput(); var parent = input.Pack();
        foreach (string kind in ContentPacks.LocalizedComponents) parent.Document(kind, "fr", kind + ".fr.json", "unused");
        input.Document["locale"] = "fr";
        parent.Manifest["files"]!["council"]!["fr"] = parent.Source("council.fr.json", input.Document.ToJsonString());
        var child = new PackInput("authored.council-translation", false); child.Parent(parent);
        input.First["opening"]!["caption"] = "Conseil choisi 世界";
        input.First["opening"]!["clip"] = JsonNode.Parse("""{"resource":"video.council","startFrame":12,"endFrame":4}""");
        child.Manifest["files"]!["council"] = new JsonObject { ["fr"] = child.Source("selected.fr.json", input.Document.ToJsonString()) };
        var archive = ContentArchive.Capture(child.Mount(), [parent.Mount()], "fr");
        var fallback = ContentArchive.Capture(child.Mount(), [parent.Mount()], "absent");
        parent.Files.Clear(); child.Files.Clear(); input.Document["eras"] = new JsonArray();
        var catalog = NativeCouncilContent.Load(archive.Load());
        Equal("fr", catalog.Locale); Equal("authored.council-translation", catalog.Source.Owner.Id);
        Equal("selected.fr.json", catalog.Source.Receipt.Path); Equal("Conseil choisi 世界", catalog.Dialogues[0].Opening.Caption);
        Equal(new OwnedList<byte>([9, 8, 7]), catalog.Dialogues[0].Opening.Clip!.Resource.File.Bytes);
        Equal(102, catalog.Dialogues.Count); Equal("en", NativeCouncilContent.Load(fallback.Load()).Locale);
    }
}
