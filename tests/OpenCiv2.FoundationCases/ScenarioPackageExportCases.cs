using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void CurrentWorldPackageReplay() => WithBundledGeneratedOwner((game, runtime) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var exported = game.ExportScenarioPackage();
        var document = NativeReplayRoundTrip(recording.Capture());
        Equal(1, document.Replay.Tape.Frames.Count(f => f.Input is SinglePlayerReplayInput.Save { ScenarioExport: true }));
        using var target = new LoadedOwnerFixture();
        using var replayed = RunNativeReplay(document, target, saveStorage: _ => target.Source.Storage);
        SameNativeReplayWorld(runtime, target.Candidate!);
        BytesEqual(exported.Load().Scenarios.Single().World!.Bytes.ToArray(), target.Source.Files["current-world.SCN"]);
    });

    // M5-R01 native starting-world export and F06 scenario preparation. These are owned
    // regression inputs, not original-game observations or continuation-state claims.
    private static void CurrentWorldPackageExport() => WithBundledGeneratedOwner((game, runtime) =>
    {
        Throws<InvalidOperationException>(() => game.ExportScenarioPackage());
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var human = game.Player.Identity.Observer;
        var civil = game.Editor.InspectCivilizations()!;
        Equal(true, game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, civil.Revision, human, Value: 777)).Accepted);
        var random = runtime.GameplayRandom.Capture();
        var presentation = runtime.PresentationRandom.Capture();
        var archive = game.ExportScenarioPackage();
        var encoded = ContentArchiveCodec.Encode(archive);
        var pack = ContentArchiveCodec.Decode(encoded).Load();
        Equal(2, pack.Manifests.Count); Equal("en", pack.SelectedLocale);
        Equal(ClassicContent.Builtin.Load().Manifests[0], pack.Manifests[0]);
        Equal(game.RuleIdentity, GameRuleIdentityContent.Create(pack.Gameplay.Bundle, runtime.Process.Rules.Definitions));
        var world = pack.Scenarios.Single().World!.Bytes.ToArray();
        var stored = ClassicFiles.DecodeStoredSave(world);
        Equal(null, stored.Events);
        Equal(true, StateConversion.ToLive(stored.Globals).Status.HasScenario);
        Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
        Equal(777, runtime.World.Civilizations[human.Value].Gold);
        BytesEqual(encoded, ContentArchiveCodec.Encode(ContentArchiveCodec.Decode(encoded)));

        // Re-exporting an overlay is legal and leaves the original archive immutable.
        var again = ScenarioPackageExport.Create(archive, ClassicContent.ScenarioId, world);
        Equal(3, again.Packs.Count); BytesEqual(world, again.Load().Scenarios.Single().World!.Bytes.ToArray());
        Throws<InvalidDataException>(() => ScenarioPackageExport.Create(archive, "missing", world));
        Throws<OpenCiv2.IO.DecodeException>(() => ScenarioPackageExport.Create(archive, ClassicContent.ScenarioId, []));

        var command = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, human));
        Equal(CommandStatus.Pending, command.Status);
        var waiting = NativeWorldCodec.Encode(runtime.World, runtime.Process);
        Throws<InvalidOperationException>(() => game.ExportScenarioPackage());
        BytesEqual(waiting, NativeWorldCodec.Encode(runtime.World, runtime.Process));
        Equal(true, game.Player.Cancel(command.Correlation.Command).Accepted); game.AdvanceOne();

        // Live edited definitions must never silently revert to the original package.
        var originalAdvance = runtime.Process.Rules.Definitions.Advances[0];
        runtime.Process.Rules.Definitions.Advances[0] = runtime.Process.Rules.Definitions.Advances[0] with { AiValue = 19 };
        var edited = ContentArchiveCodec.Decode(ContentArchiveCodec.Encode(game.ExportScenarioPackage())).Load();
        Equal(19, (int)NativeRules.Load(edited).Input.Definitions.Advances[0].AiValue);
        Equal(originalAdvance.AiValue, NativeRules.Load(pack).Input.Definitions.Advances[0].AiValue);
        Equal(random, runtime.GameplayRandom.Capture());
        runtime.Process.Rules.Definitions.Advances[0] = originalAdvance;
        var leader = runtime.Process.Rules.Leaders[0]; var attack = leader.Attack;
        leader.Attack = 7;
        var changedTribe = NativeRules.Load(game.ExportScenarioPackage().Load()).Input;
        Equal(7, (int)changedTribe.Definitions.Tribes[0].Personality[0]);
        leader.Attack = attack;
        RuleCompatibility.RestoreUnitFlags(runtime.Process.Rules.Definitions, new(Enumerable.Repeat(0x80000000u, 62)));
        Throws<ContentException>(() => game.ExportScenarioPackage());
        RuleCompatibility.RestoreUnitFlags(runtime.Process.Rules.Definitions, null);
        var eventPort = game.EventEditor(new(_ => false, new EventExportStorage()));
        Equal(true, EventHostApply(eventPort, EventWorldEditKind.Begin).Receipt.Accepted);
        Throws<InvalidOperationException>(() => game.ExportScenarioPackage());
        ulong added = EventHostAdd(eventPort, new EventTriggerEdit.Turn(7));
        Equal(true, EventHostApply(eventPort, EventWorldEditKind.AddAction, added, action: new EventActionEdit.ChangeMoney(human.Value, 21)).Receipt.Accepted);
        Equal(true, EventHostApply(eventPort, EventWorldEditKind.Finish).Receipt.Accepted);
        var events = NativeEventContent.Load(game.ExportScenarioPackage().Load(), runtime.Process.Rules.Definitions.Snapshot(), new(Enumerable.Repeat("Player", 8))).Events.Last().Input.Values;
        Equal(7, events.Turn);
        Equal(21, events.MoneyAmount);

        // An inherited scenario's task descriptor and source are copied from their captured
        // owner, with exact bytes and requested grants but no executable authority.
        var root = ClassicContent.Builtin.Packs.Single();
        var manifest = JsonNode.Parse(root.Manifest.Bytes.ToArray())!;
        byte[] script = Encoding.UTF8.GetBytes("return function() error('must not execute during export') end");
        var tasks = new JsonObject
        {
            ["format"] = "openciv2-scenario-scripts/1",
            ["tasks"] = new JsonArray(new JsonObject
            {
                ["id"] = "authored.task",
                ["api"] = 1,
                ["source"] = Descriptor("tasks/main.lua", script),
                ["read"] = new JsonArray("civilizations"),
                ["operations"] = new JsonArray("scenario.change-money"),
                ["recipients"] = new JsonArray(1)
            })
        };
        byte[] taskBytes = Encoding.UTF8.GetBytes(tasks.ToJsonString());
        manifest["scenarios"]![0]!["scripts"] = Descriptor("tasks/catalog.json", taskBytes);
        manifest["scenarios"]!.AsArray().Add((JsonNode)new JsonObject { ["id"] = "another.scenario", ["world"] = null, ["ruleSource"] = "package" });
        var sources = root.Files.ToDictionary(f => (f.Directory, f.Path), f => f.Source);
        sources.Add(("", "tasks/main.lua"), new("fixture:task", new(script)));
        sources.Add(("", "tasks/catalog.json"), new("fixture:tasks", new(taskBytes)));
        var scripted = ContentArchive.Capture(new(new("fixture:scripted", new(Encoding.UTF8.GetBytes(manifest.ToJsonString()))),
            (directory, path) => sources[(directory, path)]));
        foreach (bool enabled in new[] { false, true })
        {
            using var fixture = new GeneratedOwnerFixture();
            fixture.Services = fixture.Services with
            {
                NativeContent = new(scripted, ClassicContent.ScenarioId, _ => { }, _ => { }, enabled),
                Setup = fixture.Services.Setup with { LoadContent = () => throw new InvalidOperationException("Unexpected host rules") }
            };
            using var scriptedGame = fixture.Start()!;
            Equal(CommandStatus.Completed, OwnedCommand(scriptedGame, SinglePlayerSession.Advance).Status);
            Equal(true, scriptedGame.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            Equal(1, scriptedGame.ExportScenarioPackage().Load().Scenarios.Single(s => s.Id == ClassicContent.ScenarioId).Scripts.Count);
            Equal(0, scriptedGame.ActivatedScenarioScripts.Count);
        }
        var scriptedOverlay = ScenarioPackageExport.Create(scripted, ClassicContent.ScenarioId, world);
        sources.Clear();
        var exportedScenarios = ScenarioPackageExport.Create(scriptedOverlay, ClassicContent.ScenarioId, world).Load().Scenarios;
        Equal(2, exportedScenarios.Count); Equal(null, exportedScenarios.Single(s => s.Id == "another.scenario").World);
        var retained = exportedScenarios.Single(s => s.Id == ClassicContent.ScenarioId).Scripts.Single();
        BytesEqual(script, retained.File.Bytes.ToArray()); Equal("fixture:task", retained.File.Receipt.Identity);
        Equal("scenario.change-money", retained.Operations.Single()); Equal(new CivilizationSlot(1), retained.RecipientCivilizations.Single());
        static JsonObject Descriptor(string path, byte[] bytes) => new() { ["path"] = path, ["sha256"] = ContentIdentity.Sha256(bytes) };
    });
}
