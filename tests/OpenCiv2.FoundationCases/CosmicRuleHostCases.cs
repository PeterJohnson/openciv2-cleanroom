using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CosmicRuleResult CosmicHostApply(ICosmicRuleEditor port, CosmicRuleEditKind kind,
        CosmicRuleParameter? parameter = null, int? value = null, string? language = null)
    {
        var view = port.Inspect()!;
        return port.Apply(new(kind, view.Revision, kind == CosmicRuleEditKind.Begin ? 0 : view.Session, parameter, value, language));
    }
    private static void CosmicHostSource(SinglePlayerGame game, RuleExportStorage storage, string language = "TXT", int descriptions = 22)
    {
        var context = game.ScenarioModeEditor(NoScenarioFolders()).Inspect()!;
        byte[] rules = [.. CosmicDraftResource(), .. "\r\n@NEXT\r\nKeep\r\n"u8];
        storage.Files[RuleHostPath(context.Home, "RULES." + language)] = rules;
        storage.Files[RuleHostPath(context.Directory, "RULES." + language)] = rules;
        storage.Files[RuleHostPath(context.Home, "DEBUG." + language)] = CosmicDescriptions(descriptions);
    }
    private sealed class CosmicHostObservedStorage(RuleExportStorage inner, Action<string> observe) : IExportFileStorage
    {
        public byte[]? ReadAll(string path) { observe("read"); return inner.ReadAll(path); }
        public void ReplaceAll(string path, ReadOnlySpan<byte> bytes) { observe("write"); inner.ReplaceAll(path, bytes); }
        public void ReplaceWithBackup(string path, string backup, ReadOnlySpan<byte> bytes) { observe("write"); inner.ReplaceWithBackup(path, backup, bytes); }
    }
    private static void CosmicRuleHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithTribeRuleOwner(ordinary, (game, runtime, _) =>
        {
            var storage = new RuleExportStorage(); var port = game.CosmicRuleEditor(new(storage));
            Equal(null, port.Inspect()); Equal("editor_disabled", port.Apply(new(CosmicRuleEditKind.Begin, 0)).Receipt.Code);
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var initial = port.Inspect()!;
            Equal(0, initial.Rows.Count); Equal(0, storage.Calls.Count);
            Equal("stale_target", port.Apply(new(CosmicRuleEditKind.Begin, initial.Revision - 1)).Receipt.Code);
            foreach (string language in new[] { "", "BAK", "TMP", "../TXT" })
            { Equal("invalid_language", CosmicHostApply(port, CosmicRuleEditKind.Begin, language: language).Receipt.Code); }
            Equal("invalid_edit", CosmicHostApply(port, CosmicRuleEditKind.Begin, CosmicRuleParameter.FoodBoxRows, 7).Receipt.Code);
            var terrain = game.TerrainRuleEditor(new(storage)); TerrainHostApply(terrain, TerrainRuleEditKind.Begin);
            Equal(null, port.Inspect()); Equal("editor_busy", port.Apply(new(CosmicRuleEditKind.Begin, terrain.Inspect()!.Revision)).Receipt.Code);
            TerrainHostApply(terrain, TerrainRuleEditKind.Cancel); CosmicHostSource(game, storage);
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            Equal(true, CosmicHostApply(port, CosmicRuleEditKind.Begin).Receipt.Accepted); var opened = port.Inspect()!;
            Equal(22, opened.Rows.Count); Equal(false, game.Editor.Status.Available); Equal(false, game.CanSaveContinuation);
            Equal(false, game.AdvanceOne()); Equal("editor_busy", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
            Throws<InvalidOperationException>(game.RequestStop); Throws<InvalidOperationException>(() => game.SaveClassic("blocked.SAV", new CallbackStorage()));
            Equal("editor_busy", terrain.Apply(new(TerrainRuleEditKind.Begin, opened.Revision)).Receipt.Code);
            Equal("editor_busy", game.TribeRuleEditor(new(storage, storage)).Apply(new(TribeRuleEditKind.Begin, opened.Revision)).Receipt.Code);
            Equal("stale_target", port.Apply(new(CosmicRuleEditKind.Value, opened.Revision - 1, opened.Session, CosmicRuleParameter.FoodBoxRows, 7)).Receipt.Code);
            Equal("stale_editor", port.Apply(new(CosmicRuleEditKind.Cancel, opened.Revision, opened.Session + 1)).Receipt.Code);
            Equal("invalid_edit", port.Apply(new(CosmicRuleEditKind.Value, opened.Revision, opened.Session, Value: 7)).Receipt.Code);
            Equal("invalid_choice", CosmicHostApply(port, CosmicRuleEditKind.Value, (CosmicRuleParameter)999, 3).Receipt.Code);
            Equal(true, CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.FoodBoxRows, 7).Receipt.Accepted);
            var other = game.CosmicRuleEditor(new(new RuleExportStorage { FailRead = true })); Equal(port.Inspect(), other.Inspect());
            Equal(true, CosmicHostApply(other, CosmicRuleEditKind.Cancel).Receipt.Accepted); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            Equal(false, storage.Calls.Any(c => c.StartsWith("replace", StringComparison.Ordinal)));
            Equal(true, CosmicHostApply(port, CosmicRuleEditKind.Begin).Session > opened.Session);
            CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.FoodBoxRows, 9); var definitions = runtime.Process.Rules.Definitions; var saved = definitions.Snapshot();
            game.Dispose(); Equal(saved, definitions.Snapshot());
        });
    }
    private static void CosmicRuleHostLoadingFailures()
    {
        foreach (bool ordinary in new[] { false, true }) WithTribeRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var storage = new RuleExportStorage();
            var port = game.CosmicRuleEditor(new(new CosmicHostObservedStorage(storage, _ =>
            {
                Equal(false, game.Editor.Status.Available); Equal(false, game.CanSaveContinuation);
                Equal("editor_busy", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
                var alias = game.CosmicRuleEditor(new(storage));
                Throws<InvalidOperationException>(() => alias.Apply(new(CosmicRuleEditKind.Begin, 0)));
            })));
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); ulong revision = port.Inspect()!.Revision;
            Equal("rule_input_failed", CosmicHostApply(port, CosmicRuleEditKind.Begin).Receipt.Code); Equal(revision, port.Inspect()!.Revision);
            Equal(true, game.Editor.Status.Available); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            CosmicHostSource(game, storage); storage.FailRead = true;
            Equal("rule_input_failed", CosmicHostApply(port, CosmicRuleEditKind.Begin).Receipt.Code); Equal(true, game.Editor.Status.Available); storage.FailRead = false;
            foreach (string path in storage.Files.Keys.Where(p => p.Contains("DEBUG", StringComparison.Ordinal)).ToArray()) { storage.Files.Remove(path); }
            Equal("rule_input_failed", CosmicHostApply(port, CosmicRuleEditKind.Begin).Receipt.Code); Equal(true, game.Editor.Status.Available);
            CosmicHostSource(game, storage, descriptions: 2); CosmicHostApply(port, CosmicRuleEditKind.Begin);
            Equal(2, port.Inspect()!.Rows.Count(r => r.Description is not null)); Equal(22, port.Inspect()!.Rows.Count);
            Equal("invalid_choice", CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.FoodBoxRows, 7).Receipt.Code);
            Equal(true, CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.RoadMovementMultiplier, 2).Receipt.Accepted);
            CosmicHostApply(port, CosmicRuleEditKind.Cancel);
            CosmicHostSource(game, storage, descriptions: 0); CosmicHostApply(port, CosmicRuleEditKind.Begin); Equal(0, port.Inspect()!.Rows.Count(r => r.Description is not null));
            CosmicHostApply(port, CosmicRuleEditKind.Cancel);
            // Unexpected resource exceptions still release the preparation hold.
            var throwing = game.CosmicRuleEditor(new(new CosmicHostObservedStorage(storage, _ => throw new InvalidOperationException("injected"))));
            Throws<InvalidOperationException>(() => CosmicHostApply(throwing, CosmicRuleEditKind.Begin)); Equal(true, game.Editor.Status.Available);
            CosmicHostSource(game, storage);
            foreach (string path in storage.Files.Keys.Where(p => p.Contains("RULES", StringComparison.Ordinal)).ToArray())
            { storage.Files[path] = new byte[16 * 1024 * 1024 + 1]; }
            Equal("rule_input_failed", CosmicHostApply(port, CosmicRuleEditKind.Begin).Receipt.Code); Equal(true, game.Editor.Status.Available);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
        });
    }
    private static void CosmicRuleHostPublication()
    {
        foreach (bool ordinary in new[] { false, true }) foreach (int failure in Enumerable.Range(0, 4)) WithTribeRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var storage = new RuleExportStorage(); CosmicHostSource(game, storage);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
            var port = game.CosmicRuleEditor(new(new CosmicHostObservedStorage(storage, _ =>
            { Equal(false, game.Editor.Status.Available); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); })));
            CosmicHostApply(port, CosmicRuleEditKind.Begin); var files = port.Inspect()!.Files!;
            Equal(8, port.Inspect()!.Rows.Single(r => r.Parameter == CosmicRuleParameter.FoodBoxRows).Value);
            CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.RoadMovementMultiplier, int.MaxValue);
            CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.FoodBoxRows, 7);
            CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.ParadropRange, int.MinValue);
            Equal(10, port.Inspect()!.Rows[0].Value); Equal(4, port.Inspect()!.Rows[19].Value);
            storage.FailRead = failure == 1; storage.FailWrite = failure == 2;
            if (failure == 3) { foreach (string path in storage.Files.Keys.ToArray()) { storage.Files[path] = "@NO_COSMIC\r\n"u8.ToArray(); } }
            var result = CosmicHostApply(port, CosmicRuleEditKind.Finish);
            Equal(true, result.Receipt.Accepted); Equal(false, result.Open); Equal(failure == 0, result.Exported); Equal(files.Home == files.Scenario, result.HomeBackup);
            Equal(failure == 0 ? "" : "rule_output_failed", result.Receipt.Code); Equal(true, game.Editor.Status.Available);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
            if (failure == 0)
            {
                string target = RuleHostPath(files.Scenario, files.Home == files.Scenario ? "RULES.BAK" : "RULES.TXT");
                string output = ClassicText.DecodeWindows1252(storage.Files[target]);
                Equal(true, output.Contains("10      ; rule\r\n", StringComparison.Ordinal)); Equal(true, output.Contains("7       ; rule\r\n", StringComparison.Ordinal));
                // A subsequent Begin reads the resource again, rather than retaining an old draft.
                CosmicHostApply(port, CosmicRuleEditKind.Begin);
                Equal(files.Home == files.Scenario ? 3 : 10, port.Inspect()!.Rows[0].Value);
                Equal(8, port.Inspect()!.Rows[3].Value); CosmicHostApply(port, CosmicRuleEditKind.Cancel);
            }
        });
    }
    private static void CosmicRuleHostReplay()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var storage = new RuleExportStorage(); var port = game.CosmicRuleEditor(new(storage));
        Equal("rule_input_failed", CosmicHostApply(port, CosmicRuleEditKind.Begin).Receipt.Code);
        CosmicHostSource(game, storage); CosmicHostApply(port, CosmicRuleEditKind.Begin); CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.FoodBoxRows, 7); CosmicHostApply(port, CosmicRuleEditKind.Cancel);
        var terrain = game.TerrainRuleEditor(new(storage)); TerrainHostApply(terrain, TerrainRuleEditKind.Begin); TerrainHostApply(terrain, TerrainRuleEditKind.Cancel);
        CosmicHostApply(port, CosmicRuleEditKind.Begin); CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.SpaceshipMassThrustParadigm, int.MaxValue);
        Equal(true, CosmicHostApply(port, CosmicRuleEditKind.Finish).Exported);
        CosmicHostApply(port, CosmicRuleEditKind.Begin); storage.FailWrite = true; Equal(false, CosmicHostApply(port, CosmicRuleEditKind.Finish).Exported);
        var tape = RoundTripOwnerTape(recording.Capture()); storage.Files.Clear();
        using (var target = new GeneratedOwnerFixture()) using (var restored = target.Start(999)!)
        { SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => throw new Exception("No external replay files")); SameNativeReplayWorld(source.Loaded!, target.Loaded!); }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.CosmicRules { Edit.Kind: CosmicRuleEditKind.Begin, Result.Receipt.Accepted: true });
        var input = (SinglePlayerReplayInput.CosmicRules)tape.Frames[index].Input;
        foreach (var changed in new[] { input with { WorldSha256 = ReplayScript }, input with { DraftSha256 = ReplayScript },
            input with { Result = input.Result with { Open = false } }, input with { Output = input.Output with { Reads = new([]) } } })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var restored = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, restored, ReplayOwnerInitialization, _ => target.Storage));
        }
    }
    private static void CosmicRuleHostNativeReplay()
    {
        foreach (bool failure in new[] { false, true }) WithTribeRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); using var recording = BeginFixtureNativeReplay(game);
            var storage = new RuleExportStorage { FailWrite = failure }; CosmicHostSource(game, storage); var port = game.CosmicRuleEditor(new(storage));
            CosmicHostApply(port, CosmicRuleEditKind.Begin); CosmicHostApply(port, CosmicRuleEditKind.Value, CosmicRuleParameter.TechnologyCostParadigm, 3);
            Equal(!failure, CosmicHostApply(port, CosmicRuleEditKind.Finish).Exported);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(27u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
            int index = Enumerable.Range(0, document.Replay.Tape.Frames.Count).First(i => document.Replay.Tape.Frames[i].Input is SinglePlayerReplayInput.CosmicRules { Output.WriteSucceeded: not null });
            var original = (SinglePlayerReplayInput.CosmicRules)document.Replay.Tape.Frames[index].Input;
            var frames = document.Replay.Tape.Frames.ToArray(); frames[index] = frames[index] with { Input = original with { Output = original.Output with { AttemptedSha256 = ReplayScript } } };
            var corrupt = document with { Replay = document.Replay with { Tape = document.Replay.Tape with { Frames = new(frames) } } };
            Throws<InvalidDataException>(() => WithReplayedNativeScenario(corrupt, (_, _) => { }));
        });
    }
    private static void CosmicRuleHostCodec()
    {
        var output = new RuleFileOutput(new(Enumerable.Repeat(new RuleFileRead("source", true, new([0, 255])), 8)), false, "dest", null, ReplayScript);
        var input = new SinglePlayerReplayInput.CosmicRules(new((CosmicRuleEditKind)999, 2, 3, (CosmicRuleParameter)999, int.MinValue, "BAD"),
            new(new(false, "invalid_edit"), 3, true, false, true), output, ReplayScript, ReplayScript);
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(27u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes)); BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 26); Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.CosmicRuleInputCost(input with { Output = output with { Reads = new(Enumerable.Repeat(output.Reads[0], 9)) } }));
        var large = input with { Output = output with { Reads = new([new("source", true, new(new byte[2 * 1024 * 1024]))]) } };
        var frames = new OwnedList<SinglePlayerReplayFrame>(Enumerable.Repeat(document.Tape.Frames[0] with { Input = large }, 17));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { Frames = frames } }));
    }
    private static void CosmicRuleHostLanguageAndBudget()
    {
        using var fixture = new LoadedOwnerFixture(); var original = fixture.Services.Input;
        fixture.Services = fixture.Services with { Input = (runtime, files) => { var input = original(runtime, files); files.Text.Extension = "FRE"; return input; } };
        using var game = fixture.Load().Game!; OwnedCommand(game, SinglePlayerSession.Advance); OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var runtime = fixture.Candidate!; runtime.Process.Rules.Definitions.Cosmic = runtime.Process.Rules.Definitions.Cosmic with { RoadMovementMultiplier = 255, FoodBoxRows = 11 };
        var storage = new RuleExportStorage(); CosmicHostSource(game, storage, "FRE"); var port = game.CosmicRuleEditor(new(storage));
        CosmicHostApply(port, CosmicRuleEditKind.Begin); Equal("FRE", port.Inspect()!.Files!.Language); Equal(255, port.Inspect()!.Rows[0].Saved); Equal(11, port.Inspect()!.Rows[3].Saved);
        CosmicHostApply(port, CosmicRuleEditKind.Finish); Equal(255, runtime.Process.Rules.Definitions.Cosmic.RoadMovementMultiplier);
        Equal(true, storage.Calls.All(c => c.EndsWith(".FRE", StringComparison.Ordinal) || c.EndsWith(".BAK", StringComparison.Ordinal)));
        using var generated = new GeneratedOwnerFixture(); using var owner = generated.Start()!;
        var recorder = owner.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, maximumBytes: 65536);
        OwnedCommand(owner, SinglePlayerSession.Advance); owner.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var resources = new RuleExportStorage(); CosmicHostSource(owner, resources);
        _ = recorder.Capture();
        foreach (string path in resources.Files.Keys.Where(p => p.Contains("DEBUG", StringComparison.Ordinal)).ToArray())
        { resources.Files[path] = [.. resources.Files[path], .. new byte[65536]]; }
        // Even a cancelled draft retains its external resource reads in the tape budget.
        var editor = owner.CosmicRuleEditor(new(resources)); CosmicHostApply(editor, CosmicRuleEditKind.Begin); CosmicHostApply(editor, CosmicRuleEditKind.Cancel);
        Throws<InvalidOperationException>(() => recorder.Capture());
    }
}
