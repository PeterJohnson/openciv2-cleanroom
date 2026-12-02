using System.Buffers.Binary;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static void WithScenarioModeOwner(string home, Action<SinglePlayerGame, SessionRuntime> run, bool customRules = false, string? saveDirectory = null)
    {
        using var fixture = new GeneratedOwnerFixture();
        fixture.Services = fixture.Services with { HomeDirectory = home, Autosave = fixture.Services.Autosave with { Directory = saveDirectory ?? home } };
        if (customRules) { fixture.Services = fixture.Services with { Bundle = CustomFortressBundle() }; }
        using var game = fixture.Start()!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        run(game, fixture.Loaded!);
    }
    private static ScenarioFolderServices NoScenarioFolders() => new(_ => throw new InvalidOperationException("Unexpected exists"),
        _ => throw new InvalidOperationException("Unexpected mkdir"), new CallbackStorage { ReplaceFile = _ => throw new InvalidOperationException("Unexpected save") });
    // S03 §7's first-time, already-cheated and outside-home branches; no implicit rollback.
    private static void ScenarioModePreparation()
    {
        WithScenarioModeOwner("HOME", (game, runtime) =>
        {
            var editor = game.ScenarioModeEditor(NoScenarioFolders());
            var initial = editor.Inspect()!; Equal(true, initial.ConfirmationRequired); Equal(initial.Home, initial.Directory);
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            Equal("editor_confirmation_required", editor.Apply(new(ScenarioModeEditKind.Prepare, initial.Revision)).Receipt.Code);
            Equal(initial, editor.Inspect()); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            var first = editor.Apply(new(ScenarioModeEditKind.Prepare, initial.Revision, true));
            Equal(true, first.Receipt.Accepted); Equal(true, first.FolderRequired);
            Equal(true, runtime.World.Globals.GameOptions.CheatMode); Equal(true, runtime.World.Globals.Status.Cheated); Equal(false, runtime.World.Globals.Status.Scenario);
            // Cancelling is discarding a frontend draft. The accepted prefix survives an independent native restore.
            var saved = RoundTripSingleOwner(game.CaptureNativeOwner());
            WithRestoredOrdinaryOwner(saved, (restored, target) =>
            { SameNativeReplayWorld(runtime, target); Equal(editor.Inspect(), restored.Game.ScenarioModeEditor(NoScenarioFolders()).Inspect()); });
            Equal("stale_target", editor.Apply(new(ScenarioModeEditKind.Folder, initial.Revision, Folder: "NAME")).Receipt.Code);
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode)).Accepted);
            Equal(false, runtime.World.Globals.GameOptions.CheatMode);
            var current = editor.Inspect()!;
            var second = editor.Apply(new(ScenarioModeEditKind.Prepare, current.Revision));
            Equal(true, second.FolderRequired); Equal(current, editor.Inspect()); Equal(false, runtime.World.Globals.GameOptions.CheatMode);
            foreach (var bad in new[] { new ScenarioModeEdit((ScenarioModeEditKind)255, current.Revision),
                new(ScenarioModeEditKind.Prepare, current.Revision, Folder: "BAD"), new(ScenarioModeEditKind.Folder, current.Revision, true, "BAD") })
                Equal("invalid_edit", editor.Apply(bad).Receipt.Code);
            var pending = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
            Equal(null, editor.Inspect()); Equal("editor_busy", editor.Apply(new(ScenarioModeEditKind.Prepare, current.Revision)).Receipt.Code);
            Equal(true, game.Player.Cancel(pending).Accepted); Equal(true, game.AdvanceOne());
            Equal(false, game.Player.Commands().Any(c => c.Name.Contains("scenario-mode", StringComparison.Ordinal)));
        });
        using var loaded = new LoadedOwnerFixture(); loaded.Services = loaded.Services with { HomeDirectory = "c:\\saves" };
        using var owner = loaded.Load().Game!;
        OwnedCommand(owner, SinglePlayerSession.Advance); OwnedCommand(owner, SinglePlayerSession.Advance);
        var mode = owner.ScenarioModeEditor(NoScenarioFolders()); var entry = mode.Inspect()!;
        Equal(true, string.Equals(entry.Home, entry.Directory, StringComparison.OrdinalIgnoreCase)); Equal(false, entry.Home == entry.Directory);
        Equal(false, mode.Apply(new(ScenarioModeEditKind.Prepare, entry.Revision, true)).FolderRequired);
        Equal(true, loaded.Candidate!.World.Globals.Status.Scenario);
        var parameters = loaded.Candidate.World.Scenario;
        Equal(true, mode.Apply(new(ScenarioModeEditKind.Prepare, mode.Inspect()!.Revision)).Receipt.Accepted);
        Equal(false, loaded.Candidate.World.Globals.Status.Scenario); Equal(parameters, loaded.Candidate.World.Scenario);
        Equal(true, loaded.Candidate.World.Globals.GameOptions.CheatMode); Equal(true, loaded.Candidate.World.Globals.Status.Cheated);
    }
    private static void ScenarioModeFolders()
    {
        foreach (bool alreadyCheated in new[] { false, true })
            foreach (int failure in Enumerable.Range(0, 6))
                WithScenarioModeOwner("HOME", (game, runtime) =>
                {
                    if (alreadyCheated) { game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); game.Editor.Apply(new(WorldEditKind.ToggleMode)); }
                    var trace = new List<string>(); var bytes = new List<byte>();
                    var editor = game.ScenarioModeEditor(new(path => { trace.Add("exists:" + path); return false; }, path =>
                    {
                        trace.Add("mkdir:" + path);
                        Equal(!alreadyCheated, runtime.World.Globals.GameOptions.CheatMode);
                        return failure != (path.EndsWith("SOUND", StringComparison.Ordinal) ? 2 : 1);
                    }, new CallbackStorage
                    {
                        ReplaceFile = path =>
                    {
                        trace.Add("save:" + path); Equal(!alreadyCheated, runtime.World.Globals.GameOptions.CheatMode);
                        return failure == 3 ? null : new CallbackOutput(data => { bytes.AddRange(data.ToArray()); return failure != 4; }, () => failure != 5);
                    }
                    }));
                    Equal(true, editor.Apply(new(ScenarioModeEditKind.Prepare, editor.Inspect()!.Revision, true)).FolderRequired);
                    var gameplay = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
                    var previewState = editor.Inspect()!;
                    byte[] previewWorld = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    var preview = editor.PreviewFolder(new(ScenarioModeEditKind.Folder, previewState.Revision, Folder: "ab_19"));
                    Equal("HOME\\SCENARIO\\AB_19", preview!.Directory); Equal(0, preview.ClassicWaves.Count);
                    Equal(null, editor.PreviewFolder(new(ScenarioModeEditKind.Folder, previewState.Revision - 1, Folder: "ab_19")));
                    Equal(null, editor.PreviewFolder(new(ScenarioModeEditKind.Folder, previewState.Revision, Folder: "../bad")));
                    Equal(0, trace.Count); Equal(previewState, editor.Inspect());
                    BytesEqual(previewWorld, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                    var result = editor.Apply(new(ScenarioModeEditKind.Folder, editor.Inspect()!.Revision, Folder: "ab_19"));
                    Equal(true, result.Receipt.Accepted); Equal(false, result.FolderRequired);
                    Equal(failure == 0 ? "" : "scenario_folder_output_failed", result.Receipt.Code);
                    Sequence(new[] { "exists:HOME\\SCENARIO\\AB_19", "mkdir:HOME\\SCENARIO\\AB_19", "mkdir:HOME\\SCENARIO\\AB_19\\SOUND", "save:HOME\\SCENARIO\\AB_19\\AB_19.SCN" }, trace);
                    Equal("HOME\\SCENARIO\\AB_19", editor.Inspect()!.Directory);
                    Equal(true, runtime.World.Globals.Status.Scenario); Equal(true, runtime.World.Globals.GameOptions.CheatMode);
                    Equal(true, runtime.World.Globals.Status.ScenarioExport);
                    Equal(gameplay, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
                    if (failure is < 3) Equal(null, ClassicFiles.DecodeStoredSave(bytes.ToArray()).Events);
                    var saved = RoundTripSingleOwner(game.CaptureNativeOwner());
                    WithRestoredOrdinaryOwner(saved, (restored, target) =>
                    { SameNativeReplayWorld(runtime, target); Equal(editor.Inspect(), restored.Game.ScenarioModeEditor(NoScenarioFolders()).Inspect()); });
                    int calls = trace.Count;
                    editor.Apply(new(ScenarioModeEditKind.Prepare, editor.Inspect()!.Revision));
                    Equal(false, runtime.World.Globals.Status.Scenario); Equal(calls, trace.Count);
                    editor.Apply(new(ScenarioModeEditKind.Prepare, editor.Inspect()!.Revision));
                    Equal(true, runtime.World.Globals.Status.Scenario); Equal(calls, trace.Count);
                });
        WithScenarioModeOwner("HOME", (game, runtime) =>
        {
            int exists = 0;
            var mode = game.ScenarioModeEditor(new(_ => { ++exists; return true; }, _ => throw new InvalidOperationException(), new CallbackStorage()));
            mode.Apply(new(ScenarioModeEditKind.Prepare, mode.Inspect()!.Revision, true));
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            foreach (string name in new[] { "", "123456789", ".", "x/y", "x\\y", "space x", "é", "\0", ":", "*", "?", "[", "]" })
                Equal("invalid_folder", mode.Apply(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: name)).Receipt.Code);
            Equal(0, exists);
            foreach (char c in "az09!#$%&'()-@^_`{}~")
                Equal("folder_exists", mode.Apply(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: c.ToString())).Receipt.Code);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal("HOME", mode.Inspect()!.Directory);
        });
    }
    private static void ScenarioModeReplay()
    {
        foreach (int failure in Enumerable.Range(0, 4))
        {
            using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
            var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
            OwnedCommand(game, SinglePlayerSession.Advance);
            var mode = game.ScenarioModeEditor(new(_ => false, _ => failure != 1, new CallbackStorage
            {
                ReplaceFile = _ => failure == 2 ? null
                : new CallbackOutput(_ => true, () => failure != 3)
            }));
            mode.Apply(new(ScenarioModeEditKind.Prepare, mode.Inspect()!.Revision, true));
            mode.Apply(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: "bad/name"));
            mode.Apply(new(ScenarioModeEditKind.Folder, mode.Inspect()!.Revision, Folder: "Replay"));
            mode.Apply(new(ScenarioModeEditKind.Prepare, mode.Inspect()!.Revision));
            var tape = RoundTripOwnerTape(recording.Capture());
            using var target = new GeneratedOwnerFixture(); using var replayed = target.Start(999)!;
            SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => throw new InvalidOperationException("No filesystem during folder replay"));
            SameNativeReplayWorld(source.Loaded!, target.Loaded!); Equal(mode.Inspect(), replayed.ScenarioModeEditor(NoScenarioFolders()).Inspect());
            int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.ScenarioMode { Output.SaveStatus: not null });
            var input = (SinglePlayerReplayInput.ScenarioMode)tape.Frames[index].Input;
            foreach (var invalid in new[] { input with { FilesSha256 = ReplayScript }, input with { WorldSha256 = ReplayScript },
                input with { Result = input.Result with { FolderRequired = true } }, input with { Output = input.Output with { AttemptedSha256 = ReplayScript } } })
            {
                using var other = new GeneratedOwnerFixture(); using var wrong = other.Start(998)!;
                var changed = tape with { Frames = new(tape.Frames.Select((f, i) => i == index ? f with { Input = invalid } : f)) };
                Throws<InvalidDataException>(() => SinglePlayerReplay.Run(changed, wrong, ReplayOwnerInitialization, _ => throw new InvalidOperationException()));
            }
        }
    }
    private static void ScenarioModeCodec()
    {
        var mode = new SinglePlayerReplayInput.ScenarioMode(new((ScenarioModeEditKind)(-123), 7, true, "bad\0text"), new(new(false, "invalid_edit"), false),
            new(null, null, null, null, null), ReplayScript, ReplayInitialization);
        var doc = CodecDocument(mode); var first = doc.Tape.Frames[0];
        doc = doc with
        {
            Tape = doc.Tape with
            {
                RulesSha256 = ReplayScript,
                Frames = new([first,
            first with { Input = new SinglePlayerReplayInput.Save("x.SAV", ReplaySaveStatus.Output, null) },
            first with { Input = new SinglePlayerReplayInput.CivilizationEditor(new(CivilizationWorldEditKind.Treasury, 0, new(1), 3), new(true, ""), ReplayScript, ReplayScript) }])
            }
        };
        byte[] bytes = SinglePlayerReplayCodec.Encode(doc); Equal(16u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(doc, SinglePlayerReplayCodec.Decode(bytes));
        foreach (uint version in Enumerable.Range(7, 9).Select(v => (uint)v))
        {
            var bad = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(bad.AsSpan(8), version);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(bad)));
        }
    }
}
