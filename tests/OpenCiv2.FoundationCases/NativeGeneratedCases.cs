using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static NativeScenarioSelection NativeGeneratedStartup(bool packageRules = true)
    {
        var pack = new PackInput(); var rules = new RulesInput();
        pack.Manifest["scenarios"] = JsonNode.Parse("""[{"id":"generated.authored","world":null,"ruleSource":"package"}]""");
        rules.Rules["units"]![0]!["role"] = "settle";
        rules.Rules["units"]![0]!["name"] = "Native settlers";
        rules.Rules["units"]![33]!["domain"] = "sea";
        rules.Rules["units"]![UnitTypeIds.Armor]!["prerequisite"] = new JsonObject { ["advance"] = "advances.authored." + AdvanceIds.MobileWarfare };
        for (int i = 0; i < 21; ++i) rules.Rules["tribes"]![i]!["preferredColor"] = i % 7 + 1;
        PackageRules(pack, rules);
        if (!packageRules) pack.Manifest["scenarios"]![0]!["ruleSource"] = "host";
        pack.Manifest["files"]!["documents"]!["en"] = pack.Source("documents.en.json",
            """{"format":"openciv2-documents/1","locale":"en","briefings":[],"credits":[]}""");
        var text = NativeEspionageDocument();
        // The desktop's default difficulty enables first-turn tutorials. Keep
        // this authored package complete for that path as well as silent fixtures.
        foreach (var message in NativeTutorialDocument()["messages"]!.AsArray()
            .Where(message => message!["id"]!.GetValue<string>().StartsWith("tutorial.", StringComparison.Ordinal)))
        { text["messages"]!.AsArray().Add(message!.DeepClone()); }
        pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", text.ToJsonString());
        var load = NativeEventRow("""{"type":"scenarioLoaded"}""", """{"changeTreasury":{"receiver":{"civilizationSlot":1},"amount":1000}}""", true);
        var turn = NativeEventRow("""{"type":"turn","turn":"every"}""", """{"changeTreasury":{"receiver":{"civilizationSlot":1},"amount":7}}""", true);
        turn["id"] = "event.turn";
        pack.Manifest["files"]!["events"] = pack.Source("events.json", new JsonObject
        { ["format"] = "openciv2-events/1", ["events"] = new JsonArray(load, turn) }.ToJsonString());
        var archive = ContentArchive.Capture(pack.Mount()); pack.Files.Clear();
        return new(archive, "generated.authored", _ => { }, _ => { });
    }

    public static void WithNativeGeneratedOwner(Action<SinglePlayerGame, SessionRuntime> run)
    {
        using var fixture = new GeneratedOwnerFixture();
        fixture.Services = fixture.Services with
        {
            NativeContent = NativeGeneratedStartup(),
            HomeDirectory = "native-content",
            Setup = fixture.Services.Setup with { LoadContent = () => throw new InvalidOperationException("Native generation read host rules") }
        };
        using var game = fixture.Start()!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        run(game, fixture.Loaded!);
    }

    private static void NativeGeneratedSingle() => WithNativeGeneratedOwner((game, runtime) =>
    {
        Equal("generated.authored", game.NativeScenarioId);
        Equal(false, runtime.World.Globals.Status.Scenario);
        Equal("Native settlers", runtime.Process.Rules.Definitions.Units[0].Identity.Name);
        Equal(0, runtime.Process.Rules.Labels.Entries.Count);
        Equal(false, runtime.World.Events.Collection.At(0).Values.Actions.Consumed);
        Equal(true, runtime.World.Events.Collection.At(1).Values.Actions.Consumed);
        Equal(true, runtime.World.Civilizations[1].Gold < 1000);
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        WithRestoredNativeOwnerState(saved, (restored, target) => SameNativeReplayWorld(runtime, target));
        using var recording = BeginFixtureNativeReplay(game);
        Equal(CommandStatus.Completed, FoundNativeCity(game).Status);
        Equal("Native Home", game.Player.OwnCities().Records.Single().Name);
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
    });


    private static void NativeGeneratedAdmission()
    {
        foreach (var selection in new[] { NativeGeneratedStartup(false), NativePackageStartup(false) })
        {
            using var fixture = new GeneratedOwnerFixture();
            fixture.Services = fixture.Services with { NativeContent = selection };
            Throws<InvalidDataException>(() => fixture.Start());
            Equal(0, fixture.ContentLoads); Equal(0, fixture.Entry.Trace.Count);
        }
    }

    private static void NativeGeneratedHotseat()
    {
        using var fixture = new HotseatOwnerFixture();
        fixture.Options.Options = (_, _) => new(0, new(DoubleMovement: true));
        fixture.Services = fixture.Services with
        {
            NativeContent = NativeGeneratedStartup(),
            HomeDirectory = "native-content",
            Setup = fixture.Services.Setup with { LoadContent = () => throw new InvalidOperationException("Native generation read host rules") }
        };
        var game = fixture.Start()!; PumpHotseatOwner(game, () => game.CanSave);
        Equal("generated.authored", game.NativeScenarioId);
        Equal(false, fixture.Runtime.World.Globals.Status.Scenario);
        Equal((byte)12, fixture.Runtime.Process.Rules.Definitions.Units[0].Movement);
        var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
        using var target = new HotseatNativeRestoreFixture();
        var restored = target.Restore(saved, playWave: _ => { }, playMusic: _ => { });
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        SameHotseatOwners(fixture.Runtime, target.Runtime);
        int actor = game.Player!.Identity.Observer.Value;
        game.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value != actor);
    }
}
