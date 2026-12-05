using System.Security.Cryptography;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static NativeScenarioSelection NativeOwnerSelection(LoadedOwnerFixture f, List<ResolvedResource> sounds, bool once = true, Action<PackInput>? configure = null, GameplayBundle? selectedBundle = null)
    {
        f.Scenario(); var pack = new PackInput();
        NativeCityFixtureContent(pack, f.Source.Entry.Input.Definitions);
        pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", ProductionAdviceDocument().ToJsonString());
        var bundle = selectedBundle ?? CustomFortressBundle();
        foreach (var resource in bundle.Archive!.Resources) { pack.Files["rules/" + resource.Path] = resource.Bytes.ToArray(); }
        pack.Manifest["gameplay"] = pack.Source("rules/gameplay.json", bundle.Archive.Manifest.ToArray());
        pack.Manifest["scenarios"] = new JsonArray(new JsonObject { ["id"] = "scenario.authored", ["world"] = pack.Source("world.scn", f.Bytes) });
        pack.Manifest["files"]!["events"] = pack.Source("events.json", new JsonObject
        {
            ["format"] = "openciv2-events/1",
            ["events"] = new JsonArray(NativeEventRow("""{"type":"scenarioLoaded"}""", """
                {"playSound":{"sound":"sound.event"},"changeTreasury":{"receiver":{"civilizationSlot":4},"amount":23},
                 "showText":{"lines":["世界 %STRING0",""]}}
                """, once))
        }.ToJsonString());
        var audio = pack.Source("event.wav", [4, 3, 2, 1]); audio["id"] = "sound.event"; audio["kind"] = "audio";
        pack.Manifest["resources"] = new JsonArray(audio);
        configure?.Invoke(pack);
        var archive = ContentArchive.Capture(pack.Mount()); pack.Files.Clear(); f.Bytes = [];
        return new(archive, "scenario.authored", sounds.Add, _ => { });
    }

    private static SinglePlayerGame StartNativeOwner(LoadedOwnerFixture f, NativeScenarioSelection selection,
        Func<Interaction, ScenarioLoadReply>? decision = null, ScenarioPlayerSetupServices? setup = null, Func<bool>? retry = null)
    {
        var services = ScenarioOwnerServices(f, _ => 4);
        var result = SinglePlayerGame.StartNativeScenario(new(980), new(123, 456),
            PreferenceFiles.Capture(f.Source.Entry.Runtime.Process), selection,
            new(services.Loading, decision ?? services.LoadDecision, setup ?? services.Setup, retry), call: "native-owner");
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, result.Status); return result.Game!;
    }

    private static SinglePlayerGame ResumeNativeOwner(LoadedOwnerFixture f, byte[] bytes, List<ResolvedResource> sounds)
    {
        var result = SinglePlayerGame.LoadScenarioContinuation(new(981), new(123, 456),
            PreferenceFiles.Capture(f.Source.Entry.Runtime.Process), "C:\\saves\\native.oc2save", bytes,
            f.Services, sounds.Add, _ => { }, "native-resume");
        Equal(CoreLoadStatus.Success, result.Status); return result.Game!;
    }

    private static void NativeOwnerContinuation()
    {
        using var f = new LoadedOwnerFixture(); List<ResolvedResource> sounds = [];
        var selection = NativeOwnerSelection(f, sounds); var previous = SinglePlayerSnapshot.Capture(f.Active.Player);
        int decisions = 0;
        using var game = StartNativeOwner(f, selection, question =>
        {
            ++decisions; Equal("世界 %STRING0\n", question.Spec.Prompt);
            return new(question.Spec.DefaultChoice ?? question.Spec.Choices[0]);
        });
        Equal(true, game.Ready); Equal("scenario.authored", game.NativeScenarioId); Equal(true, game.RuleIdentity.CustomMode);
        Equal(1, decisions); Equal(0, f.Reads); Equal(0, f.Parses);
        Equal(previous, SinglePlayerSnapshot.Capture(f.Active.Player));
        Throws<NotSupportedException>(() => game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript));
        Equal(CoreSaveStatus.Success, game.SaveContinuation("native.oc2save", f.Source.Storage));
        var bytes = f.Source.Files["native.oc2save"]; var saved = ScenarioContinuationCodec.Decode(bytes);
        Equal(game.RuleIdentity, saved.Identity); Equal(selection.Content, saved.Content);
        Equal(true, saved.Events.Events[0].State.Values.Actions.Consumed);
        Equal("世界 %STRING0", saved.Events.Events[0].State.Strings[4]); Equal("", saved.Events.Events[0].State.Strings[5]);
        Equal(null, ClassicFiles.DecodeStoredSave(saved.ClassicWorld.ToArray()).Events);
        BytesEqual(bytes, ScenarioContinuationCodec.Encode(saved.Identity, saved.Content, saved.ScenarioId, saved.Events, saved.ClassicWorld.ToArray()));
        ContentError("text-encoding", () => game.SaveClassic("unrepresentable.SAV", f.Source.Storage));
        Equal(false, f.Source.Files.ContainsKey("unrepresentable.SAV"));
        using var target = new LoadedOwnerFixture(); var before = SinglePlayerSnapshot.Capture(target.Active.Player);
        List<ResolvedResource> resumedSounds = [];
        using var resumed = ResumeNativeOwner(target, bytes, resumedSounds);
        Equal(false, resumed.Ready); Equal(game.RuleIdentity, resumed.RuleIdentity); Equal(game.NativeScenarioId, resumed.NativeScenarioId);
        Throws<InvalidOperationException>(() => resumed.SaveContinuation("early.oc2save", target.Source.Storage));
        Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.Advance).Status);
        Equal(true, resumed.Ready); Equal(0, target.Reads); Equal(0, target.Parses); Equal(0, resumedSounds.Count);
        Equal(f.Candidate!.World.Civilizations[4].Gold, target.Candidate!.World.Civilizations[4].Gold);
        Equal(before, SinglePlayerSnapshot.Capture(target.Active.Player));
        Equal(CoreSaveStatus.Success, resumed.SaveContinuation("resumed.oc2save", target.Source.Storage));
        var again = ScenarioContinuationCodec.Decode(target.Source.Files["resumed.oc2save"]);
        Equal(saved.Content, again.Content); Equal(saved.Events, again.Events); Equal(saved.Identity, again.Identity);
        target.Source.Files.Clear();
        Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.Advance).Status);
        Equal(true, resumed.NeedsInput);
        // F06 resumes the saved movement phase without repeating upkeep/autosave.
        Equal(0, target.Source.Files.Count);
        Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.EndTurn).Status);
        Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.Advance).Status);
        Equal(true, resumed.CompletedRounds > 0);
        var firstAuto = target.Source.Files.Single();
        Equal(saved.Events, ScenarioContinuationCodec.Decode(firstAuto.Value).Events);
        Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.EndTurn).Status);
        Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.Advance).Status);
        BytesEqual(firstAuto.Value, target.Source.Files[firstAuto.Key[..^8] + "2.oc2save"]);
        foreach (var image in target.Source.Files.Values) { Equal(saved.Identity, ScenarioContinuationCodec.Decode(image).Identity); }
        Equal(false, target.Source.Files.Keys.Any(p => p.EndsWith(".SAV", StringComparison.OrdinalIgnoreCase)));
    }

    private static void NativeContinuationAdmission()
    {
        using var f = new LoadedOwnerFixture(); var selection = NativeOwnerSelection(f, []);
        using var game = StartNativeOwner(f, selection); game.SaveContinuation("native.oc2save", f.Source.Storage);
        byte[] bytes = f.Source.Files["native.oc2save"]; var saved = ScenarioContinuationCodec.Decode(bytes);
        var changed = bytes.ToArray(); changed[20] ^= 1;
        Throws<InvalidDataException>(() => ScenarioContinuationCodec.Decode(changed));
        Throws<InvalidDataException>(() => ScenarioContinuationCodec.Decode(bytes[..^1]));
        byte[] extra = [.. bytes[..^32], 0];
        Throws<InvalidDataException>(() => ScenarioContinuationCodec.Decode([.. extra, .. SHA256.HashData(extra)]));
        Throws<InvalidDataException>(() => ScenarioContinuationCodec.Encode(saved.Identity, saved.Content, "unknown.scenario", saved.Events, saved.ClassicWorld.ToArray()));
        Throws<InvalidDataException>(() => ScenarioContinuationCodec.Encode(saved.Identity, saved.Content, saved.ScenarioId,
            saved.Events with { Source = saved.Events.Source with { Sha256 = new('a', 64) } }, saved.ClassicWorld.ToArray()));
        var withEvents = ClassicFiles.DecodeStoredSave(saved.ClassicWorld.ToArray()) with { Events = new([]) };
        Throws<InvalidDataException>(() => ScenarioContinuationCodec.Encode(saved.Identity, saved.Content, saved.ScenarioId, saved.Events, ClassicFiles.EncodeStoredSave(withEvents)));
        using var mismatch = new LoadedOwnerFixture(); var input = mismatch.Source.Entry.Input;
        var improvements = input.Definitions.Improvements.ToArray(); improvements[1] = improvements[1] with { CostRows = (byte)(improvements[1].CostRows + 1) };
        mismatch.Source.Entry.Input = input with { Definitions = input.Definitions with { Improvements = new(improvements) } };
        var previous = SinglePlayerSnapshot.Capture(mismatch.Active.Player); List<ResolvedResource> sounds = [];
        Throws<InvalidDataException>(() => ResumeNativeOwner(mismatch, bytes, sounds));
        Equal(0, sounds.Count); Equal(0, mismatch.Parses); Equal(previous, SinglePlayerSnapshot.Capture(mismatch.Active.Player));
        var wrongIds = saved.Events with { Events = new([saved.Events.Events[0] with { Id = "wrong.event" }]) };
        var wrongCapsule = ScenarioContinuationCodec.Encode(saved.Identity, saved.Content, saved.ScenarioId, wrongIds, saved.ClassicWorld.ToArray());
        using var wrong = new LoadedOwnerFixture(); var active = SinglePlayerSnapshot.Capture(wrong.Active.Player);
        Throws<InvalidDataException>(() => ResumeNativeOwner(wrong, wrongCapsule, sounds));
        Throws<ObjectDisposedException>(() => { _ = wrong.Candidate!.World; });
        Equal(0, sounds.Count); Equal(0, wrong.Parses);
        Equal(active, SinglePlayerSnapshot.Capture(wrong.Active.Player));
    }

    private static void NativeContinuationStorageAndPending()
    {
        using var f = new LoadedOwnerFixture(); var selection = NativeOwnerSelection(f, [], once: false);
        using var game = StartNativeOwner(f, selection);
        Equal(CoreSaveStatus.Output, game.SaveContinuation("missing.oc2save", new CallbackStorage()));
        int writes = 0, closes = 0;
        var failing = new CallbackStorage
        {
            ReplaceFile = _ => new CallbackOutput(bytes =>
        { ++writes; Equal("scenario.authored", ScenarioContinuationCodec.Decode(bytes).ScenarioId); return true; }, () => { ++closes; return false; })
        };
        Equal(CoreSaveStatus.Output, game.SaveContinuation("close.oc2save", failing)); Equal(1, writes); Equal(1, closes);
        Equal(CoreSaveStatus.Output, game.SaveContinuation("write.oc2save", new CallbackStorage { ReplaceFile = _ => new CallbackOutput(_ => false, () => true) }));
        Equal(CoreSaveStatus.Success, game.SaveContinuation("native.oc2save", f.Source.Storage));
        using var target = new LoadedOwnerFixture(); using var resumed = ResumeNativeOwner(target, f.Source.Files["native.oc2save"], []);
        var pending = DriveOwnedGame(resumed, resumed.Player, new(SinglePlayerSession.Advance, new([])), stopAtInteraction: true);
        Equal("世界 %STRING0\n", pending.Interaction!.Spec.Prompt); Equal(false, resumed.Ready);
        int gold = target.Candidate!.World.Civilizations[4].Gold;
        Throws<InvalidOperationException>(() => resumed.SaveContinuation("pending.oc2save", target.Source.Storage));
        Equal(false, target.Source.Files.ContainsKey("pending.oc2save"));
        Equal(true, resumed.Player.Reply(pending.Interaction.Id, pending.Interaction.Spec.DefaultChoice ?? pending.Interaction.Spec.Choices[0]).Accepted);
        for (int i = 0; i < 1000 && !RequiredResult(resumed.Player, pending.Correlation.Command).Status.Terminal(); ++i)
        { Equal(true, resumed.AdvanceOne()); }
        Equal(CommandStatus.Completed, RequiredResult(resumed.Player, pending.Correlation.Command).Status);
        Equal(gold, target.Candidate.World.Civilizations[4].Gold);
        Equal(CoreSaveStatus.Success, resumed.SaveContinuation("settled.oc2save", target.Source.Storage));
    }

    private static void NativeOwnerRetryAndCancel()
    {
        using var f = new LoadedOwnerFixture(); var selection = NativeOwnerSelection(f, []);
        var previous = SinglePlayerSnapshot.Capture(f.Active.Player); var services = ScenarioOwnerServices(f, _ => 4);
        int briefings = 0, retries = 0, decisions = 0;
        using var game = StartNativeOwner(f, selection, question => { ++decisions; return services.LoadDecision(question); },
            services.Setup with { ShowBriefing = _ => ++briefings == 1 ? -1 : 0 }, () => { ++retries; return true; });
        Equal(2, briefings); Equal(1, retries); Equal(2, decisions); Equal(0, f.Reads);
        Equal(previous, SinglePlayerSnapshot.Capture(f.Active.Player));
        var cancelled = SinglePlayerGame.StartNativeScenario(new(982), new(123, 456), PreferenceFiles.Capture(f.Source.Entry.Runtime.Process),
            selection, new(services.Loading, services.LoadDecision, services.Setup with { ShowBriefing = _ => -1 }));
        Equal(null, cancelled.Status); Equal(null, cancelled.Game); Equal(previous, SinglePlayerSnapshot.Capture(f.Active.Player));
    }
}
