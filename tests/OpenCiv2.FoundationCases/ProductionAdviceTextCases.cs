using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P06 §production advice, native §6.2. Independently authored fragments.
    private static JsonObject ProductionAdviceDocument() => JsonNode.Parse("""
        {"format":"openciv2-text/1","locale":"en","labels":[],"helpTopics":[],"facts":[],
         "messages":[
          {"id":"military","parameters":{"name":"text"},"title":[{"text":"Military counsel"}],"body":[{"text":"Military: "},{"parameter":"name"}],"choices":[]},
          {"id":"domestic","parameters":{"name":"text"},"title":[{"text":"Domestic counsel"}],"body":[{"text":"Domestic: "},{"parameter":"name"}],"choices":[]},
          {"id":"guard","parameters":{"name":"text"},"body":[{"text":"Defend with "},{"parameter":"name"}],"choices":[]},
          {"id":"facility","parameters":{"name":"text"},"body":[{"text":"Build "},{"parameter":"name"}],"choices":[]},
          {"id":"wonder","parameters":{"name":"text"},"body":[{"text":"A lasting wonder: "},{"parameter":"name"}],"choices":[]},
          {"id":"fallback","parameters":{"name":"text"},"body":[{"text":"Consider "},{"parameter":"name"}],"choices":[]}
         ],
         "productionAdvice":{"headings":{"military":"military","domestic":"domestic"},
          "recommendations":[{"productionName":"City Guard","message":"guard"},{"productionName":"Selected Facility","message":"facility"}],
          "wonderMessage":"wonder","defaultMessage":"fallback"}}
        """)!.AsObject();

    private static NativeProductionAdviceText NativeAdvice(JsonObject? text = null)
    {
        var pack = new PackInput();
        pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", (text ?? ProductionAdviceDocument()).ToJsonString());
        var archive = ContentArchive.Capture(pack.Mount()); pack.Files.Clear();
        return new(archive.Load());
    }

    private static void ProductionAdviceTextSelection()
    {
        var input = new ClassicTextInput();
        input.Files["scenario/ADVICE.TXT"] = string.Join("\n\n\n", new[]
        {
            "@MILITARY\n@TITLE=Military counsel\nMilitary: %STRING0",
            "@DOMESTIC\n@TITLE=Domestic counsel\nDomestic: %STRING0",
            "@@City Guard\nDefend with %STRING0",
            "@@Selected Facility\nBuild %STRING0",
            "@@WONDER\nA lasting wonder: %STRING0",
            "@@DEFAULT\nConsider %STRING0"
        }) + "\n";
        using var reader = input.Reader();
        IProductionAdviceText[] texts = [new ClassicProductionAdviceText(reader), NativeAdvice()];
        foreach (var text in texts)
        {
            Equal(new ProductionAdviceText("Military counsel", "Military: CITY GUARD\nDefend with CITY GUARD"), text.Read(true, "CITY GUARD", false));
            Equal(new ProductionAdviceText("Domestic counsel", "Domestic: Selected Facility\nBuild Selected Facility"), text.Read(false, "Selected Facility", false));
            Equal(new ProductionAdviceText("Domestic counsel", "Domestic: City Guard\nDefend with City Guard"), text.Read(false, "City Guard", false));
            Equal(new ProductionAdviceText("Domestic counsel", "Domestic: Selected Facility\nA lasting wonder: Selected Facility"), text.Read(false, "Selected Facility", true));
            Equal(new ProductionAdviceText("Military counsel", "Military: Renamed %STRING0\nConsider Renamed %STRING0"), text.Read(true, "Renamed %STRING0", false));
            string longName = new('a', 300);
            Equal(new ProductionAdviceText("Domestic counsel", $"Domestic: {longName}\nConsider {longName}"), text.Read(false, longName, false));
        }
        Equal(false, reader.IsOpen);
        input.Files["scenario/ADVICE.TXT"] = "@MILITARY\nOnly heading\n";
        Equal(new ProductionAdviceText(null, "Only heading"), texts[0].Read(true, "missing", false));
        input.Files.Clear(); Equal(null, texts[0].Read(true, "missing", false));
    }

    private static void ProductionAdviceTextAdmission()
    {
        void Reject(Action<JsonObject> change)
        {
            var document = ProductionAdviceDocument(); change(document);
            ContentError("invalid-content", () => NativeAdvice(document));
        }
        Reject(t => t["productionAdvice"]!["recommendations"]!.AsArray().Add(JsonNode.Parse("""{"productionName":"CITY GUARD","message":"guard"}""")));
        Reject(t => t["productionAdvice"]!["defaultMessage"] = "missing");
        Reject(t => t["messages"]!.AsArray().RemoveAt(0));
        Reject(t => t["messages"]!.AsArray().Add(t["messages"]![0]!.DeepClone()));
        Reject(t => t["messages"]![0]!["parameters"]!["name"] = "integer");
        Reject(t => t["messages"]![0]!["parameters"]!.AsObject().Remove("name"));
        Reject(t => t["messages"]![0]!["body"]![0]!["parameter"] = "name");
        Reject(t => t["messages"]![0]!["choices"]!.AsArray().Add((JsonNode)new JsonObject()));
        Reject(t => t["messages"]![0]!["inputs"] = new JsonArray(new JsonObject()));
        Reject(t => t["messages"]![0]!["defaults"] = new JsonObject { ["choice"] = 0 });
        var document = ProductionAdviceDocument();
        document["messages"]![2]!["title"] = new JsonArray(new JsonObject { ["parameter"] = "name" });
        document["messages"]![2]!["defaults"] = new JsonObject { ["choice"] = null };
        Equal("City Guard", NativeAdvice(document).Read(true, "City Guard", false).Title);
        var pack = new PackInput();
        foreach (string kind in ContentPacks.LocalizedComponents) pack.Document(kind, "fr", kind + ".fr.json", "locale fixture");
        document["locale"] = "fr";
        document["messages"]![0]!["title"] = new JsonArray(new JsonObject { ["text"] = "Conseil" });
        pack.Manifest["files"]!["text"]!["fr"] = pack.Source("text.fr.json", document.ToJsonString());
        var selected = new NativeProductionAdviceText(ContentPacks.Resolve(pack.Mount(), requestedLocale: "fr"));
        Equal("fr", selected.Locale); Equal("Conseil", selected.Read(true, "unknown", false).Title);
    }

    private static void SessionProductionAdviceText()
    {
        int loads = 0;
        using var f = new PlaySessionFixture([], adviceContent: () => { ++loads; return NativeAdvice(); });
        BeginOrders(f); ProductionRules(f, BuildingIds.Barracks); f.F.Data.Stacks.Relocate(0, new(12, 8), false);
        var advice = f.Run(CityRequest(f, SinglePlayerSession.ProductionAdvice)); Equal(CommandStatus.Completed, advice.Status);
        Equal(1, advice.Committed.Count(e => e.Name == "city.production.advice")); Equal(1, loads);
        Sequence(new[] { "Military counsel\nMilitary: City Guard\nDefend with City Guard", "Domestic counsel\nDomestic: Selected Facility\nBuild Selected Facility" }, f.Player.ObserveNotices()!.Items.Select(n => n.Text));
        Equal(0, f.Other.ObserveNotices()!.Items.Count);
        Equal(advice, RequiredResult(f.Player, advice.Correlation.Command));
        _ = f.Player.ObserveNotices(); Equal(1, loads);
        f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Identity = new("guard", "Renamed %STRING0") };
        f.World.Globals.GameOptions.Advice = true;
        var menu = f.Run(CityRequest(f, SinglePlayerSession.ChooseProduction)); Equal(CommandStatus.AwaitingInteraction, menu.Status);
        Equal(2, loads); Equal(1, menu.Committed.Count(e => e.Name == "city.production.advice"));
        Equal("Military counsel\nMilitary: Renamed %STRING0\nConsider Renamed %STRING0", f.Player.ObserveNotices()!.Items[2].Text);
        Equal(menu, RequiredResult(f.Player, menu.Correlation.Command)); Equal(2, loads);
        Equal(true, f.Player.Cancel(menu.Correlation.Command).Accepted); Equal(CommandStatus.Cancelled, f.Drive(menu.Correlation.Command).Status);
        Equal(2, loads); Equal(4, f.Player.ObserveNotices()!.Items.Count); f.Done();
    }
    private static void SessionProductionAdviceFailure()
    {
        int loads = 0;
        using var f = new PlaySessionFixture([], adviceContent: () =>
        {
            ++loads;
            var text = ProductionAdviceDocument(); text["productionAdvice"]!["defaultMessage"] = "missing";
            return NativeAdvice(text);
        });
        BeginOrders(f); ProductionRules(f, BuildingIds.Barracks); f.F.Data.Stacks.Relocate(0, new(12, 8), false);
        var failed = f.Run(CityRequest(f, SinglePlayerSession.ProductionAdvice));
        Equal(CommandStatus.Failed, failed.Status); Equal(1, loads);
        Equal(1, failed.Committed.Count(e => e.Name == "city.production.advice"));
        Equal(0, f.Player.ObserveNotices()!.Items.Count);
        Equal(failed, RequiredResult(f.Player, failed.Correlation.Command)); Equal(1, loads); f.Done();
    }

    public static void WithNativeAdviceOwner(Action<SinglePlayerGame, SessionRuntime> run) =>
        WithScenarioRuleIntegration((game, runtime, client, city) => run(game, runtime), productionAdvice: true);

    private static void NativeOwnerProductionAdviceText() => WithScenarioRuleIntegration((game, runtime, client, city) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        int before = game.Player.ObserveNotices()!.Items.Count;
        var result = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.ProductionAdvice,
            new([new("city", new CommandValue.City(city))])));
        Equal(CommandStatus.Completed, result.Status);
        Equal(1, result.Committed.Count(e => e.Name == "city.production.advice"));
        var text = NativeAdvice(); List<string> expected = [];
        foreach (var (key, military) in new[] { ("unit", true), ("building", false) })
        {
            int item = (int)((CommandValue.Integer)result.Result.Single(v => v.Name == key).Value).Value;
            if (item == 999) continue;
            var rules = runtime.Process.Rules.Definitions;
            string name = RuleText.Display(item >= 0 ? rules.Units[item].Identity.Name : rules.Improvements[-item].Identity.Name);
            var message = text.Read(military, name, item < -BuildingIds.Capitalization);
            expected.Add(message.Title + "\n" + message.Body);
        }
        Equal(true, expected.Count > 0);
        Sequence(expected, game.Player.ObserveNotices()!.Items.Skip(before).Select(n => n.Text));
        var notices = game.Player.ObserveNotices()!.Items.Select(n => n.Text).ToArray();
        var state = NativeWorldCodec.Encode(runtime.World, runtime.Process);
        var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
        for (int i = 0; i < 3; ++i) { _ = game.Player.ObserveSinglePlayer(); _ = game.Player.ObserveNotices(); }
        BytesEqual(state, NativeWorldCodec.Encode(runtime.World, runtime.Process));
        Equal(random, runtime.GameplayRandom.Capture()); Equal(cosmetic, runtime.PresentationRandom.Capture());
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
        {
            SameNativeReplayWorld(runtime, target);
            Sequence(notices, restored.Game.Player.ObserveNotices()!.Items.Select(n => n.Text));
        });
        WithReplayedNativeScenario(recording.Capture(), (replayed, target) =>
        {
            SameNativeReplayWorld(runtime, target);
            Sequence(notices, replayed.Player.ObserveNotices()!.Items.Select(n => n.Text));
        });
    }, productionAdvice: true);

}
