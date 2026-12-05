using System.Security.Cryptography;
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
    private static NativeScenarioSelection NativeHotseatSelection(HotseatScenarioFixture fixture, List<ResolvedResource> sounds,
        bool variables = false, bool singlePlayer = false, Action<PackInput>? configure = null, GameplayBundle? selectedBundle = null)
    {
        var pack = new PackInput();
        pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", NativeEspionageDocument().ToJsonString());
        NativeCityFixtureContent(pack, fixture.Load.Input.Source.Entry.Input.Definitions);
        var bundle = selectedBundle ?? (variables ? ScenarioVariableBundle() : CustomFortressBundle());
        foreach (var resource in bundle.Archive!.Resources) { pack.Files["rules/" + resource.Path] = resource.Bytes.ToArray(); }
        pack.Manifest["gameplay"] = pack.Source("rules/gameplay.json", bundle.Archive.Manifest.ToArray());
        var world = ClassicFiles.DecodeStoredSave(fixture.Load.Input.Bytes);
        if (singlePlayer)
        {
            world = world with
            {
                Globals = world.Globals with { Multiplayer = (byte)GameMode.SinglePlayer, HumanPlayers = 4 },
                Leaders = new([world.Leaders[1]]),
                Multiplayer = null
            };
        }
        pack.Manifest["scenarios"] = new JsonArray(new JsonObject
        { ["id"] = "scenario.hotseat", ["world"] = pack.Source("world.scn", ClassicFiles.EncodeStoredSave(world with { Events = null })) });
        var load = NativeEventRow("""{"type":"scenarioLoaded"}""", """
            {"changeTreasury":{"receiver":{"civilizationSlot":2},"amount":23},"showText":{"lines":["Private 世界 %STRING0"]}}
            """, true);
        var turn = NativeEventRow("""{"type":"turn","turn":"every"}""", """
            {"playSound":{"sound":"sound.native"},"showText":{"lines":["Turn 世界 %STRING0"]}}
            """, false);
        turn["id"] = "event.turn";
        pack.Manifest["files"]!["events"] = pack.Source("events.json", new JsonObject
        { ["format"] = "openciv2-events/1", ["events"] = new JsonArray(load, turn) }.ToJsonString());
        var audio = pack.Source("native.wav", [4, 3, 2, 1]); audio["id"] = "sound.native"; audio["kind"] = "audio";
        pack.Manifest["resources"] = new JsonArray(audio);
        configure?.Invoke(pack);
        var archive = ContentArchive.Capture(pack.Mount());
        pack.Files.Clear(); fixture.Load.Input.Bytes = [];
        return new(archive, "scenario.hotseat", sounds.Add, _ => { });
    }

    private static (CoreLoadStatus? Status, HotseatGame? Game) StartNativeHotseat(HotseatScenarioFixture fixture,
        NativeScenarioSelection selection, Func<bool>? retry = null)
    {
        var result = HotseatGame.StartNativeScenario(new(995), new(123, 456),
            PreferenceFiles.Capture(fixture.Load.Input.Source.Entry.Runtime.Process), selection, fixture.Services, retry);
        fixture.Load.Game = result.Game;
        return result;
    }

    // S01/N04 and native package contract: source selection precedes private load effects;
    // setup adapts either local world mode, retains literal text and issues only final seat leases.
    private static void NativeHotseatScenarioEntry()
    {
        foreach (bool singlePlayer in new[] { false, true })
        {
            using var f = new HotseatScenarioFixture(protect: false); List<ResolvedResource> sounds = [];
            var before = SinglePlayerSnapshot.Capture(f.Load.Original.Game!.Player!);
            var selected = NativeHotseatSelection(f, sounds, singlePlayer: singlePlayer);
            int gold = ClassicFiles.DecodeStoredSave(selected.Content.Load().Scenarios[0].World!.Bytes.ToArray()).Civilizations[2].Gold;
            f.Services = f.Services with
            {
                LoadDecision = question =>
            {
                ++f.Decisions; Equal("Private 世界 %STRING0", question.Spec.Prompt);
                Equal(gold + 23, f.Runtime.World.Civilizations[2].Gold); return new(0);
            }
            };
            var result = StartNativeHotseat(f, selected); var game = result.Game!;
            Equal((CoreLoadStatus?)CoreLoadStatus.Success, result.Status); Equal(true, game.Ready);
            Equal("scenario.hotseat", game.NativeScenarioId); Equal(1, f.Decisions);
            Equal(0, f.Load.Input.Reads); Equal(0, f.Load.Input.Parses);
            Equal(2, f.Runtime.World.Globals.HumanPlayers.Count); Equal(null, game.Player);
            PumpHotseatOwner(game, () => game.CanSave);
            Equal(true, f.Runtime.World.Events.Collection.At(0).Values.Actions.Consumed);
            Equal(before, SinglePlayerSnapshot.Capture(f.Load.Original.Game.Player!));
        }
    }

    private static void NativeHotseatScenarioPersistence()
    {
        foreach (bool variables in new[] { false, true })
        {
            using var f = new HotseatScenarioFixture(protect: false); List<ResolvedResource> sounds = [];
            var selection = NativeHotseatSelection(f, sounds, variables);
            var game = StartNativeHotseat(f, selection).Game!;
            f.Runtime.World.Globals.GameOptions.Sound = true;
            PumpHotseatOwner(game, () => game.CanSave);
            var extra = game.Bind(ControllerKind.Automation);
            var approved = new OwnedList<ClientIdentity>([extra.Identity]);
            var mixed = RoundTripHotseatOwner(game.CaptureNativeOwner(approved));
            using (var mixedTarget = new HotseatNativeRestoreFixture())
            {
                Throws<InvalidDataException>(() => mixedTarget.Restore(mixed, playWave: _ => { }, playMusic: _ => { }));
                var mixedOwner = mixedTarget.Restore(mixed, approved, playWave: _ => { }, playMusic: _ => { });
                Equal(true, mixedOwner.AnswerAccess(mixedOwner.PendingAccess!, true));
                Equal(extra.Identity, mixedOwner.RestorePlayerBinding(extra.Identity).Identity);
            }
            game.Revoke(extra.Identity);
            var saved = game.CaptureNativeOwner();
            Equal(true, NativeHotseatOwnerStateCodec.Encode(saved).AsSpan().StartsWith("OC2HOT04"u8));
            saved = RoundTripHotseatOwner(saved);
            byte[] bad = NativeHotseatOwnerStateCodec.Encode(saved);
            byte[] scenarioKey = [16, 0, 0, 0, .. System.Text.Encoding.Unicode.GetBytes("scenario.hotseat")];
            int scenarioOffset = bad.AsSpan().IndexOf(scenarioKey);
            Equal(true, scenarioOffset >= 0); bad[scenarioOffset + 4] = (byte)'x';
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(bad));
            byte[] downgraded = NativeHotseatOwnerStateCodec.Encode(saved); downgraded[7] = (byte)'2';
            SHA256.HashData(downgraded.AsSpan(0, downgraded.Length - 32)).CopyTo(downgraded, downgraded.Length - 32);
            Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(downgraded));
            Equal(selection.Content, saved.ReadScenarioContent()); Equal(game.NativeScenarioId, saved.NativeScenarioId);
            using var next = new HotseatNativeRestoreFixture(); List<ResolvedResource> restoredSounds = [];
            var restored = next.Restore(saved, playWave: restoredSounds.Add, playMusic: _ => { });
            Equal(null, restored.Player); Equal(0, next.Input.Reads); Equal(0, next.Input.Parses); Equal(0, restoredSounds.Count);
            Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
            SameHotseatOwners(f.Runtime, next.Runtime);
            Equal(variables, next.Runtime.World.ScenarioVariables.Schema is not null);
            int initialSounds = sounds.Count;
            foreach (var owner in new[] { game, restored })
            {
                int first = owner.Player!.Identity.Observer.Value;
                _ = owner.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
                PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value != first);
                _ = owner.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
                PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value == first);
            }
            SameHotseatOwners(f.Runtime, next.Runtime);
            Equal(true, restoredSounds.Count > 0); Equal(sounds.Count - initialSounds, restoredSounds.Count);
            Equal(selection.Content.Load().Resources.Single(r => r.Id == "sound.native"), restoredSounds[0]);
            var autosave = f.Load.Input.Source.Files.First(p => p.Key.EndsWith("_Auto.oc2save", StringComparison.Ordinal)).Value;
            Equal(true, autosave.AsSpan().StartsWith("OC2SCN02"u8));
            var capsule = ScenarioContinuationCodec.Decode(autosave);
            Equal(true, capsule.Events.Events[0].State.Values.Actions.Consumed);
            Equal(null, ClassicFiles.DecodeStoredSave(capsule.ClassicWorld.ToArray()).Events);
            using var loading = new LoadedOwnerFixture();
            var resumed = HotseatGame.LoadScenarioContinuation(new(996), new(123, 456),
                PreferenceFiles.Capture(loading.Source.Entry.Runtime.Process), "C:\\native\\resume.oc2save", autosave,
                new(loading.Services, new(() => { }, _ => { }, () => { }, () => { }, () => { }, () => { })), _ => { }, _ => { });
            using var loaded = resumed.Game!; PumpHotseatOwner(loaded, () => loaded.CanSave);
            Equal(CoreLoadStatus.Success, resumed.Status); Equal(game.RuleIdentity, loaded.RuleIdentity);
            Equal(0, loading.Reads); Equal(0, loading.Parses);
            Equal(ClassicFiles.DecodeStoredSave(capsule.ClassicWorld.ToArray()).Civilizations[2].Gold, loading.Candidate!.World.Civilizations[2].Gold);
            Throws<InvalidDataException>(() => ResumeNativeOwner(loading, autosave, []));
            byte[] wrong = autosave.ToArray(); wrong[7] = (byte)'1';
            SHA256.HashData(wrong.AsSpan(0, wrong.Length - 32)).CopyTo(wrong, wrong.Length - 32);
            Throws<InvalidDataException>(() => ScenarioContinuationCodec.Decode(wrong));
            Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(NativeHotseatOwnerStateCodec.Encode(saved)[..^1]));
        }
    }

    private static void NativeHotseatScenarioAdmission()
    {
        using var f = new HotseatScenarioFixture(protect: false); var selection = NativeHotseatSelection(f, []);
        var before = SinglePlayerSnapshot.Capture(f.Load.Original.Game!.Player!);
        Throws<InvalidDataException>(() => StartNativeHotseat(f, selection with { ScenarioId = "scenario.absent" }));
        int briefings = 0, retries = 0;
        f.Services = f.Services with
        {
            Preparation = f.Services.Preparation with
            { Briefing = f.Services.Preparation.Briefing with { ShowBriefing = _ => ++briefings == 1 ? -1 : 0 } }
        };
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, StartNativeHotseat(f, selection, () => { ++retries; return true; }).Status);
        Equal(2, briefings); Equal(1, retries); Equal(2, f.Decisions); Equal(0, f.Load.Input.Reads); Equal(0, f.Load.Input.Parses);
        Equal(before, SinglePlayerSnapshot.Capture(f.Load.Original.Game.Player!));
        f.Load.Game!.Dispose(); f.Load.Game = null;
        f.Services = f.Services with
        {
            Preparation = f.Services.Preparation with
            { Briefing = f.Services.Preparation.Briefing with { ShowBriefing = _ => -1 } }
        };
        var cancelled = StartNativeHotseat(f, selection);
        Equal(null, cancelled.Status); Equal(null, cancelled.Game);
        Equal(before, SinglePlayerSnapshot.Capture(f.Load.Original.Game.Player!));
    }
}
