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
    private static ImprovementRuleResult ImprovementHostApply(IImprovementRuleEditor port, ImprovementRuleEditKind kind,
        int row = 0, ImprovementRuleValues? fields = null, string? name = null)
    {
        var view = port.Inspect()!;
        return port.Apply(new(kind, view.Revision, kind == ImprovementRuleEditKind.Begin ? 0 : view.Session, row, fields, name));
    }
    private static void ImprovementHostSource(IImprovementRuleEditor port, RuleExportStorage storage)
    {
        var files = port.Inspect()!.Files!;
        storage.Files[RuleHostPath(files.Home, "RULES." + files.Language)] = ImprovementRuleSource("home");
        storage.Files[RuleHostPath(files.Scenario, "RULES." + files.Language)] = ImprovementRuleSource("scenario");
    }
    // S04 §4 trusted admission: no player/script capability; exclusive drafts hold all other work.
    private static void ImprovementRuleHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            var storage = new RuleExportStorage(); var port = game.ImprovementRuleEditor(new(storage));
            Equal(null, port.Inspect());
            Equal("editor_disabled", port.Apply(new(ImprovementRuleEditKind.Begin, 0)).Receipt.Code);
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var initial = port.Inspect()!;
            Equal("stale_target", port.Apply(new(ImprovementRuleEditKind.Begin, initial.Revision - 1)).Receipt.Code);
            Equal("invalid_language", port.Apply(new(ImprovementRuleEditKind.Begin, initial.Revision, Language: "BAK")).Receipt.Code);
            var pending = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer));
            Equal("editor_busy", port.Apply(new(ImprovementRuleEditKind.Begin, initial.Revision)).Receipt.Code);
            Equal(true, game.Player.Cancel(pending.Correlation.Command).Accepted); game.AdvanceOne();
            var events = game.EventEditor(new(_ => true, new EventExportStorage()));
            Equal(true, EventHostApply(events, EventWorldEditKind.Begin).Receipt.Accepted);
            Equal(null, port.Inspect());
            Equal("editor_busy", port.Apply(new(ImprovementRuleEditKind.Begin, events.Inspect()!.Revision)).Receipt.Code);
            Equal(true, EventHostApply(events, EventWorldEditKind.Cancel).Receipt.Accepted);
            var advances = game.AdvanceRuleEditor(new(new RuleExportStorage()));
            Equal(true, RuleHostApply(advances, AdvanceRuleEditKind.Begin).Receipt.Accepted);
            Equal("editor_busy", port.Apply(new(ImprovementRuleEditKind.Begin, advances.Inspect()!.Revision)).Receipt.Code);
            Equal(null, port.Inspect()); RuleHostApply(advances, AdvanceRuleEditKind.Cancel);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
            Equal(true, ImprovementHostApply(port, ImprovementRuleEditKind.Begin).Receipt.Accepted);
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
            Equal(67, opened.Rows.Count); Equal(100, opened.Advances.Count);
            Equal(false, opened.Rows[38].Wonder); Equal(true, opened.Rows[39].Wonder);
            Equal(false, opened.Rows[39].EditableExpiry); Equal(true, opened.Rows[40].EditableExpiry);
            Equal("stale_target", port.Apply(new(ImprovementRuleEditKind.Rename, opened.Revision - 1, opened.Session, 1, Name: "Old")).Receipt.Code); Equal("stale_editor", port.Apply(new(ImprovementRuleEditKind.Cancel, opened.Revision, opened.Session + 1)).Receipt.Code);
            Equal("invalid_edit", port.Apply(new(ImprovementRuleEditKind.Cancel, opened.Revision, opened.Session, Name: "unused")).Receipt.Code);
            Equal(true, ImprovementHostApply(port, ImprovementRuleEditKind.Rename, 0, name: "Discarded").Receipt.Accepted);
            Equal("invalid_choice", ImprovementHostApply(port, ImprovementRuleEditKind.Fields, 0, opened.Rows[0].Fields with { Prerequisite = 65535 }).Receipt.Code);
            var other = game.ImprovementRuleEditor(new(new RuleExportStorage { FailRead = true }));
            Equal(port.Inspect(), other.Inspect());
            Equal("editor_busy", ImprovementHostApply(other, ImprovementRuleEditKind.Begin).Receipt.Code);
            Equal(true, ImprovementHostApply(other, ImprovementRuleEditKind.Cancel).Receipt.Accepted);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
            Equal(0, storage.Calls.Count); Equal(true, game.Editor.Status.Available);
            Equal(true, ImprovementHostApply(port, ImprovementRuleEditKind.Begin).Session > opened.Session);
            ImprovementHostApply(port, ImprovementRuleEditKind.Rename, 0, name: "Dispose draft");
            var definitions = runtime.Process.Rules.Definitions; var rules = definitions.Snapshot(); game.Dispose(); Equal(rules, definitions.Snapshot());
        });
    }

    private static void ImprovementRuleHostPublication()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int failure in Enumerable.Range(0, 4)) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                var storage = new RuleExportStorage { FailRead = failure == 1, FailWrite = failure == 2 };
                var port = game.ImprovementRuleEditor(new(storage)); ImprovementHostApply(port, ImprovementRuleEditKind.Begin); ImprovementHostSource(port, storage);
                var opening = port.Inspect()!; var rules = runtime.Process.Rules.Definitions;
                var before = rules.Snapshot(); var world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
                Equal(true, ImprovementHostApply(port, ImprovementRuleEditKind.Fields, 39, new(-999, 999, -1, 5)).Receipt.Accepted);
                Equal(true, ImprovementHostApply(port, ImprovementRuleEditKind.Fields, 40, new(255, 128, -2, 99)).Receipt.Accepted);
                Equal(true, ImprovementHostApply(port, ImprovementRuleEditKind.Rename, 40, name: failure == 3 ? "世界" : "Changed wonder").Receipt.Accepted);
                foreach (var invalid in new[] { new ImprovementRuleValues(1, 2, 65535, -1), new(1, 2, -1, 65535), new(1, 2, -3, -1) })
                { Equal("invalid_choice", ImprovementHostApply(port, ImprovementRuleEditKind.Fields, 40, invalid).Receipt.Code); }
                Equal("invalid_choice", ImprovementHostApply(port, ImprovementRuleEditKind.Fields, 67, new(1, 2, -1, -1)).Receipt.Code);
                Equal(true, port.Inspect()!.ClampOccurred); Equal(0, port.Inspect()!.Rows[39].Fields.Cost); Equal(255, port.Inspect()!.Rows[39].Fields.Upkeep);
                Equal(before, rules.Snapshot());
                var notice = ImprovementHostApply(port, ImprovementRuleEditKind.Finish);
                Equal(true, notice.ClampNotice); Equal(true, notice.Open); Equal(0, storage.Calls.Count); Equal(before, rules.Snapshot());
                var result = ImprovementHostApply(port, ImprovementRuleEditKind.Finish);
                Equal(true, result.Receipt.Accepted); Equal(false, result.Open); Equal(failure == 0, result.Exported);
                Equal(opening.Files!.Home == opening.Files.Scenario, result.HomeBackup);
                Equal(failure == 0 ? "" : "rule_output_failed", result.Receipt.Code);
                Equal((byte)0, rules.Improvements[39].CostRows); Equal((byte)255, rules.Improvements[39].Upkeep);
                Equal(before.WonderObsolescence[0], rules.WonderObsolescence[0]); Equal((AdvanceReference)99, rules.WonderObsolescence[1]);
                Equal(AdvanceReference.Never, rules.Improvements[40].Prerequisite);
                Equal(failure == 3 ? "世界" : "Changed wonder", rules.Improvements[40].Identity.Name);
                Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
                // NativeWorld includes process state: compare against the same world with only prior rules restored.
                var accepted = rules.Snapshot(); rules.Restore(before);
                BytesEqual(world, NativeWorldCodec.Encode(runtime.World, runtime.Process)); rules.Restore(accepted);
                Equal(true, game.Editor.Status.Available);
                RestoreControlOwner(game, ordinary, (restored, target) =>
                {
                    SameNativeReplayWorld(runtime, target); Equal(accepted, target.Process.Rules.Definitions.Snapshot());
                    var next = restored.ImprovementRuleEditor(new(new RuleExportStorage()));
                    Equal(port.Inspect()!.Rows, next.Inspect()!.Rows);
                    Equal(true, ImprovementHostApply(next, ImprovementRuleEditKind.Begin).Receipt.Accepted);
                    Equal(true, ImprovementHostApply(next, ImprovementRuleEditKind.Cancel).Receipt.Accepted);
                });
            });
    }

    private static void ImprovementRuleHostContinuation()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var port = game.ImprovementRuleEditor(new(new RuleExportStorage())); ImprovementHostApply(port, ImprovementRuleEditKind.Begin);
            ImprovementHostApply(port, ImprovementRuleEditKind.Fields, 40, new(255, 255, -2, 99));
            ImprovementHostApply(port, ImprovementRuleEditKind.Rename, 40, name: "Retained 世界");
            Equal(false, ImprovementHostApply(port, ImprovementRuleEditKind.Finish).Exported);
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

    private static void ImprovementRuleHostReplay()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var storage = new RuleExportStorage(); var port = game.ImprovementRuleEditor(new(storage));
        ImprovementHostApply(port, ImprovementRuleEditKind.Begin); ImprovementHostApply(port, ImprovementRuleEditKind.Rename, 0, name: "Discarded"); ImprovementHostApply(port, ImprovementRuleEditKind.Cancel);
        // Switch domains in one tape to qualify the shared hold and file-outcome codec.
        var advance = game.AdvanceRuleEditor(new(storage)); RuleHostApply(advance, AdvanceRuleEditKind.Begin); RuleHostSource(advance, storage);
        RuleHostApply(advance, AdvanceRuleEditKind.Rename, 0, name: "Technology"); RuleHostApply(advance, AdvanceRuleEditKind.Finish);
        ImprovementHostApply(port, ImprovementRuleEditKind.Begin); ImprovementHostSource(port, storage);
        ImprovementHostApply(port, ImprovementRuleEditKind.Fields, 40, new(int.MaxValue, int.MinValue, -1, 99));
        ImprovementHostApply(port, ImprovementRuleEditKind.Finish); ImprovementHostApply(port, ImprovementRuleEditKind.Finish);
        ImprovementHostApply(port, ImprovementRuleEditKind.Begin); ImprovementHostApply(port, ImprovementRuleEditKind.Rename, 40, name: "Committed");
        storage.FailWrite = true; Equal(false, ImprovementHostApply(port, ImprovementRuleEditKind.Finish).Exported);
        var tape = RoundTripOwnerTape(recording.Capture()); storage.Files.Clear();
        using (var target = new GeneratedOwnerFixture()) using (var restored = target.Start(999)!)
        {
            SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => throw new Exception("No external rule reads during replay"));
            SameNativeReplayWorld(source.Loaded!, target.Loaded!);
            Equal(source.Loaded!.Process.Rules.Definitions.Snapshot(), target.Loaded!.Process.Rules.Definitions.Snapshot());
        }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.ImprovementRules { Output.WriteSucceeded: true });
        var original = (SinglePlayerReplayInput.ImprovementRules)tape.Frames[index].Input;
        foreach (var changed in new[] { original with { WorldSha256 = ReplayScript }, original with { DraftSha256 = ReplayScript },
            original with { Output = original.Output with { Reads = new([]) } }, original with { Result = original.Result with { HomeBackup = !original.Result.HomeBackup } },
            original with { Output = original.Output with { AttemptedSha256 = ReplayScript } } })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var restored = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, restored, ReplayOwnerInitialization, _ => target.Storage));
        }
    }

    private static void ImprovementRuleHostNativeReplay()
    {
        WithScenarioCreationOwner((game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            using var recording = BeginFixtureNativeReplay(game);
            var storage = new RuleExportStorage(); var port = game.ImprovementRuleEditor(new(storage));
            ImprovementHostApply(port, ImprovementRuleEditKind.Begin); ImprovementHostSource(port, storage);
            ImprovementHostApply(port, ImprovementRuleEditKind.Rename, 40, name: "Scenario wonder");
            ImprovementHostApply(port, ImprovementRuleEditKind.Fields, 40, new(255, 3, -2, -1));
            Equal(true, ImprovementHostApply(port, ImprovementRuleEditKind.Finish).Exported);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(23u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            WithReplayedNativeScenario(document, (_, target) =>
            { SameNativeReplayWorld(runtime, target); Equal(runtime.Process.Rules.Definitions.Snapshot(), target.Process.Rules.Definitions.Snapshot()); });
        });
    }

    private static void ImprovementRuleHostCodec()
    {
        var edit = new ImprovementRuleEdit((ImprovementRuleEditKind)999, 2, 3, -1, new(int.MinValue, int.MaxValue, 65535, -3), "世界", "BAD");
        var input = new SinglePlayerReplayInput.ImprovementRules(edit, new(new(false, "invalid_edit"), 3, true, false, null, true),
            new(new([new("HOME\\RULES.TXT", true, new([0, 255])), new("OTHER", false, null)]), false, "HOME\\RULES.BAK", null, ReplayScript), ReplayScript, ReplayScript);
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(23u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes)); BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 22);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        var tooMany = input with { Output = input.Output with { Reads = new(Enumerable.Repeat(input.Output.Reads[0], 3)) } };
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.ImprovementRuleInputCost(tooMany));
    }

    private static void ImprovementRuleHostLanguage()
    {
        using var fixture = new LoadedOwnerFixture(); var original = fixture.Services.Input;
        fixture.Services = fixture.Services with { Input = (runtime, files) => { var input = original(runtime, files); files.Text.Extension = "FRE"; return input; } };
        using var game = fixture.Load().Game!;
        OwnedCommand(game, SinglePlayerSession.Advance); OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var storage = new RuleExportStorage(); var port = game.ImprovementRuleEditor(new(storage));
        Equal(true, ImprovementHostApply(port, ImprovementRuleEditKind.Begin).Receipt.Accepted);
        Equal("FRE", port.Inspect()!.Files!.Language); ImprovementHostSource(port, storage);
        Equal(true, ImprovementHostApply(port, ImprovementRuleEditKind.Finish).Exported);
        Equal(true, storage.Calls.Any(call => call.Contains("RULES.FRE", StringComparison.Ordinal)));
    }
}
