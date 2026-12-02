using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // The general generated-game fixture leaves terrain names blank. Use authored
    // classic-representable names for successful export cases, including omitted rows.
    private static void PrepareTerrainHostRules(SessionRuntime runtime)
    {
        var rules = runtime.Process.Rules.Definitions;
        for (int i = 0; i < RuleLimits.Terrains; ++i)
        { rules.Terrain[i] = rules.Terrain[i] with { Identity = rules.Terrain[i].Identity with { Name = "Terrain " + i } }; }
    }
    private static void WithTerrainRuleOwner(bool ordinary, Action<SinglePlayerGame, SessionRuntime, MapPoint> run)
        => WithUnitEditorOwner(ordinary, (game, runtime, point) => { PrepareTerrainHostRules(runtime); run(game, runtime, point); });
    private static TerrainRuleValues TerrainHostValues() => new(1, 2, 3, 4, 5, -2, 6, 7, 6, -1, 8, 9, 0, 10);
    private static TerrainRuleResult TerrainHostApply(ITerrainRuleEditor port, TerrainRuleEditKind kind,
        int row = 0, TerrainRuleValues? fields = null, string? name = null)
    {
        var view = port.Inspect()!;
        return port.Apply(new(kind, view.Revision, kind == TerrainRuleEditKind.Begin ? 0 : view.Session, row, fields, name));
    }
    private static void TerrainHostSource(ITerrainRuleEditor port, RuleExportStorage storage)
    {
        var files = port.Inspect()!.Files!;
        storage.Files[RuleHostPath(files.Home, "RULES." + files.Language)] = ByteText("home\r\n@TERRAIN\r\nold\r\n\r\n@OTHER\r\nkeep\r\n");
        storage.Files[RuleHostPath(files.Scenario, "RULES." + files.Language)] = ByteText("scenario\r\n@TERRAIN\r\nold\r\n\r\n@OTHER\r\nkeep\r\n");
    }
    // S04 §6 trusted admission: no player/script capability; exclusive drafts hold all other work.
    private static void TerrainRuleHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithTerrainRuleOwner(ordinary, (game, runtime, _) =>
        {
            var storage = new RuleExportStorage(); var port = game.TerrainRuleEditor(new(storage));
            Equal(null, port.Inspect());
            Equal("editor_disabled", port.Apply(new(TerrainRuleEditKind.Begin, 0)).Receipt.Code);
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var initial = port.Inspect()!;
            Equal("stale_target", port.Apply(new(TerrainRuleEditKind.Begin, initial.Revision - 1)).Receipt.Code);
            Equal("invalid_language", port.Apply(new(TerrainRuleEditKind.Begin, initial.Revision, Language: "BAK")).Receipt.Code);
            var pending = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer));
            Equal("editor_busy", port.Apply(new(TerrainRuleEditKind.Begin, initial.Revision)).Receipt.Code);
            Equal(true, game.Player.Cancel(pending.Correlation.Command).Accepted); game.AdvanceOne();
            var events = game.EventEditor(new(_ => true, new EventExportStorage()));
            Equal(true, EventHostApply(events, EventWorldEditKind.Begin).Receipt.Accepted);
            Equal(null, port.Inspect());
            Equal("editor_busy", port.Apply(new(TerrainRuleEditKind.Begin, events.Inspect()!.Revision)).Receipt.Code);
            Equal(true, EventHostApply(events, EventWorldEditKind.Cancel).Receipt.Accepted);
            var advances = game.AdvanceRuleEditor(new(new RuleExportStorage()));
            Equal(true, RuleHostApply(advances, AdvanceRuleEditKind.Begin).Receipt.Accepted);
            Equal("editor_busy", port.Apply(new(TerrainRuleEditKind.Begin, advances.Inspect()!.Revision)).Receipt.Code);
            Equal(null, port.Inspect()); RuleHostApply(advances, AdvanceRuleEditKind.Cancel);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
            Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Begin).Receipt.Accepted);
            Equal(null, advances.Inspect());
            Equal("editor_busy", advances.Apply(new(AdvanceRuleEditKind.Begin, port.Inspect()!.Revision)).Receipt.Code);
            Equal(false, game.Editor.Status.Available); Equal(false, game.CanSaveContinuation);
            Equal(false, ordinary ? game.CanCaptureNativeOwner : game.CanCaptureNativeScenarioOwner);
            Equal("editor_busy", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
            Equal(false, game.AdvanceOne()); Throws<InvalidOperationException>(game.RequestStop);
            Throws<InvalidOperationException>(() => game.SaveClassic("blocked.SAV", new CallbackStorage()));
            Equal("editor_busy", game.EventEditor(new(_ => true, new EventExportStorage())).Apply(new(EventWorldEditKind.Begin, port.Inspect()!.Revision)).Receipt.Code);
            if (!ordinary)
            {
                var scenario = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, [SessionRuntime.ScenarioMoney]));
                Equal("editor_busy", scenario.Submit(ScenarioMoneyRequest(7)).Code); game.Revoke(scenario.Identity);
            }
            var opened = port.Inspect()!;
            Equal(33, opened.Rows.Count); Equal(7, opened.Governments.Count);
            Equal(true, opened.Rows[10].BaseTerrain); Equal(false, opened.Rows[11].BaseTerrain);
            Sequence(Core.TerrainRuleEditor.SelectableRows, opened.Rows.Select((r, i) => (r, i)).Where(v => v.r.Selectable).Select(v => v.i));
            foreach (int row in new[] { -1, 13, 24, 33 })
            {
                Equal("invalid_choice", TerrainHostApply(port, TerrainRuleEditKind.Rename, row, name: "Hidden").Receipt.Code);
                Equal("invalid_choice", TerrainHostApply(port, TerrainRuleEditKind.Fields, row, TerrainHostValues()).Receipt.Code);
            }
            var units = game.UnitRuleEditor(new(storage, storage));
            Equal(null, units.Inspect()); Equal("editor_busy", units.Apply(new(UnitRuleEditKind.Begin, opened.Revision)).Receipt.Code);
            var improvements = game.ImprovementRuleEditor(new(storage));
            Equal(null, improvements.Inspect()); Equal("editor_busy", improvements.Apply(new(ImprovementRuleEditKind.Begin, opened.Revision)).Receipt.Code);
            Equal("stale_target", port.Apply(new(TerrainRuleEditKind.Rename, opened.Revision - 1, opened.Session, 1, Name: "Old")).Receipt.Code); Equal("stale_editor", port.Apply(new(TerrainRuleEditKind.Cancel, opened.Revision, opened.Session + 1)).Receipt.Code);
            Equal("invalid_edit", port.Apply(new(TerrainRuleEditKind.Cancel, opened.Revision, opened.Session, Name: "unused")).Receipt.Code);
            Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Rename, 0, name: "Discarded").Receipt.Accepted);
            Equal("invalid_choice", TerrainHostApply(port, TerrainRuleEditKind.Fields, 0, TerrainHostValues() with { IrrigationResult = 65535 }).Receipt.Code);
            var other = game.TerrainRuleEditor(new(new RuleExportStorage { FailRead = true }));
            Equal(port.Inspect(), other.Inspect());
            Equal("editor_busy", TerrainHostApply(other, TerrainRuleEditKind.Begin).Receipt.Code);
            Equal(true, TerrainHostApply(other, TerrainRuleEditKind.Cancel).Receipt.Accepted);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
            Equal(0, storage.Calls.Count); Equal(true, game.Editor.Status.Available);
            Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Begin).Session > opened.Session);
            TerrainHostApply(port, TerrainRuleEditKind.Rename, 0, name: "Dispose draft");
            var definitions = runtime.Process.Rules.Definitions; var rules = definitions.Snapshot(); game.Dispose(); Equal(rules, definitions.Snapshot());
        });
    }

    private static void TerrainRuleHostPublication()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int failure in Enumerable.Range(0, 4)) WithTerrainRuleOwner(ordinary, (game, runtime, _) =>
            {
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                var storage = new RuleExportStorage { FailRead = failure == 1, FailWrite = failure == 2 };
                var port = game.TerrainRuleEditor(new(storage)); TerrainHostApply(port, TerrainRuleEditKind.Begin); TerrainHostSource(port, storage);
                var opening = port.Inspect()!; var rules = runtime.Process.Rules.Definitions;
                var before = rules.Snapshot(); var world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
                var values = TerrainHostValues() with { Movement = -999, Defense = 999, IrrigationBonus = -1, MiningTime = int.MaxValue };
                Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Fields, 0, values).Receipt.Accepted);
                Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Fields, 12, TerrainHostValues()).Receipt.Accepted);
                Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Rename, 0, name: failure == 3 ? "世界" : "Changed land").Receipt.Accepted);
                foreach (var invalid in new[] { values with { IrrigationResult = 65535 }, values with { MiningResult = 65534 },
                    values with { Transformation = 65535 }, values with { Transformation = -2 }, values with { MiningGovernment = 256 },
                    values with { IrrigationGovernment = -1 }, values with { IrrigationResult = -3 }, values with { MiningResult = 11 } })
                { Equal("invalid_choice", TerrainHostApply(port, TerrainRuleEditKind.Fields, 0, invalid).Receipt.Code); }
                Equal(true, port.Inspect()!.ClampOccurred); Equal(0, port.Inspect()!.Rows[0].Fields.Movement); Equal(127, port.Inspect()!.Rows[0].Fields.Defense);
                Equal(before.Terrain[0].Identity.Name, opening.Rows[0].Name);
                Equal(before, rules.Snapshot());
                var notice = TerrainHostApply(port, TerrainRuleEditKind.Finish);
                Equal(true, notice.ClampNotice); Equal(true, notice.Open); Equal(0, storage.Calls.Count); Equal(before, rules.Snapshot());
                var result = TerrainHostApply(port, TerrainRuleEditKind.Finish);
                Equal(true, result.Receipt.Accepted); Equal(false, result.Open); Equal(failure == 0, result.Exported);
                Equal(opening.Files!.Home == opening.Files.Scenario, result.HomeBackup);
                Equal(failure == 0 ? "" : "rule_output_failed", result.Receipt.Code);
                Equal((byte)0, rules.Terrain[0].MovementCost); Equal((byte)127, rules.Terrain[0].DefenseFactor);
                Equal(new BaseTerrainWork(new(TerrainResult.ImproveInPlace, 0, 7, 6), new(TerrainResult.NoResult, 8, 127, 0), (TerrainResult)10), rules.Terrain[0].Work);
                Equal(before.Terrain[12].Work, rules.Terrain[12].Work); Equal((byte)3, rules.Terrain[12].Food);
                Equal(before.Terrain[13], rules.Terrain[13]); Equal(before.Terrain[24], rules.Terrain[24]);
                Equal(failure == 3 ? "世界" : "Changed land", rules.Terrain[0].Identity.Name);
                Equal(before.Terrain[0].Identity.Id, rules.Terrain[0].Identity.Id);
                Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
                // NativeWorld includes process state: compare against the same world with only prior rules restored.
                var accepted = rules.Snapshot(); rules.Restore(before);
                BytesEqual(world, NativeWorldCodec.Encode(runtime.World, runtime.Process)); rules.Restore(accepted);
                Equal(true, game.Editor.Status.Available);
                RestoreControlOwner(game, ordinary, (restored, target) =>
                {
                    SameNativeReplayWorld(runtime, target); Equal(accepted, target.Process.Rules.Definitions.Snapshot());
                    var next = restored.TerrainRuleEditor(new(new RuleExportStorage()));
                    Equal(port.Inspect()!.Rows, next.Inspect()!.Rows);
                    Equal(true, TerrainHostApply(next, TerrainRuleEditKind.Begin).Receipt.Accepted);
                    Equal(true, TerrainHostApply(next, TerrainRuleEditKind.Cancel).Receipt.Accepted);
                });
            });
    }

    private static void TerrainRuleHostContinuation()
    {
        foreach (bool ordinary in new[] { false, true }) WithTerrainRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var port = game.TerrainRuleEditor(new(new RuleExportStorage())); TerrainHostApply(port, TerrainRuleEditKind.Begin);
            TerrainHostApply(port, TerrainRuleEditKind.Fields, 0, TerrainHostValues());
            TerrainHostApply(port, TerrainRuleEditKind.Rename, 0, name: "Retained 世界");
            Equal(false, TerrainHostApply(port, TerrainRuleEditKind.Finish).Exported);
            var definitions = runtime.Process.Rules.Definitions.Snapshot();
            using var bytes = new MemoryStream();
            var storage = new CallbackStorage { ReplaceFile = _ => new CallbackOutput(b => { bytes.Write(b); return true; }, () => true) };
            Equal(CoreSaveStatus.Success, game.SaveContinuation("edited.oc2save", storage));
            using var target = new LoadedOwnerFixture();
            using var restored = ordinary ? LoadRuleCandidate(target, bytes.ToArray()) : ResumeNativeOwner(target, bytes.ToArray(), []);
            Equal(definitions, target.Candidate!.Process.Rules.Definitions.Snapshot());
            OwnedCommand(restored, SinglePlayerSession.Advance); Equal(definitions, target.Candidate.Process.Rules.Definitions.Snapshot());
            Equal(CoreSaveStatus.Success, restored.SaveContinuation("again.oc2save", target.Source.Storage));
            var again = target.Source.Files["again.oc2save"];
            Equal(definitions, ordinary ? RuleContinuationCodec.Decode(again).Definitions : ScenarioContinuationCodec.Decode(again).Definitions);
        });
    }

    private static void TerrainRuleHostReplay()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!; PrepareTerrainHostRules(source.Loaded!);
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var storage = new RuleExportStorage(); var port = game.TerrainRuleEditor(new(storage));
        TerrainHostApply(port, TerrainRuleEditKind.Begin); TerrainHostApply(port, TerrainRuleEditKind.Rename, 0, name: "Discarded"); TerrainHostApply(port, TerrainRuleEditKind.Cancel);
        // Switch domains in one tape to qualify the shared hold and file-outcome codec.
        var advance = game.AdvanceRuleEditor(new(storage)); RuleHostApply(advance, AdvanceRuleEditKind.Begin); RuleHostSource(advance, storage);
        RuleHostApply(advance, AdvanceRuleEditKind.Rename, 0, name: "Technology"); RuleHostApply(advance, AdvanceRuleEditKind.Finish);
        TerrainHostApply(port, TerrainRuleEditKind.Begin); TerrainHostSource(port, storage);
        TerrainHostApply(port, TerrainRuleEditKind.Fields, 0, TerrainHostValues() with { Movement = int.MaxValue, MiningBonus = int.MinValue });
        TerrainHostApply(port, TerrainRuleEditKind.Finish); TerrainHostApply(port, TerrainRuleEditKind.Finish);
        TerrainHostApply(port, TerrainRuleEditKind.Begin); TerrainHostApply(port, TerrainRuleEditKind.Rename, 0, name: "Committed");
        storage.FailWrite = true; Equal(false, TerrainHostApply(port, TerrainRuleEditKind.Finish).Exported);
        var tape = RoundTripOwnerTape(recording.Capture()); storage.Files.Clear();
        using (var target = new GeneratedOwnerFixture()) using (var restored = target.Start(999)!)
        {
            PrepareTerrainHostRules(target.Loaded!);
            SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => throw new Exception("No external rule reads during replay"));
            SameNativeReplayWorld(source.Loaded!, target.Loaded!);
            Equal(source.Loaded!.Process.Rules.Definitions.Snapshot(), target.Loaded!.Process.Rules.Definitions.Snapshot());
        }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.TerrainRules { Output.WriteSucceeded: true });
        var original = (SinglePlayerReplayInput.TerrainRules)tape.Frames[index].Input;
        foreach (var changed in new[] { original with { WorldSha256 = ReplayScript }, original with { DraftSha256 = ReplayScript },
            original with { Output = original.Output with { Reads = new([]) } }, original with { Result = original.Result with { HomeBackup = !original.Result.HomeBackup } },
            original with { Output = original.Output with { AttemptedSha256 = ReplayScript } } })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var restored = target.Start(999)!; PrepareTerrainHostRules(target.Loaded!);
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, restored, ReplayOwnerInitialization, _ => target.Storage));
        }
    }

    private static void TerrainRuleHostNativeReplay()
    {
        WithTerrainRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            using var recording = BeginFixtureNativeReplay(game);
            var storage = new RuleExportStorage(); var port = game.TerrainRuleEditor(new(storage));
            TerrainHostApply(port, TerrainRuleEditKind.Begin); TerrainHostSource(port, storage);
            TerrainHostApply(port, TerrainRuleEditKind.Rename, 0, name: "Scenario land");
            TerrainHostApply(port, TerrainRuleEditKind.Fields, 0, TerrainHostValues());
            Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Finish).Exported);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(25u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            WithReplayedNativeScenario(document, (_, target) =>
            { SameNativeReplayWorld(runtime, target); Equal(runtime.Process.Rules.Definitions.Snapshot(), target.Process.Rules.Definitions.Snapshot()); });
        });
    }

    private static void TerrainRuleHostCodec()
    {
        var edit = new TerrainRuleEdit((TerrainRuleEditKind)999, 2, 3, -1, TerrainHostValues() with { Movement = int.MinValue, Food = int.MaxValue, IrrigationResult = 65535, Transformation = -3 }, "世界", "BAD");
        var input = new SinglePlayerReplayInput.TerrainRules(edit, new(new(false, "invalid_edit"), 3, true, false, null, true),
            new(new([new("HOME\\RULES.TXT", true, new([0, 255])), new("OTHER", false, null)]), false, "HOME\\RULES.BAK", null, ReplayScript), ReplayScript, ReplayScript);
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(25u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes)); BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 24);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        var tooMany = input with { Output = input.Output with { Reads = new(Enumerable.Repeat(input.Output.Reads[0], 3)) } };
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.TerrainRuleInputCost(tooMany));
        // The encoded tape fits, but retained copies of file reads exceed the journal budget.
        var large = input with { Output = input.Output with { Reads = new([new("source", true, new(new byte[2 * 1024 * 1024]))]) } };
        var frames = new OwnedList<SinglePlayerReplayFrame>(Enumerable.Repeat(document.Tape.Frames[0] with { Input = large }, 17));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { Frames = frames } }));
    }

    // S04 §6: untouched imported bytes survive. Missing/invalid base work rejects before acquiring the hold.
    private static void TerrainRuleHostImported()
    {
        foreach (bool ordinary in new[] { false, true }) WithTerrainRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var rules = runtime.Process.Rules.Definitions;
            var storage = new RuleExportStorage(); var port = game.TerrainRuleEditor(new(storage));
            var original = rules.Terrain[0];
            foreach (var invalid in new BaseTerrainWork?[] { null, new(new(TerrainResult.Invalid, 0, 0, 0), new(), TerrainResult.NoResult),
                new(new(), new(), (TerrainResult)11) })
            {
                rules.Terrain[0] = original with { Work = invalid };
                Equal("invalid_rules", TerrainHostApply(port, TerrainRuleEditKind.Begin).Receipt.Code);
                Equal(false, port.Inspect()!.Open); Equal(true, game.Editor.Status.Available);
                Equal(true, game.CanSaveContinuation); Equal(0, storage.Calls.Count);
            }
            rules.Terrain[0] = original with
            {
                MovementCost = 128,
                DefenseFactor = 255,
                Food = 254,
                Shields = 253,
                Trade = 252,
                Work = new(new(TerrainResult.ImproveInPlace, 251, 250, 249), new(TerrainResult.NoResult, 248, 247, 246), TerrainResult.ImproveInPlace)
            };
            rules.Terrain[12] = rules.Terrain[12] with { Work = rules.Terrain[0].Work };
            rules.Terrain[13] = rules.Terrain[13] with { Identity = new("hidden.13", new string('x', 50)) };
            var before = rules.Snapshot(); var live = port.Inspect()!;
            Equal(-128, live.Rows[0].Fields.Movement); Equal(-7, live.Rows[0].Fields.IrrigationGovernment);
            Equal(-2, live.Rows[0].Fields.Transformation); Equal(-1, live.Rows[12].Fields.IrrigationResult);
            Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Begin).Receipt.Accepted);
            var opened = port.Inspect()!; Equal(new string('x', 39), opened.Rows[13].Name);
            Equal(live.Rows[0].Fields, opened.Rows[0].Fields);
            TerrainHostApply(port, TerrainRuleEditKind.Rename, 1, name: "Retained");
            Equal(before.Terrain[1].Identity.Name, opened.Rows[1].Name);
            Equal(false, TerrainHostApply(port, TerrainRuleEditKind.Finish).Exported);
            Equal(before.Terrain[0], rules.Terrain[0]); Equal(before.Terrain[12], rules.Terrain[12]);
            Equal(new string('x', 14), rules.Terrain[13].Identity.Name); Equal("hidden.13", rules.Terrain[13].Identity.Id);
            Equal("Retained", rules.Terrain[1].Identity.Name);
            RestoreControlOwner(game, ordinary, (_, target) => Equal(rules.Snapshot(), target.Process.Rules.Definitions.Snapshot()));
        });
    }

    private static void TerrainRuleHostLanguage()
    {
        using var fixture = new LoadedOwnerFixture(); var original = fixture.Services.Input;
        fixture.Services = fixture.Services with { Input = (runtime, files) => { var input = original(runtime, files); files.Text.Extension = "FRE"; return input; } };
        using var game = fixture.Load().Game!; PrepareTerrainHostRules(fixture.Candidate!);
        OwnedCommand(game, SinglePlayerSession.Advance); OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var storage = new RuleExportStorage(); var port = game.TerrainRuleEditor(new(storage));
        Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Begin).Receipt.Accepted);
        Equal("FRE", port.Inspect()!.Files!.Language); TerrainHostSource(port, storage);
        Equal(true, TerrainHostApply(port, TerrainRuleEditKind.Finish).Exported);
        Equal(true, storage.Calls.Any(call => call.Contains("RULES.FRE", StringComparison.Ordinal)));
    }
}
