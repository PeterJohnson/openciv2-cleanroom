using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static readonly (CityNoticeTextKind Kind, string Id, string[] Parameters)[] CityNoticeMessages =
    [
        (CityNoticeTextKind.FamineSupport, "famine-support", ["city", "detail"]),
        (CityNoticeTextKind.FaminePopulation, "famine-population", ["city"]),
        (CityNoticeTextKind.FamineRoute, "famine-route", ["city", "detail"]),
        (CityNoticeTextKind.GrowthHalted, "growth-halted", ["city", "item"]),
        (CityNoticeTextKind.FoodShortage, "food-shortage", ["city"]),
        (CityNoticeTextKind.ProductionUpgraded, "production-upgraded", ["city", "previous", "item"]),
        (CityNoticeTextKind.UnitBuilt, "unit-built", ["city", "item"]),
        (CityNoticeTextKind.InvalidBuild, "invalid-build", ["city", "item"]),
        (CityNoticeTextKind.BadSpace, "bad-space", ["city", "item"]),
        (CityNoticeTextKind.Manhattan, "manhattan", ["item"]),
        (CityNoticeTextKind.ImprovementBuilt, "improvement-built", ["city", "item"]),
        (CityNoticeTextKind.WonderBuilt, "wonder-built", ["city", "item", "adjective"]),
        (CityNoticeTextKind.AlmostWonder, "almost-wonder", ["item", "adjective"]),
        (CityNoticeTextKind.CapitalMoved, "capital-moved", ["city", "adjective"]),
        (CityNoticeTextKind.Astronauts, "astronauts", []),
        (CityNoticeTextKind.SupportShortage, "support-shortage", ["city", "item"]),
        (CityNoticeTextKind.Disorder, "disorder", ["city"]),
        (CityNoticeTextKind.Restored, "restored", ["city"]),
        (CityNoticeTextKind.Revolt, "revolt", ["city", "government"]),
        (CityNoticeTextKind.Celebration, "celebration", ["city"]),
        (CityNoticeTextKind.CelebrationEnded, "celebration-ended", ["city"]),
        (CityNoticeTextKind.Pollution, "pollution", ["city"]),
        (CityNoticeTextKind.Meltdown, "meltdown", ["city"]),
        (CityNoticeTextKind.InHock, "in-hock", ["city", "item", "gold"]),
        (CityNoticeTextKind.WorkerOverflow, "worker-overflow", ["city"]),
        (CityNoticeTextKind.NoFurtherParts, "no-further-parts", ["item"]),
        (CityNoticeTextKind.Launched, "launched", ["plural", "arrival"]),
    ];
    private static void AddNativeCityNoticeMessages(JsonObject document)
    {
        foreach (var (_, id, names) in CityNoticeMessages)
        {
            var parameters = new JsonObject();
            var body = new JsonArray(new JsonObject { ["text"] = "City authored " + id + " café %STRING0 ^" });
            foreach (string name in names)
            {
                parameters[name] = "text";
                body.Add((JsonNode)new JsonObject { ["text"] = " | " + name + "=" });
                body.Add((JsonNode)new JsonObject { ["parameter"] = name });
            }
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            { ["id"] = "city-notice." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void NativeCityNoticeCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var pack = NativeThronePack(NativeThroneDocument(), locale);
            var values = new CityNoticeTextValues("Town %STRING0", "Library", "Old unit", "Partner", "Assembly", "-7", "Civic", "Citizens", -4000);
            var expected = new Dictionary<string, string>
            {
                ["city"] = "Town %STRING0",
                ["item"] = "Library",
                ["previous"] = "Old unit",
                ["detail"] = "Partner",
                ["government"] = "Assembly",
                ["gold"] = "-7",
                ["adjective"] = "Civic",
                ["plural"] = "Citizens",
                ["arrival"] = "4000 Native before %STRING0"
            };
            foreach (var (kind, id, names) in CityNoticeMessages)
                Equal("City authored " + id + " café %STRING0 ^" + string.Concat(names.Select(n => " | " + n + "=" + expected[n])),
                    NativeCityNoticeText.Read(pack, kind, values));
            Equal("City authored launched café %STRING0 ^ | plural=Citizens | arrival=Native november %STRING0 1",
                NativeCityNoticeText.Read(pack, CityNoticeTextKind.Launched, values with { ArrivalYear = -13, Monthly = true }));
        }
    }
    private static void NativeCityNoticeAdmission()
    {
        void Reject(Action<JsonObject, JsonObject> change)
        {
            var document = NativeThroneDocument();
            var message = document["messages"]!.AsArray().Single(n => (string?)n!["id"] == "city-notice.astronauts")!.AsObject();
            change(document, message);
            ContentError("invalid-content", () => NativeCityNoticeText.Read(NativeThronePack(document), CityNoticeTextKind.Astronauts, new()));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m));
        Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["city"] = "text");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "execute" }));
        Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeCityNoticeText.MaximumCharacters + 1) }));
        var pack = NativeThronePack(NativeThroneDocument());
        Throws<InvalidDataException>(() => NativeCityNoticeText.Read(pack, CityNoticeTextKind.Launched, new(Plural: "Citizens")));
        Throws<InvalidDataException>(() => NativeCityNoticeText.Read(pack, CityNoticeTextKind.FamineSupport, new(City: "Town")));
    }
    private static void NativeCityNoticePrivateCallers()
    {
        using var s = new CityPresentationSession([]);
        var pack = NativeThronePack(NativeThroneDocument());
        s.CityText = (kind, values) => NativeCityNoticeText.Read(pack, kind, values);
        s.World.Entities.Cities.Storage[2].Name = "Owner town";
        s.F.Data.Rules.Units[4] = s.F.Data.Rules.Units[4] with { Identity = new("unit", "Pioneers") };
        s.Start(() => new TestContinuation((_, _) =>
        {
            s.Presentation.FoodShortage(new(2));
            s.Presentation.MoodNotice(new(new(2), 1, CityMoodNoticeKind.Disorder, Government.Monarchy));
            s.Presentation.InHock(new(new(2), 1, BuildingIds.Temple, "Temple", 37));
            // The retained completion must use its supplied city name, not the reused slot.
            s.World.Entities.Cities.Storage[0].Owner = new(2);
            s.World.Entities.Cities.Storage[0].Name = "Replacement";
            s.Presentation.Built(new UnitCompletionNotice(new(new(0), new(1)), 1, "Gone town", new(4)));
            s.World.Multiplayer.Saved.AutoplayActive = true;
            s.CityText = (_, _) => throw new InvalidOperationException("Suppressed notice must not read native text");
            s.Presentation.FoodShortage(new(2));
            s.World.Multiplayer.Saved.AutoplayActive = false;
            s.CityText = (kind, values) => NativeCityNoticeText.Read(pack, kind, values);
            s.Presentation.Launched(new(2, "Foreign people", -4000));
            return new();
        }));
        Equal(CommandStatus.Completed, s.Result.Status);
        var notices = s.Notices(s.Owner);
        Equal(5, notices.Length);
        Equal("City authored food-shortage café %STRING0 ^ | city=Owner town", notices[0]);
        Equal("City authored disorder café %STRING0 ^ | city=Owner town", notices[1]);
        Equal("City authored in-hock café %STRING0 ^ | city=Owner town | item=Temple | gold=37", notices[2]);
        Equal("City authored unit-built café %STRING0 ^ | city=Gone town | item=Pioneers", notices[3]);
        Equal("City authored launched café %STRING0 ^ | plural=Foreign people | arrival=4000 Native before %STRING0", notices[4]);
        Equal(0, s.Notices(s.Other).Length); Equal(0, s.Notices(s.Initiator).Length);
    }

    // C05/C08: actual city upkeep keeps its applied loss/credit when the selected
    // native message is absent. It must not substitute stock prose or undo the sale.
    private static void NativeCityNoticeMaintenance()
    {
        foreach (bool missing in new[] { false, true })
        {
            using var s = new CityPresentationSession([0]);
            var document = NativeThroneDocument();
            if (missing)
                document["messages"]!.AsArray().Remove(document["messages"]!.AsArray()
                    .Single(n => (string?)n!["id"] == "city-notice.in-hock"));
            var pack = NativeThronePack(document);
            s.CityText = (kind, values) => NativeCityNoticeText.Read(pack, kind, values);
            s.World.Entities.Cities.Storage[2].Size = 1;
            s.World.Entities.Cities.Storage[2].FoodBox = -1;
            BuildingQueries.SetBuilding(s.World, new(0), BuildingIds.Temple, true);
            s.F.Data.Rules.Improvements[BuildingIds.Temple] = new()
            { Identity = new("temple", "Garden Hall"), CostRows = 2, Upkeep = 255 };
            s.World.Civilizations[1].Gold = 0;
            s.Start();
            Equal(missing ? CommandStatus.Failed : CommandStatus.Completed, s.Result.Status);
            if (missing) Equal("city_maintenance_presentation_failed", s.Result.Code);
            Equal(false, s.World.Entities.Cities.Storage[2].Token.Occupied);
            Equal(false, BuildingQueries.HasBuilding(s.World, new(0), BuildingIds.Temple));
            Equal(20, s.World.Civilizations[1].Gold);
            var notices = s.Notices(s.Owner);
            Equal(true, notices.Any(n => n.StartsWith("City authored famine-population", StringComparison.Ordinal)));
            Equal(!missing, notices.Any(n => n == "City authored in-hock café %STRING0 ^ | city=City 0 | item=Garden Hall | gold=20"));
            Equal(false, notices.Any(n => n.Contains("Unable to pay upkeep", StringComparison.Ordinal)));
            Equal(0, s.Notices(s.Other).Length);
            Equal(0, s.Completed.Single().Slot.Value);
            s.Done();
        }
    }

    public static void WithNativeCityNoticeOwner(Action<SinglePlayerGame, SessionRuntime> run)
    {
        using var fixture = new LoadedOwnerFixture();
        ConfigureScenarioRuleCapture(fixture);
        var saved = ClassicFiles.DecodeStoredSave(fixture.Bytes);
        fixture.Bytes = ClassicFiles.EncodeStoredSave(saved with
        {
            Cities = new(saved.Cities.Select((city, index) => index == 0
                ? city with { Production = -BuildingIds.Temple, ShieldBox = 100 } : city))
        });
        var input = fixture.Source.Entry.Input;
        fixture.Source.Entry.Input = input with
        {
            Definitions = input.Definitions with
            {
                Improvements = new(input.Definitions.Improvements.Select((rule, index) => index == BuildingIds.Temple
                    ? rule with { Identity = new("temple", "Garden Hall"), Prerequisite = AdvanceReference.None, CostRows = 1 } : rule))
            }
        };
        using var game = StartNativeOwner(fixture, NativeOwnerSelection(fixture, [], configure: pack =>
            pack.Manifest["files"]!["council"]!["en"] = pack.Source("council.en.json", new CouncilInput().Document.ToJsonString())));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        run(game, fixture.Candidate!);
    }

    private static void NativeCityNoticeOwnerRestore() => WithNativeCityNoticeOwner((game, runtime) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        RunScenarioRuleAiRound(game, runtime);
        Check(game, runtime);
        WithRestoredNativeOwnerState(saved, (restored, target) =>
        {
            RunScenarioRuleAiRound(restored.Game, target);
            Check(restored.Game, target);
            SameNativeReplayWorld(runtime, target);
        });
        WithReplayedNativeScenario(recording.Capture(), (replayed, target) =>
        {
            Check(replayed, target);
            SameNativeReplayWorld(runtime, target);
        });
        void Check(SinglePlayerGame owner, SessionRuntime state)
        {
            Equal(true, BuildingQueries.HasBuilding(state.World, new(0), BuildingIds.Temple));
            Equal(1, owner.Player.ObserveNotices()!.Items.Count(n => n.Text ==
                "City authored improvement-built café %STRING0 ^ | city=" + state.World.Entities.Cities.Storage[0].Name + " | item=Garden Hall"));
        }
    });
}
