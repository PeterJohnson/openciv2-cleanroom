using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static readonly (TurnNoticeTextKind Kind, string Id, string[] Parameters)[] TurnNoticeMessages =
    [
        (TurnNoticeTextKind.WarEnded, "war-ended", ["first", "second"]),
        (TurnNoticeTextKind.FearWarming, "fear-warming", []),
        (TurnNoticeTextKind.GlobalWarming, "global-warming", []),
        (TurnNoticeTextKind.Uprising, "uprising", ["city", "x", "y"]),
        (TurnNoticeTextKind.LargeUprising, "large-uprising", ["city", "x", "y"]),
        (TurnNoticeTextKind.Gunpowder, "gunpowder-uprising", ["city", "x", "y"]),
        (TurnNoticeTextKind.Industrial, "industrial-uprising", ["city", "x", "y"]),
        (TurnNoticeTextKind.Modern, "modern-uprising", ["city", "x", "y"]),
        (TurnNoticeTextKind.Fanatic, "fanatic-uprising", ["city", "x", "y"]),
        (TurnNoticeTextKind.BorderTerms, "border-terms", ["plural", "city"]),
        (TurnNoticeTextKind.BorderNearCity, "border-near-city", ["plural", "city"]),
        (TurnNoticeTextKind.BorderAdmireCity, "border-admire-city", ["plural", "city"]),
        (TurnNoticeTextKind.WithdrawnOne, "withdrawn-one", ["adjective", "count"]),
        (TurnNoticeTextKind.WithdrawnMany, "withdrawn-many", ["adjective", "count"]),
        (TurnNoticeTextKind.SenateScandal, "senate-scandal", ["adjective"]),
        (TurnNoticeTextKind.BorderViolation, "border-violation", ["adjective", "plural"]),
        (TurnNoticeTextKind.CasualtyOne, "casualty-one", ["count"]),
        (TurnNoticeTextKind.CasualtyMany, "casualty-many", ["count"]),
    ];
    private static void AddNativeTurnNoticeMessages(JsonObject document)
    {
        foreach (var (_, id, names) in TurnNoticeMessages)
        {
            var parameters = new JsonObject();
            var body = new JsonArray(new JsonObject { ["text"] = "Turn authored " + id + " café %STRING0 ^" });
            foreach (string name in names)
            {
                parameters[name] = "text";
                body.Add((JsonNode)new JsonObject { ["text"] = " | " + name + "=" });
                body.Add((JsonNode)new JsonObject { ["parameter"] = name });
            }
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            { ["id"] = "turn-notice." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static ResolvedPack TurnNoticePack(string? missing = null)
    {
        var document = NativeThroneDocument();
        if (missing is not null)
            document["messages"]!.AsArray().Remove(document["messages"]!.AsArray()
                .Single(n => (string?)n!["id"] == "turn-notice." + missing));
        return NativeThronePack(document);
    }
    private static void NativeTurnNoticeCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var pack = NativeThronePack(NativeThroneDocument(), locale);
            var values = new TurnNoticeTextValues("First %STRING0", "Second", "Town", "Civic", "Citizens", "-7", "-3", "10");
            var expected = new Dictionary<string, string>
            {
                ["first"] = "First %STRING0",
                ["second"] = "Second",
                ["city"] = "Town",
                ["adjective"] = "Civic",
                ["plural"] = "Citizens",
                ["count"] = "-7",
                ["x"] = "-3",
                ["y"] = "10"
            };
            foreach (var (kind, id, names) in TurnNoticeMessages)
                Equal("Turn authored " + id + " café %STRING0 ^" + string.Concat(names.Select(n => " | " + n + "=" + expected[n])),
                    NativeTurnNoticeText.Read(pack, kind, values));
        }
    }
    private static void NativeTurnNoticeAdmission()
    {
        void Reject(Action<JsonObject, JsonObject> change)
        {
            var document = NativeThroneDocument();
            var message = document["messages"]!.AsArray().Single(n => (string?)n!["id"] == "turn-notice.global-warming")!.AsObject();
            change(document, message);
            ContentError("invalid-content", () => NativeTurnNoticeText.Read(NativeThronePack(document), TurnNoticeTextKind.GlobalWarming, new()));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m));
        Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["city"] = "text");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeTurnNoticeText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => NativeTurnNoticeText.Read(TurnNoticePack(), TurnNoticeTextKind.WarEnded, new(First: "Only one")));
    }
    // W05: actual terrain changes survive missing native text; autoplay skips lookup.
    private static void NativeTurnNoticeWarming()
    {
        foreach (int variant in new[] { 0, 1, 2, 3 })
        {
            using var s = new TurnPresentationSession(); var w = s.Data.World;
            var f = new ReviewFixture(data: s.Data);
            var pack = TurnNoticePack(variant >= 2 ? "global-warming" : null);
            s.TurnText = (kind, values) => NativeTurnNoticeText.Read(pack, kind, values);
            w.Globals.PollutedTiles = 20; w.Globals.WarmingCounter = (sbyte)(variant == 0 ? 11 : 16);
            w.Multiplayer.Saved.AutoplayActive = variant == 3;
            var point = new MapPoint(8, 8); w.Map.TileAt(point).Terrain = Terrain.Grassland;
            var warming = new GlobalWarming(w, s.Presentation.Notice, s.Presentation.Redraw);
            int failures = -1;
            s.Run(f.Aid.Random, () => new TestContinuation((_, _) =>
            {
                failures = warming.Update().Count;
                return new(failures == 0 ? CommandStatus.Completed : CommandStatus.Failed);
            }));
            Equal(variant == 2 ? 1 : 0, failures);
            Equal(variant == 0 ? Terrain.Grassland : Terrain.Plains, w.Map.TileAt(point).Terrain);
            Equal((sbyte)(variant == 0 ? 12 : 0), w.Globals.WarmingCounter);
            Equal((sbyte)(variant == 0 ? 0 : 1), w.Globals.GlobalWarmings);
            var notices = TurnPresentationSession.Notices(s.Viewer);
            Equal(variant >= 2 ? 0 : 1, notices.Length);
            if (notices.Length != 0) Equal("Turn authored " + (variant == 0 ? "fear-warming" : "global-warming") + " café %STRING0 ^", notices[0]);
            Equal(0, TurnPresentationSession.Notices(s.Owner).Length);
            f.Aid.Random.RequireChoicesConsumed();
        }
    }
    // A08: native text failure follows the actual withdrawal and does not restore an intruder.
    private static void NativeTurnNoticeWithdrawal()
    {
        foreach (bool missing in new[] { false, true })
        {
            using var s = new TurnPresentationSession();
            var pack = TurnNoticePack(missing ? "withdrawn-one" : null);
            s.TurnText = (kind, values) => NativeTurnNoticeText.Read(pack, kind, values);
            var f = new ReviewFixture(data: s.Data, presentation: s.Presentation); f.Intruder(true);
            f.World.Names[2].Adjective = "River"; f.Data.AddCity(1, 1, new(20, 8));
            CustomCivilizationNames(f.World, s.Data.Process.Rules, 2);
            s.Run(f.Aid.Random, () => new TestContinuation((_, _) =>
            {
                using var operation = f.Begin(); Equal(true, operation.Resume() is RelationReviewDecision.Border);
                operation.Resume(0); Equal(true, operation.Completed); return new();
            }));
            Equal(missing ? CommandStatus.Failed : CommandStatus.Completed, s.Result.Status);
            Equal(new MapPoint(20, 8), f.Data.Unit(0).Position); Equal(false, f.Data.Unit(0).Flags.BorderIntruder);
            var notices = TurnPresentationSession.Notices(s.Owner);
            Equal(missing ? 0 : 1, notices.Length);
            if (!missing) Equal("Turn authored withdrawn-one café %STRING0 ^ | adjective=River | count=1", notices.Single());
            Equal(0, TurnPresentationSession.Notices(s.Viewer).Length); f.Aid.Random.RequireChoicesConsumed();
        }
    }
    // W06: actual spawning respects disclosure before selecting an authored message.
    private static void NativeTurnNoticeUprising()
    {
        foreach (bool revealed in new[] { false, true })
        {
            using var s = new TurnPresentationSession(); var pack = TurnNoticePack();
            s.TurnText = (kind, values) => revealed ? NativeTurnNoticeText.Read(pack, kind, values)
                : throw new InvalidOperationException("Hidden uprising cannot read its message");
            var f = new SpawnFixture(UprisingChoices(count: 2), data: s.Data, presentation: s.Presentation); f.City();
            f.World.Entities.Cities.Storage[0].Name = "Cedar Haven";
            if (!revealed) f.World.Map.TileAt(new(20, 10)).RevealedTo = default;
            s.Run(f.Random, () => new TestContinuation((_, _) =>
            {
                using var operation = f.Begin(); f.Complete(operation); Equal(0, operation.PresentationFailures.Count); return new();
            }));
            Equal(3, f.Types().Length);
            Equal(CommandStatus.Completed, s.Result.Status);
            var notices = TurnPresentationSession.Notices(s.Owner); Equal(revealed ? 1 : 0, notices.Length);
            if (revealed) Equal("Turn authored uprising café %STRING0 ^ | city=Cedar Haven | x=20 | y=10", notices.Single());
            Equal(0, TurnPresentationSession.Notices(s.Viewer).Length);
        }
    }
    private static void NativeTurnNoticeRecipients()
    {
        TurnPresentationWarEnded(true);
        using var s = new TurnPresentationSession(); var f = new ReviewFixture(data: s.Data);
        var pack = TurnNoticePack();
        s.TurnText = (kind, values) => NativeTurnNoticeText.Read(pack, kind, values);
        s.Run(f.Aid.Random, () => new TestContinuation((_, _) =>
        {
            s.Presentation.Casualties(new(1, 1, new([])));
            s.Presentation.Casualties(new(1, 3, new([])));
            return new();
        }));
        Equal(CommandStatus.Completed, s.Result.Status);
        Sequence(new[] { "Turn authored casualty-one café %STRING0 ^ | count=1", "Turn authored casualty-many café %STRING0 ^ | count=3" },
            TurnPresentationSession.Notices(s.Owner));
        Equal(0, TurnPresentationSession.Notices(s.Viewer).Length);
        f.Aid.Random.RequireChoicesConsumed();
    }
    public static void WithNativeTurnNoticeOwner(Action<SinglePlayerGame, SessionRuntime> run) => WithNativeCityNoticeOwner((game, runtime) =>
    {
        runtime.World.Globals.PollutedTiles = 20;
        runtime.World.Globals.WarmingCounter = 16;
        runtime.World.Globals.WarmingPollution = 0;
        runtime.World.Globals.GlobalWarmings = 0;
        run(game, runtime);
    });
    private static void NativeTurnNoticeOwnerRestore() => WithNativeTurnNoticeOwner((game, runtime) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        RunScenarioRuleAiRound(game, runtime); Check(game, runtime);
        WithRestoredNativeOwnerState(saved, (restored, target) =>
        {
            RunScenarioRuleAiRound(restored.Game, target); Check(restored.Game, target);
            SameNativeReplayWorld(runtime, target);
        });
        WithReplayedNativeScenario(recording.Capture(), (replayed, target) =>
        { Check(replayed, target); SameNativeReplayWorld(runtime, target); });
        void Check(SinglePlayerGame owner, SessionRuntime state)
        {
            Equal((sbyte)1, state.World.Globals.GlobalWarmings);
            Equal((sbyte)0, state.World.Globals.WarmingCounter);
            Equal(1, owner.Player.ObserveNotices()!.Items.Count(n => n.Text == "Turn authored global-warming café %STRING0 ^"));
        }
    });
}
