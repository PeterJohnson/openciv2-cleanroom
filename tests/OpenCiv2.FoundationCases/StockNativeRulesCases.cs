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
    // F03/C01: approved stock data, current readers, no original installation.
    private static void StockNativeRulesAdmission()
    {
        var bundle = ClassicRulesContent.Builtin; var rules = bundle.Rules.Definitions;
        Equal(100, rules.Advances.Count); Equal(62, rules.Units.Count); Equal(21, rules.Tribes.Count);
        Equal("advance.alphabet", rules.Advances[1].Identity.Id); Equal("unit.settlers", rules.Units[0].Identity.Id);
        Equal("Rome", bundle.CityNames.Select("Romans", 1).Text); Equal("Veii", bundle.CityNames.Select("ROMANS", 2).Text);
        Equal(24, bundle.CityNames.Layers.Single().Fallback!.Count);
        foreach (var tribe in rules.Tribes) Equal(NameOutcome.Selected, bundle.CityNames.Select(tribe.Plural, 1).Outcome);
        Equal(0, bundle.CityPreferences.BuildOrder.Count); Equal(false, bundle.CityPreferences.DeprioritizeDefense);
        Sequence(new[] { "rules.json", "classic-compatibility.json", "city-names.json", "city-preferences.json" }, bundle.Sources.Select(s => s.Receipt.Path));
        foreach (var source in bundle.Sources) Equal(source.Receipt.Sha256, ContentIdentity.Sha256(source.Bytes.ToArray()));
        var installed = new RuleState(); new RuleInstaller(bundle.Rules, installed).Load(true);
        Equal((ushort)89, installed.Definitions.EnabledAdvanceCount); Equal(3, (int)installed.Definitions.Units[0].Movement);
        Equal(20, (int)installed.Definitions.Units[0].HitPoints); Equal(10, (int)installed.Definitions.Cosmic.ShieldBoxRows);
        installed.Definitions.Units[0] = installed.Definitions.Units[0] with { Identity = new("unit.settlers", "Edited settlers") };
        var next = new RuleState(); new RuleInstaller(bundle.Rules, next).Load(true);
        Equal("Settlers", next.Definitions.Units[0].Identity.Name); Equal(3, (int)next.Definitions.Units[0].Movement);
        Equal(1, bundle.Rules.MovementPoints[0]); // Raw movement installs exactly once per owner.
    }

    public static NativeScenarioSelection StockNativeGeneratedStartup(JsonObject? menus = null, JsonArray? menuLabels = null)
    {
        var pack = new PackInput(); var bundle = ClassicRulesContent.Builtin;
        foreach (var source in bundle.Sources)
        {
            var file = pack.Source(source.Receipt.Path, source.Bytes.ToArray());
            string? role = source.Receipt.Path switch { "rules.json" => "rules", "city-names.json" => "cityNames", "city-preferences.json" => "cityPreferences", _ => null };
            if (role is null) pack.Manifest["compatibility"] = file;
            else pack.Manifest["files"]![role] = file;
        }
        pack.Manifest["scenarios"] = JsonNode.Parse("""[{"id":"generated.stock-rules","world":null,"ruleSource":"package"}]""");
        pack.Manifest["files"]!["documents"]!["en"] = pack.Source("documents.en.json",
            """{"format":"openciv2-documents/1","locale":"en","briefings":[],"credits":[]}""");
        var text = NativeEspionageDocument();
        if (menuLabels is not null) foreach (var label in menuLabels) text["labels"]!.AsArray().Add(label!.DeepClone());
        if (menus is not null) pack.Manifest["files"]!["menus"]!["en"] = pack.Source("menus.en.json", menus.ToJsonString());
        pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", text.ToJsonString());
        pack.Manifest["files"]!["events"] = pack.Source("events.json", """{"format":"openciv2-events/1","events":[]}""");
        var archive = ContentArchive.Capture(pack.Mount()); pack.Files.Clear();
        return new(archive, "generated.stock-rules", _ => { }, _ => { });
    }

    public static void WithStockNativeGeneratedOwner(Action<SinglePlayerGame, SessionRuntime> run, JsonObject? menus = null, JsonArray? menuLabels = null)
    {
        using var fixture = new GeneratedOwnerFixture();
        fixture.Services = fixture.Services with
        {
            NativeContent = StockNativeGeneratedStartup(menus, menuLabels),
            HomeDirectory = "stock-native",
            Setup = fixture.Services.Setup with { LoadContent = () => throw new InvalidOperationException("Stock native generation consulted original rules") }
        };
        using var game = fixture.Start()!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        run(game, fixture.Loaded!);
    }

    private static void StockNativeRulesGenerated() => WithStockNativeGeneratedOwner((game, runtime) =>
    {
        Equal("generated.stock-rules", game.NativeScenarioId);
        Equal("Settlers", runtime.Process.Rules.Definitions.Units[0].Identity.Name);
        Equal((byte)3, runtime.Process.Rules.Definitions.Units[0].Movement);
        Equal(0, runtime.Process.Rules.Labels.Entries.Count);
        var before = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        using var recording = BeginFixtureNativeReplay(game);
        Equal(CommandStatus.Completed, FoundNativeCity(game).Status);
        Equal("Rome", game.Player.OwnCities().Records.Single().Name);
        Equal((byte)1, runtime.Process.Rules.Leaders[0].CityNameIndex);
        WithRestoredNativeOwnerState(before, (restored, target) =>
        {
            Equal(CommandStatus.Completed, FoundNativeCity(restored.Game).Status);
            SameNativeReplayWorld(runtime, target);
        });
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
        {
            Equal("Rome", restored.Game.Player.OwnCities().Records.Single().Name);
            SameNativeReplayWorld(runtime, target);
        });
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
    });

    private static void StockNativeRulesHotseat()
    {
        using var fixture = new HotseatOwnerFixture();
        fixture.Options.Options = (_, _) => new(0, new(DoubleMovement: true));
        fixture.Services = fixture.Services with
        {
            NativeContent = StockNativeGeneratedStartup(),
            HomeDirectory = "stock-native",
            Setup = fixture.Services.Setup with { LoadContent = () => throw new InvalidOperationException("Stock native generation consulted original rules") }
        };
        var game = fixture.Start()!; PumpHotseatOwner(game, () => game.CanSave);
        Equal((byte)6, fixture.Runtime.Process.Rules.Definitions.Units[0].Movement);
        Equal("Settlers", fixture.Runtime.Process.Rules.Definitions.Units[0].Identity.Name);
        var saved = RoundTripHotseatOwner(game.CaptureNativeOwner());
        using var target = new HotseatNativeRestoreFixture();
        var restored = target.Restore(saved, playWave: _ => { }, playMusic: _ => { });
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        SameHotseatOwners(fixture.Runtime, target.Runtime);
        Equal((byte)6, target.Runtime.Process.Rules.Definitions.Units[0].Movement);
    }
}
