using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void WithTribeRuleOwner(bool ordinary, Action<SinglePlayerGame, SessionRuntime, MapPoint> run)
    {
        if (ordinary) { WithUnitEditorOwner(true, run); return; }
        // Resume a native scenario from a distinct directory so CITY output is exercised.
        using var source = new LoadedOwnerFixture(); using var initial = StartNativeOwner(source, NativeOwnerSelection(source, []));
        OwnedCommand(initial, SinglePlayerSession.Advance);
        Equal(CoreSaveStatus.Success, initial.SaveContinuation("initial.oc2save", source.Source.Storage));
        using var target = new LoadedOwnerFixture(); using var game = ResumeNativeOwner(target, source.Source.Files["initial.oc2save"], []);
        OwnedCommand(game, SinglePlayerSession.Advance); OwnedCommand(game, SinglePlayerSession.Advance);
        run(game, target.Candidate!, default);
    }
    private static TribeRuleResult TribeHostApply(ITribeRuleEditor port, TribeRuleEditKind kind,
        int row = 0, TribeRuleValues? fields = null, string? name = null)
    {
        var view = port.Inspect()!;
        return port.Apply(new(kind, view.Revision, kind == TribeRuleEditKind.Begin ? 0 : view.Session, row, fields, name));
    }
    private static void TribeHostSource(ITribeRuleEditor port, RuleExportStorage rules, RuleExportStorage city, SessionRuntime runtime)
    {
        var files = port.Inspect()!.Files!;
        rules.Files[RuleHostPath(files.Home, "RULES." + files.Language)] = TribeRuleSource();
        rules.Files[RuleHostPath(files.Scenario, "RULES." + files.Language)] = TribeRuleSource();
        var names = new Core.TribeRuleEditor(runtime.World, runtime.Process.Rules).CityNames();
        city.Files[RuleHostPath(files.Scenario, "CITY." + files.Language)] = ByteText("@" + names[0].Before + "_tail\r\nCity\r\n@STOP\r\n");
    }
    private static void TribeRuleHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithTribeRuleOwner(ordinary, (game, runtime, _) =>
        {
            var rules = new RuleExportStorage(); var city = new RuleExportStorage(); var port = game.TribeRuleEditor(new(rules, city));
            Equal(null, port.Inspect()); Equal("editor_disabled", port.Apply(new(TribeRuleEditKind.Begin, 0)).Receipt.Code);
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var initial = port.Inspect()!;
            Equal("stale_target", port.Apply(new(TribeRuleEditKind.Begin, initial.Revision - 1)).Receipt.Code);
            foreach (var language in new[] { "", "BAK", "TMP", "../TXT" })
            { Equal("invalid_language", port.Apply(new(TribeRuleEditKind.Begin, initial.Revision, Language: language)).Receipt.Code); }
            var terrain = game.TerrainRuleEditor(new(rules)); TerrainHostApply(terrain, TerrainRuleEditKind.Begin);
            Equal(null, port.Inspect()); Equal("editor_busy", port.Apply(new(TribeRuleEditKind.Begin, terrain.Inspect()!.Revision)).Receipt.Code);
            TerrainHostApply(terrain, TerrainRuleEditKind.Cancel);
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            Equal(true, TribeHostApply(port, TribeRuleEditKind.Begin).Receipt.Accepted); var opened = port.Inspect()!;
            Equal(21, opened.Rows.Count); Equal(7, opened.Governments.Count); Equal(16, opened.Commodities.Count);
            Equal(false, game.Editor.Status.Available); Equal(false, game.CanSaveContinuation);
            Equal(false, ordinary ? game.CanCaptureNativeOwner : game.CanCaptureNativeScenarioOwner);
            Equal("editor_busy", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
            Equal(false, game.AdvanceOne()); Throws<InvalidOperationException>(game.RequestStop);
            Throws<InvalidOperationException>(() => game.SaveClassic("blocked.SAV", new CallbackStorage()));
            Equal("editor_busy", terrain.Apply(new(TerrainRuleEditKind.Begin, opened.Revision)).Receipt.Code);
            Equal("editor_busy", game.AdvanceRuleEditor(new(rules)).Apply(new(AdvanceRuleEditKind.Begin, opened.Revision)).Receipt.Code);
            Equal("editor_busy", game.UnitRuleEditor(new(rules, city)).Apply(new(UnitRuleEditKind.Begin, opened.Revision)).Receipt.Code);
            Equal("editor_busy", game.EventEditor(new(_ => true, new EventExportStorage())).Apply(new(EventWorldEditKind.Begin, opened.Revision)).Receipt.Code);
            Equal("stale_target", port.Apply(new(TribeRuleEditKind.RenameGovernment, opened.Revision - 1, opened.Session, Name: "Old")).Receipt.Code);
            Equal("stale_editor", port.Apply(new(TribeRuleEditKind.Cancel, opened.Revision, opened.Session + 1)).Receipt.Code);
            Equal("invalid_edit", port.Apply(new(TribeRuleEditKind.Cancel, opened.Revision, opened.Session, Name: "unused")).Receipt.Code);
            foreach (var value in new[] { new TribeRuleValues(65536, 0, 1, 2), new(-1, 0, 1, 2), new(0, 3, 1, 2), new(0, 0, -1, 2), new(0, 0, 1, int.MaxValue) })
            { Equal("invalid_choice", TribeHostApply(port, TribeRuleEditKind.Fields, fields: value).Receipt.Code); }
            Equal("invalid_choice", TribeHostApply(port, TribeRuleEditKind.Fields, 21, new(0, 0, 0, 0)).Receipt.Code);
            Equal("invalid_choice", TribeHostApply(port, TribeRuleEditKind.RenameGovernment, 7, name: "Bad").Receipt.Code);
            Equal("invalid_choice", TribeHostApply(port, TribeRuleEditKind.RenameTitle, 14, name: "Bad").Receipt.Code);
            Equal("invalid_choice", TribeHostApply(port, TribeRuleEditKind.RenameCommodity, -1, name: "Bad").Receipt.Code);
            TribeHostApply(port, TribeRuleEditKind.RenameTitle, 13, name: "Discarded");
            var other = game.TribeRuleEditor(new(new RuleExportStorage { FailRead = true }, city)); Equal(port.Inspect(), other.Inspect());
            Equal(true, TribeHostApply(other, TribeRuleEditKind.Cancel).Receipt.Accepted);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(0, rules.Calls.Count); Equal(0, city.Calls.Count);
            Equal(true, TribeHostApply(port, TribeRuleEditKind.Begin).Session > opened.Session);
            TribeHostApply(port, TribeRuleEditKind.RenameGovernment, name: "Discarded");
            var definitions = runtime.Process.Rules.Definitions; var snapshot = definitions.Snapshot(); game.Dispose(); Equal(snapshot, definitions.Snapshot());
        });
    }
    private static void TribeRuleHostPublication()
    {
        foreach (bool ordinary in new[] { false, true }) foreach (int failure in Enumerable.Range(0, 4)) WithTribeRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var rules = new RuleExportStorage { FailWrite = (failure & 1) != 0 }; var city = new RuleExportStorage { FailWrite = (failure & 2) != 0 };
            var port = game.TribeRuleEditor(new(rules, city)); TribeHostApply(port, TribeRuleEditKind.Begin); TribeHostSource(port, rules, city, runtime);
            var opened = port.Inspect()!; bool home = opened.Files!.Scenario == opened.Files.Home;
            var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
            var before = runtime.Process.Rules.Definitions.Snapshot(); var names = runtime.Process.Rules.Leaders[0].Snapshot();
            for (int i = 0; i < 21; ++i) { Equal(true, TribeHostApply(port, TribeRuleEditKind.Fields, i, new(i % 4, i % 3, (i + 1) % 3, (i + 2) % 3)).Receipt.Accepted); }
            TribeHostApply(port, TribeRuleEditKind.RenameGovernment, 0, name: "New govt"); TribeHostApply(port, TribeRuleEditKind.RenameTitle, 13, name: "New female"); TribeHostApply(port, TribeRuleEditKind.RenameCommodity, 15, name: "Goods");
            Equal(before, runtime.Process.Rules.Definitions.Snapshot());
            var result = TribeHostApply(port, TribeRuleEditKind.Finish);
            Equal(true, result.Receipt.Accepted); Equal(false, result.Open); Equal(home, result.HomeBackup); Equal(!rules.FailWrite, result.Exported);
            Equal(home ? CityNameOutput.HomeSkipped : city.FailWrite ? CityNameOutput.Failed : CityNameOutput.Written, result.CityOutput);
            Equal("New govt", runtime.Process.Rules.Definitions.Governments[0].Identity.Name); Equal("New female", runtime.Process.Rules.Definitions.Governments[6].Titles.Female);
            Equal("Goods", runtime.Process.Rules.Definitions.Commodities[15].Name); Equal(before.Tribes, runtime.Process.Rules.Definitions.Snapshot().Tribes);
            Equal(names.Plural, runtime.Process.Rules.Leaders[0].Plural); Equal(names.Titles, runtime.Process.Rules.Leaders[0].Snapshot().Titles);
            for (int i = 0; i < 21; ++i)
            { Equal((short)(i % 4), runtime.Process.Rules.Leaders[i].CityStyle); Equal((sbyte)(i % 3 - 1), runtime.Process.Rules.Leaders[i].Attack); }
            Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture()); Equal(true, game.Editor.Status.Available);
            if (result.Exported == true)
            {
                string destination = RuleHostPath(home ? opened.Files.Home : opened.Files.Scenario, home ? "RULES.BAK" : "RULES." + opened.Files.Language);
                Equal(true, ClassicText.DecodeWindows1252(rules.Files[destination]).Contains("New govt", StringComparison.Ordinal));
            }
        });
    }
    private sealed class TribeOrderStorage(RuleExportStorage inner, Action<string> observe) : IExportFileStorage
    {
        public byte[]? ReadAll(string path) { observe("read"); return inner.ReadAll(path); }
        public void ReplaceAll(string path, ReadOnlySpan<byte> bytes) { observe("write"); inner.ReplaceAll(path, bytes); }
        public void ReplaceWithBackup(string path, string backup, ReadOnlySpan<byte> bytes) { observe("write"); inner.ReplaceWithBackup(path, backup, bytes); }
    }
    private static void TribeRuleHostOrdering()
    {
        foreach (int failure in Enumerable.Range(0, 5)) WithTribeRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var rules = new RuleExportStorage(); var city = new RuleExportStorage { FailRead = failure == 1, FailWrite = failure == 2 };
            var before = runtime.Process.Rules.Definitions.Snapshot(); List<string> calls = [];
            var port = game.TribeRuleEditor(new(new TribeOrderStorage(rules, step => { calls.Add("rules." + step); Equal("Accepted", runtime.Process.Rules.Definitions.Governments[0].Identity.Name); }),
                new TribeOrderStorage(city, step => { calls.Add("city." + step); Equal(before, runtime.Process.Rules.Definitions.Snapshot()); })));
            TribeHostApply(port, TribeRuleEditKind.Begin); TribeHostSource(port, rules, city, runtime); Equal(false, port.Inspect()!.Files!.Scenario == port.Inspect()!.Files!.Home);
            if (failure == 3) { city.Files.Clear(); }
            if (failure == 4) { rules.FailRead = true; }
            TribeHostApply(port, TribeRuleEditKind.RenameGovernment, name: "Accepted");
            var result = TribeHostApply(port, TribeRuleEditKind.Finish);
            Equal(true, result.Receipt.Accepted); Equal(failure != 4, result.Exported);
            Equal(failure is 1 or 2 ? CityNameOutput.Failed : failure == 3 ? CityNameOutput.Absent : CityNameOutput.Written, result.CityOutput);
            Equal("city.read", calls[0]); Equal(true, calls.IndexOf("rules.read") > 0);
            Equal("Accepted", runtime.Process.Rules.Definitions.Governments[0].Identity.Name);
        });
    }
    private static void TribeRuleHostContinuation()
    {
        foreach (bool ordinary in new[] { false, true }) WithTribeRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var rules = new RuleExportStorage { FailWrite = true }; var port = game.TribeRuleEditor(new(rules, rules));
            runtime.Process.Rules.Leaders[20].CityStyle = short.MinValue;
            TribeHostApply(port, TribeRuleEditKind.Begin); TribeHostSource(port, rules, rules, runtime);
            Equal(short.MinValue, port.Inspect()!.Rows[20].Fields.CityStyle);
            TribeHostApply(port, TribeRuleEditKind.Fields, 0, new(3, 2, 0, 1)); TribeHostApply(port, TribeRuleEditKind.RenameGovernment, name: "Saved 世界");
            Equal(false, TribeHostApply(port, TribeRuleEditKind.Finish).Exported);
            var expected = TribeRuleState.Capture(runtime.Process.Rules); var definitions = runtime.Process.Rules.Definitions.Snapshot();
            RestoreControlOwner(game, ordinary, (_, target) => { Equal(expected, TribeRuleState.Capture(target.Process.Rules)); Equal(definitions, target.Process.Rules.Definitions.Snapshot()); });
            using var bytes = new MemoryStream(); var storage = new CallbackStorage { ReplaceFile = _ => new CallbackOutput(b => { bytes.Write(b); return true; }, () => true) };
            Equal(CoreSaveStatus.Success, game.SaveContinuation("tribes.oc2save", storage));
            using var target = new LoadedOwnerFixture(); using var restored = ordinary ? LoadRuleCandidate(target, bytes.ToArray()) : ResumeNativeOwner(target, bytes.ToArray(), []);
            Equal(expected, TribeRuleState.Capture(target.Candidate!.Process.Rules)); Equal(definitions, target.Candidate.Process.Rules.Definitions.Snapshot());
        });
    }
    private static void TribeRuleHostReplay()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var rules = new RuleExportStorage(); var city = new RuleExportStorage(); var port = game.TribeRuleEditor(new(rules, city));
        TribeHostApply(port, TribeRuleEditKind.Begin); TribeHostApply(port, TribeRuleEditKind.RenameTitle, 0, name: "Discarded"); TribeHostApply(port, TribeRuleEditKind.Cancel);
        var advance = game.AdvanceRuleEditor(new(rules)); RuleHostApply(advance, AdvanceRuleEditKind.Begin); RuleHostSource(advance, rules); RuleHostApply(advance, AdvanceRuleEditKind.Finish);
        TribeHostApply(port, TribeRuleEditKind.Begin); TribeHostSource(port, rules, city, source.Loaded!);
        TribeHostApply(port, TribeRuleEditKind.Fields, 20, new(3, 2, 1, 0)); TribeHostApply(port, TribeRuleEditKind.RenameCommodity, 15, name: "Goods");
        Equal(true, TribeHostApply(port, TribeRuleEditKind.Finish).Exported);
        TribeHostApply(port, TribeRuleEditKind.Begin); TribeHostApply(port, TribeRuleEditKind.RenameGovernment, name: "Retained"); rules.FailWrite = true;
        Equal(false, TribeHostApply(port, TribeRuleEditKind.Finish).Exported);
        var tape = RoundTripOwnerTape(recording.Capture()); rules.Files.Clear(); city.Files.Clear();
        using (var target = new GeneratedOwnerFixture()) using (var restored = target.Start(999)!)
        { SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => throw new Exception("No external files during replay")); SameNativeReplayWorld(source.Loaded!, target.Loaded!); }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.TribeRules { Output.WriteSucceeded: true });
        var original = (SinglePlayerReplayInput.TribeRules)tape.Frames[index].Input;
        foreach (var changed in new[] { original with { WorldSha256 = ReplayScript }, original with { DraftSha256 = ReplayScript },
            original with { Result = original.Result with { CityOutput = CityNameOutput.Failed } }, original with { Output = original.Output with { AttemptedSha256 = ReplayScript } },
            original with { CityOutput = original.CityOutput with { Reads = new([new("Unexpected", true, null)]) } } })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var restored = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, restored, ReplayOwnerInitialization, _ => target.Storage));
        }
    }
    private static void TribeRuleHostNativeReplay()
    {
        foreach (bool fail in new[] { false, true }) WithTribeRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); using var recording = BeginFixtureNativeReplay(game);
            var rules = new RuleExportStorage(); var city = new RuleExportStorage { FailWrite = fail }; var port = game.TribeRuleEditor(new(rules, city));
            TribeHostApply(port, TribeRuleEditKind.Begin); TribeHostSource(port, rules, city, runtime);
            TribeHostApply(port, TribeRuleEditKind.Fields, 0, new(3, 0, 1, 2)); TribeHostApply(port, TribeRuleEditKind.RenameGovernment, 1, name: "Scenario govt");
            Equal(fail ? CityNameOutput.Failed : CityNameOutput.Written, TribeHostApply(port, TribeRuleEditKind.Finish).CityOutput);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(26u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
            int index = Enumerable.Range(0, document.Replay.Tape.Frames.Count).First(i => document.Replay.Tape.Frames[i].Input is SinglePlayerReplayInput.TribeRules { CityOutput.WriteSucceeded: not null });
            var original = (SinglePlayerReplayInput.TribeRules)document.Replay.Tape.Frames[index].Input;
            foreach (var output in new[] { original.CityOutput with { AttemptedSha256 = ReplayScript }, original.CityOutput with { Reads = new([]) } })
            {
                var frames = document.Replay.Tape.Frames.ToArray(); frames[index] = frames[index] with { Input = original with { CityOutput = output } };
                var corrupt = document with { Replay = document.Replay with { Tape = document.Replay.Tape with { Frames = new(frames) } } };
                Throws<InvalidDataException>(() => WithReplayedNativeScenario(corrupt, (_, _) => { }));
            }
        });
    }
    private static void TribeRuleHostCodec()
    {
        var output = new RuleFileOutput(new([new("source", true, new([0, 255]))]), false, "dest", null, ReplayScript);
        var input = new SinglePlayerReplayInput.TribeRules(new((TribeRuleEditKind)999, 2, 3, -1, new(int.MaxValue, int.MinValue, 65535, -1), "世界", "BAD"),
            new(new(false, "invalid_edit"), 3, true, CityNameOutput.Failed, false, true), output, output, ReplayScript, ReplayScript);
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(26u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes)); BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 25); Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.TribeRuleInputCost(input with { CityOutput = output with { Reads = new(Enumerable.Repeat(output.Reads[0], 3)) } }));
        var large = input with { CityOutput = output with { Reads = new([new("source", true, new(new byte[2 * 1024 * 1024]))]) } };
        var frames = new OwnedList<SinglePlayerReplayFrame>(Enumerable.Repeat(document.Tape.Frames[0] with { Input = large }, 17));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { Frames = frames } }));
    }
    private static void TribeRuleHostLanguageAndImported()
    {
        using var fixture = new LoadedOwnerFixture(); var original = fixture.Services.Input;
        fixture.Services = fixture.Services with { Input = (runtime, files) => { var input = original(runtime, files); files.Text.Extension = "FRE"; return input; } };
        using var game = fixture.Load().Game!; OwnedCommand(game, SinglePlayerSession.Advance); OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var runtime = fixture.Candidate!; var rules = new RuleExportStorage(); var city = new RuleExportStorage(); var port = game.TribeRuleEditor(new(rules, city));
        var name = runtime.Process.Rules.Leaders[20].Plural; runtime.Process.Rules.Leaders[20].Plural = new("bad\0name");
        Equal("invalid_rules", TribeHostApply(port, TribeRuleEditKind.Begin).Receipt.Code); Equal(true, game.Editor.Status.Available);
        runtime.Process.Rules.Leaders[20].Plural = name; runtime.Process.Rules.Leaders[20].Attack = -128;
        Equal(true, TribeHostApply(port, TribeRuleEditKind.Begin).Receipt.Accepted); Equal(-127, port.Inspect()!.Rows[20].Fields.Attack);
        Equal("FRE", port.Inspect()!.Files!.Language); TribeHostSource(port, rules, city, runtime);
        Equal(true, TribeHostApply(port, TribeRuleEditKind.Finish).Exported); Equal((sbyte)-128, runtime.Process.Rules.Leaders[20].Attack);
        Equal(true, rules.Calls.Any(c => c.Contains("RULES.FRE", StringComparison.Ordinal))); Equal(true, city.Calls.Any(c => c.Contains("CITY.FRE", StringComparison.Ordinal)));
    }
}
