using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void StageSoundUnit(IUnitRuleEditor rules, int attack = 2)
    {
        var row = rules.Inspect()!.Rows[29];
        Equal(true, UnitHostApply(rules, UnitRuleEditKind.Fields, 29, row.Fields with
        { Role = 0, Domain = 1, Cost = 1, Holds = 0, Movement = 1, Range = 0, Attack = attack, Defense = 1, HitPoints = 1, Firepower = 1 }).Receipt.Accepted);
        Equal(true, UnitHostApply(rules, UnitRuleEditKind.Abilities, 29, abilities: new(0, 0)).Receipt.Accepted);
    }
    private static UnitSoundEdit SoundEdit(IUnitSoundEditor port, byte value = 127, UnitSoundSlot slot = UnitSoundSlot.Attack)
    {
        var view = port.Inspect(29)!;
        return new(view.Revision, view.Session, 29, slot, new(MakeWave(8, 1, [value, 128])));
    }
    // S04 §12's child publication is independent of parent Apply/Cancel and stays under its hold.
    private static void UnitSoundHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithTribeRuleOwner(ordinary, (game, runtime, _) =>
        {
            var files = new RuleExportStorage(); int queries = 0;
            var sound = game.UnitSoundEditor(new(files, _ => { ++queries; return true; }));
            Equal(null, sound.Inspect(29)); Equal("stale_editor", sound.Apply(new(0, 0, 29, UnitSoundSlot.Attack, null)).Receipt.Code);
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage()));
            UnitHostApply(rules, UnitRuleEditKind.Begin); StageSoundUnit(rules);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            var view = sound.Inspect(29)!; Equal(UnitSoundEffect.HelicopterShot, view.Choices.Attack); Equal(UnitSoundEffect.DiveCrash, view.Choices.Crash);
            Equal(null, sound.Inspect(-1)); Equal(null, sound.Inspect(62));
            Equal(rules.Inspect()!.Files!.Scenario, view.ScenarioDirectory);
            var edit = SoundEdit(sound);
            foreach (var pair in new (UnitSoundEdit Edit, string Code)[]
            {
                (edit with { Revision = edit.Revision - 1 }, "stale_target"), (edit with { Session = edit.Session + 1 }, "stale_editor"),
                (edit with { Row = -1 }, "invalid_choice"), (edit with { Row = 62 }, "invalid_choice"),
                (edit with { Slot = (UnitSoundSlot)999 }, "invalid_choice"), (edit with { Slot = UnitSoundSlot.Bomb }, "sound_unavailable"),
                (edit with { Wave = null }, "invalid_wave"), (edit with { Wave = new([1, 2, 3]) }, "invalid_wave")
            }) { Equal(pair.Code, sound.Apply(pair.Edit).Receipt.Code); Equal(view, sound.Inspect(29)); }
            Equal(0, queries); Equal(0, files.Calls.Count);
            Equal(false, game.CanSaveContinuation); Equal(false, game.AdvanceOne());
            Equal(true, sound.Apply(edit).Exported); Equal(1, queries);
            Equal("stale_target", sound.Apply(edit).Receipt.Code);
            string path = RuleHostPath(view.ScenarioDirectory, "SOUND\\HELISHOT.WAV"); BytesEqual(edit.Wave!.ToArray(), files.Files[path]);
            UnitHostApply(rules, UnitRuleEditKind.Rename, 29, name: "Renamed sound"); Equal("Renamed sound", sound.Inspect(29)!.Name);
            Equal(UnitSoundEffect.HelicopterShot, sound.Inspect(29)!.Choices.Attack);
            UnitHostApply(rules, UnitRuleEditKind.Cancel); Equal(null, sound.Inspect(29)); Equal(true, game.CanSaveContinuation);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            BytesEqual(edit.Wave!.ToArray(), files.Files[path]);
            UnitHostApply(rules, UnitRuleEditKind.Begin); StageSoundUnit(rules, 0);
            Equal("stale_editor", sound.Apply(edit).Receipt.Code); Equal("sound_unavailable", sound.Apply(SoundEdit(sound)).Receipt.Code);
            UnitHostApply(rules, UnitRuleEditKind.Cancel);
            Equal(false, game.Player.Commands().Any(c => c.Name.Contains("sound", StringComparison.Ordinal)));
            game.Dispose(); Throws<ObjectDisposedException>(() => sound.Inspect(29)); Throws<ObjectDisposedException>(() => sound.Apply(edit));
        });
    }
    private sealed class SoundHostStorage(RuleExportStorage inner, Action onWrite) : IExportFileStorage
    {
        public byte[]? ReadAll(string path) => throw new InvalidOperationException("Sound input is already owned");
        public void ReplaceAll(string path, ReadOnlySpan<byte> bytes) { onWrite(); inner.ReplaceAll(path, bytes); }
        public void ReplaceWithBackup(string path, string backup, ReadOnlySpan<byte> bytes) => throw new InvalidOperationException("No sound backup");
    }
    private static void UnitSoundHostFailuresAndReentry()
    {
        foreach (bool ordinary in new[] { false, true }) foreach (int failure in Enumerable.Range(0, 5)) WithTribeRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var files = new RuleExportStorage { FailWrite = failure == 3 };
            var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage()));
            UnitHostApply(rules, UnitRuleEditKind.Begin); StageSoundUnit(rules);
            IUnitSoundEditor? sound = null;
            void Held()
            {
                Equal(false, game.Editor.Status.Available); Equal(false, game.CanSaveContinuation);
                Throws<InvalidOperationException>(() => UnitHostApply(rules, UnitRuleEditKind.Cancel));
                var alias = game.UnitSoundEditor(new(files, _ => true));
                Throws<InvalidOperationException>(() => alias.Apply(SoundEdit(sound!)));
                Equal(sound!.Inspect(29), alias.Inspect(29));
            }
            sound = game.UnitSoundEditor(new(new SoundHostStorage(files, () => { Held(); if (failure == 4) { throw new InvalidOperationException("injected"); } }), _ =>
            { Held(); if (failure == 2) { throw new UnauthorizedAccessException(); } return failure != 1; }));
            var view = sound.Inspect(29)!; string path = RuleHostPath(view.ScenarioDirectory, "SOUND\\HELISHOT.WAV"); files.Files[path] = [9];
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var edit = SoundEdit(sound);
            if (failure == 4) { Throws<InvalidOperationException>(() => sound.Apply(edit)); }
            else { var result = sound.Apply(edit); Equal(true, result.Receipt.Accepted); Equal(failure == 0, result.Exported); }
            Equal(true, sound.Inspect(29)!.Revision > edit.Revision); Equal(true, rules.Inspect()!.Open);
            BytesEqual(failure == 0 ? edit.Wave!.ToArray() : new byte[] { 9 }, files.Files[path]);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            UnitHostApply(rules, UnitRuleEditKind.Cancel); Equal(true, game.Editor.Status.Available);
        });
    }
    private static void UnitSoundHostReplay()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        var files = new RuleExportStorage(); bool folder = true;
        var sound = game.UnitSoundEditor(new(files, _ => folder)); sound.Apply(new(0, 0, 29, UnitSoundSlot.Attack, null));
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage())); UnitHostApply(rules, UnitRuleEditKind.Begin); StageSoundUnit(rules);
        var first = SoundEdit(sound, 1); sound.Apply(first); var second = SoundEdit(sound, 255); sound.Apply(second);
        folder = false; Equal(false, sound.Apply(SoundEdit(sound)).Exported);
        folder = true; files.FailWrite = true; Equal(false, sound.Apply(SoundEdit(sound)).Exported);
        UnitHostApply(rules, UnitRuleEditKind.Cancel);
        var tape = RoundTripOwnerTape(recording.Capture()); files.Files.Clear();
        using (var target = new GeneratedOwnerFixture()) using (var replayed = target.Start(999)!)
        {
            var publications = new List<UnitSoundPublication>();
            SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => throw new InvalidOperationException("No external replay files"), unitSoundPublished: publications.Add);
            Equal(2, publications.Count); Equal(publications[0].Destination, publications[1].Destination);
            Equal(first.Wave, publications[0].Wave); Equal(second.Wave, publications[1].Wave); SameNativeReplayWorld(source.Loaded!, target.Loaded!);
        }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.UnitSound { Result.Exported: true });
        var original = (SinglePlayerReplayInput.UnitSound)tape.Frames[index].Input;
        foreach (var changed in new[]
        {
            original with { WorldSha256 = ReplayScript }, original with { DraftSha256 = ReplayScript },
            original with { Edit = original.Edit with { Wave = new(MakeWave(8, 1, [2, 128])) } },
            original with { Result = original.Result with { Exported = false } }, original with { Directory = null },
            original with { Directory = original.Directory! with { Path = "wrong" } }, original with { Directory = original.Directory! with { Exists = false } },
            original with { Output = original.Output with { AttemptedSha256 = ReplayScript } },
            original with { Output = original.Output with { Destination = "wrong" } },
            original with { Output = original.Output with { Reads = new([new("unused", true, null)]) } }
        })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var replayed = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, replayed, ReplayOwnerInitialization, _ => target.Storage));
        }
    }
    private static void UnitSoundHostNativeReplay()
    {
        foreach (bool fail in new[] { false, true }) WithTribeRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); using var recording = BeginFixtureNativeReplay(game);
            var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage())); UnitHostApply(rules, UnitRuleEditKind.Begin); StageSoundUnit(rules);
            var files = new RuleExportStorage { FailWrite = fail }; var sound = game.UnitSoundEditor(new(files, _ => true));
            var edit = SoundEdit(sound); Equal(!fail, sound.Apply(edit).Exported); UnitHostApply(rules, UnitRuleEditKind.Cancel);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(28u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            using var next = new LoadedOwnerFixture(); var publications = new List<UnitSoundPublication>();
            using var restored = NativeScenarioReplay.Run(document, ReplayInitialization, ReplayScript, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray()).Authorizations, ReplayBindings(document), unitSoundPublished: publications.Add);
            SameNativeReplayWorld(runtime, next.Candidate!); Equal(fail ? 0 : 1, publications.Count);
            if (!fail) { Equal(edit.Wave, publications[0].Wave); }
        });
    }
    private static void UnitSoundHostCodec()
    {
        var input = new SinglePlayerReplayInput.UnitSound(new(2, 3, -1, (UnitSoundSlot)999, new([0, 255])), new(new(false, "invalid_choice"), null),
            new("SOUND", false, false), new(new([]), null, null, null, null), ReplayScript, ReplayScript);
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(28u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes)); BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        byte[] body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 27);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        var large = input with { Edit = input.Edit with { Wave = new(new byte[2 * 1024 * 1024]) } };
        var frames = new OwnedList<SinglePlayerReplayFrame>(Enumerable.Repeat(document.Tape.Frames[0] with { Input = large }, 17));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { Frames = frames } }));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.UnitSoundInputCost(input with { Edit = input.Edit with { Wave = new(new byte[SinglePlayerReplayCodec.MaximumUnitSoundBytes + 1]) } }));
    }
    private static void UnitSoundHostBudget()
    {
        using var fixture = new GeneratedOwnerFixture(); using var game = fixture.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, maximumBytes: 65536);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var rules = game.UnitRuleEditor(new(new RuleExportStorage(), new RuleExportStorage())); UnitHostApply(rules, UnitRuleEditKind.Begin); StageSoundUnit(rules);
        var files = new RuleExportStorage(); var sound = game.UnitSoundEditor(new(files, _ => true)); _ = recorder.Capture();
        var edit = SoundEdit(sound) with { Wave = new(MakeWave(8, 1, new byte[65536])) };
        Equal(true, sound.Apply(edit).Exported); UnitHostApply(rules, UnitRuleEditKind.Cancel);
        Equal(1, files.Files.Count); Throws<InvalidOperationException>(() => recorder.Capture()); Equal(true, game.Editor.Status.Available);
    }
}
