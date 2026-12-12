using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static string BundledOwnerAudit(NativeScenarioOwnerState saved)
    {
        string result = "";
        WithRestoredNativeOwnerState(saved, (_, runtime) => result = BundledAudit(runtime));
        return result;
    }
    public static string BundledOwnerAudit(NativeHotseatOwnerState saved)
    {
        using var fixture = new HotseatNativeRestoreFixture();
        _ = fixture.Restore(saved, playWave: _ => { }, playMusic: _ => { });
        return BundledAudit(fixture.Runtime);
    }
    private static string BundledAudit(SessionRuntime runtime) => string.Join("/", new[]
    {
        ContentIdentity.Sha256(NativeWorldCodec.Encode(runtime.World, runtime.Process)),
        ContentIdentity.Sha256(RandomCheckpointCodec.Encode(runtime.GameplayRandom.Capture())),
        ContentIdentity.Sha256(RandomCheckpointCodec.Encode(runtime.PresentationRandom.Capture()))
    });

    // Native content §§6–7, F03/F05, C01 and N04: production pack, no fixture text overlay.
    private static void BundledContentAdmission()
    {
        var archive = ClassicContent.Builtin;
        var pack = ContentArchiveCodec.Decode(ContentArchiveCodec.Encode(archive)).Load();
        ClassicContent.Validate(pack);
        Equal("generated.classic", pack.Scenarios.Single().Id);
        Equal(ScenarioRuleSource.Package, pack.Scenarios.Single().RuleSource);
        Equal(0, pack.Scenarios.Single().Scripts.Count);
        var rules = NativeRules.Load(pack).Input.Definitions;
        var encyclopedia = NativeEncyclopediaContent.Load(pack, rules);
        Equal("Settlers", encyclopedia.Find(EncyclopediaKind.Unit, 0)!.Name);
        Equal(true, encyclopedia.Find(EncyclopediaKind.Unit, 0)!.Topic.Body!.Contains("city", StringComparison.OrdinalIgnoreCase));
        Equal(20, encyclopedia.Entries.Count(e => e.Topic.Kind == EncyclopediaKind.Concept));
        Equal(102, NativeCouncilContent.Load(pack).Dialogues.Count);
        Equal("2000 AD", NativeCalendarText.Format(pack, 2000, false));
        var briefing = new ScenarioBriefingContent(pack, ClassicContent.ScenarioId).Render("Authored world", 10, "4000 BC", "2000 AD");
        Equal("Scenario: Authored world", briefing.Title);
        Equal("Research cost: 10/10.\nStart date: 4000 BC\nEnd date: 2000 AD", briefing.Body);
        Equal("Construction enables fortress construction.", new NativeResearchInformationText(pack).Read(ResearchInformationKind.Fortress, new(Name: "Construction")));
        Equal("City name", new NativeUnitActionText(pack).Read(UnitActionTextKind.CityName, new()));
        foreach (var stock in ClassicRulesContent.Builtin.Sources)
            BytesEqual(stock.Bytes.ToArray(), archive.Packs.Single().Files.Single(f => f.Path == stock.Receipt.Path).Source.Bytes.ToArray());
    }

    private static ResolvedPack EditedBundledText(Action<JsonObject> edit)
    {
        var archived = ClassicContent.Builtin.Packs.Single();
        var input = new PackInput(); input.Files.Clear();
        var manifest = JsonNode.Parse(archived.Manifest.Bytes.ToArray())!.AsObject();
        input.Manifest.Clear();
        foreach (var field in manifest) input.Manifest.Add(field.Key, field.Value?.DeepClone());
        foreach (var file in archived.Files) input.Source(file.Path, file.Source.Bytes.ToArray());
        var text = JsonNode.Parse(input.Files["text.en.json"])!.AsObject(); edit(text);
        input.Manifest["files"]!["text"]!["en"] = input.Source("text.en.json", text.ToJsonString());
        return ContentPacks.Resolve(input.Mount());
    }

    private static void BundledContentRejectsIncomplete()
    {
        foreach (string field in new[] { "default", "length", "kind" })
        {
            var invalidForm = EditedBundledText(text =>
            {
                var message = text["messages"]!.AsArray().Single(m => (string?)m!["id"] == "hotseat.join-name")!;
                if (field == "default") { message["defaults"]!["choice"] = "unknown"; }
                else if (field == "length") { message["inputs"]![0]!["maxLength"] = 24; }
                else { message["inputs"]![0]!["kind"] = "checkbox"; }
            });
            Throws<ContentException>(() => ClassicContent.Validate(invalidForm));
        }
        var missingHelp = EditedBundledText(text => text["helpTopics"]!.AsArray().RemoveAt(0));
        Throws<ContentException>(() => ClassicContent.Validate(missingHelp));
        var missing = EditedBundledText(text =>
        {
            var messages = text["messages"]!.AsArray();
            messages.Remove(messages.Single(m => (string?)m!["id"] == "movement.capture-capture"));
        });
        Throws<ContentException>(() => ClassicContent.Validate(missing));
        var bad = EditedBundledText(text =>
        {
            var message = text["messages"]!.AsArray().Single(m => (string?)m!["id"] == "research-information.fortress")!;
            message["body"] = new JsonArray(new JsonObject { ["parameter"] = "unavailable" });
        });
        Throws<ContentException>(() => ClassicContent.Validate(bad));
    }

    public static void WithBundledGeneratedOwner(Action<SinglePlayerGame, SessionRuntime> run, string? home = null)
    {
        using var fixture = new GeneratedOwnerFixture();
        fixture.Services = fixture.Services with
        {
            NativeContent = new(ClassicContent.Builtin, ClassicContent.ScenarioId, _ => { }, _ => { }),
            HomeDirectory = home ?? "bundled-content",
            Setup = fixture.Services.Setup with { LoadContent = () => throw new InvalidOperationException("Bundled generation read original content") }
        };
        using var game = fixture.Start()!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        run(game, fixture.Loaded!);
    }

    private static void BundledContentGenerated() => WithBundledGeneratedOwner((game, runtime) =>
    {
        Equal(true, game.CanCaptureUnscriptedNativeScenarioOwner);
        var before = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        Equal(false, before.RequiresTaskState);
        using var recording = BeginFixtureNativeReplay(game);
        Equal(CommandStatus.Completed, FoundNativeCity(game).Status);
        Equal("Rome", game.Player.OwnCities().Records.Single().Name);
        Equal(0, runtime.Process.Rules.Labels.Entries.Count);
        Equal(20, game.PrepareEncyclopedia()!.NativeCatalog!.Entries.Count(e => e.Topic.Kind == EncyclopediaKind.Concept));
        WithRestoredNativeOwnerState(before, (restored, target) =>
        {
            Equal(CommandStatus.Completed, FoundNativeCity(restored.Game).Status);
            SameNativeReplayWorld(runtime, target);
        });
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
    });

    private static void BundledContentHotseat()
    {
        using var fixture = new HotseatOwnerFixture();
        fixture.Services = fixture.Services with
        {
            NativeContent = new(ClassicContent.Builtin, ClassicContent.ScenarioId, _ => { }, _ => { }),
            HomeDirectory = "bundled-content",
            Setup = fixture.Services.Setup with { LoadContent = () => throw new InvalidOperationException("Bundled hotseat read original content") }
        };
        var game = fixture.Start()!; PumpHotseatOwner(game, () => game.CanSave);
        var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
        using var target = new HotseatNativeRestoreFixture();
        var restored = target.Restore(saved, playWave: _ => { }, playMusic: _ => { });
        Equal(null, restored.Player);
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        SameHotseatOwners(fixture.Runtime, target.Runtime);
    }
}
