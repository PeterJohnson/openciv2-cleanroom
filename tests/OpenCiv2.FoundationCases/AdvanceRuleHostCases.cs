using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static AdvanceRuleResult RuleHostApply(IAdvanceRuleEditor port, AdvanceRuleEditKind kind, int row = 0,
        AdvanceRuleValues? fields = null, string? name = null)
    {
        var view = port.Inspect()!;
        return port.Apply(new(kind, view.Revision, kind == AdvanceRuleEditKind.Begin ? 0 : view.Session, row, fields, name));
    }
    private static string RuleHostPath(string directory, string leaf) => directory.EndsWith('\\') || directory.EndsWith('/')
        ? directory + leaf : directory + "\\" + leaf;
    private static void RuleHostSource(IAdvanceRuleEditor port, RuleExportStorage storage)
    {
        var files = port.Inspect()!.Files!;
        storage.Files[RuleHostPath(files.Home, "RULES." + files.Language)] = RuleFileSource("home");
        storage.Files[RuleHostPath(files.Scenario, "RULES." + files.Language)] = RuleFileSource("scenario");
    }
    // S04 trusted host: drafts hold gameplay, all editors and saving without adding player authority.
    private static void AdvanceRuleHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            var storage = new RuleExportStorage(); var port = game.AdvanceRuleEditor(new(storage));
            Equal(null, port.Inspect()); Equal(null, port.Usage(0));
            Equal("editor_disabled", port.Apply(new(AdvanceRuleEditKind.Begin, 0)).Receipt.Code);
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var initial = port.Inspect()!;
            Equal("stale_target", port.Apply(new(AdvanceRuleEditKind.Begin, initial.Revision - 1)).Receipt.Code);
            Equal("invalid_language", port.Apply(new(AdvanceRuleEditKind.Begin, initial.Revision, Language: "BAK")).Receipt.Code);
            var pending = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer));
            Equal("editor_busy", port.Apply(new(AdvanceRuleEditKind.Begin, initial.Revision)).Receipt.Code);
            Equal(true, game.Player.Cancel(pending.Correlation.Command).Accepted); game.AdvanceOne();
            var events = game.EventEditor(new(_ => true, new EventExportStorage()));
            Equal(true, EventHostApply(events, EventWorldEditKind.Begin).Receipt.Accepted);
            Equal(null, port.Inspect());
            Equal("editor_busy", port.Apply(new(AdvanceRuleEditKind.Begin, events.Inspect()!.Revision)).Receipt.Code);
            Equal(true, EventHostApply(events, EventWorldEditKind.Cancel).Receipt.Accepted);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
            Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Begin).Receipt.Accepted);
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
            var opened = port.Inspect()!; Equal("stale_editor", port.Apply(new(AdvanceRuleEditKind.Cancel, opened.Revision, opened.Session + 1)).Receipt.Code);
            Equal("invalid_edit", port.Apply(new(AdvanceRuleEditKind.Cancel, opened.Revision, opened.Session, Name: "unused")).Receipt.Code);
            Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Rename, 0, name: "Discarded").Receipt.Accepted);
            Equal("invalid_choice", RuleHostApply(port, AdvanceRuleEditKind.Fields, 0, opened.Rows[0].Fields with { Epoch = 256 }).Receipt.Code);
            var other = game.AdvanceRuleEditor(new(new RuleExportStorage { FailRead = true }));
            Equal(port.Inspect(), other.Inspect()); Equal(true, other.Usage(0) is not null);
            Equal("editor_busy", RuleHostApply(other, AdvanceRuleEditKind.Begin).Receipt.Code);
            Equal(true, RuleHostApply(other, AdvanceRuleEditKind.Cancel).Receipt.Accepted);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
            Equal(0, storage.Calls.Count); Equal(true, game.Editor.Status.Available);
            Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Begin).Session > opened.Session);
            RuleHostApply(port, AdvanceRuleEditKind.Rename, 0, name: "Dispose draft");
            var definitions = runtime.Process.Rules.Definitions; var rules = definitions.Snapshot(); game.Dispose(); Equal(rules, definitions.Snapshot());
        });
    }

    private static void AdvanceRuleHostPublication()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int failure in Enumerable.Range(0, 4)) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                var storage = new RuleExportStorage { FailRead = failure == 1, FailWrite = failure == 2 };
                var port = game.AdvanceRuleEditor(new(storage)); RuleHostApply(port, AdvanceRuleEditKind.Begin); RuleHostSource(port, storage);
                var opening = port.Inspect()!; var fields = opening.Rows[0].Fields with { First = -2, Second = -1, AiValue = -999, CivilizedAiModifier = 999 };
                bool enabled = runtime.Process.Rules.Definitions.Advances[0].Enabled; var identity = game.RuleIdentity;
                var random = runtime.GameplayRandom.Capture(); int gold = runtime.World.Civilizations[game.Player.Identity.Observer.Value].Gold;
                RuleHostApply(port, AdvanceRuleEditKind.Fields, 0, fields);
                RuleHostApply(port, AdvanceRuleEditKind.Rename, 0, name: failure == 3 ? "世界" : "Rule edited");
                Equal(true, port.Inspect()!.ClampOccurred); Equal(-128, port.Inspect()!.Rows[0].Fields.AiValue);
                var notice = RuleHostApply(port, AdvanceRuleEditKind.Finish);
                Equal(true, notice.ClampNotice); Equal(true, notice.Open); Equal(0, storage.Calls.Count);
                var result = RuleHostApply(port, AdvanceRuleEditKind.Finish);
                Equal(true, result.Receipt.Accepted); Equal(false, result.Open); Equal(failure == 0, result.Exported);
                Equal(opening.Files!.Home == opening.Files.Scenario, result.HomeBackup);
                Equal(failure == 0 ? "" : "rule_output_failed", result.Receipt.Code);
                var live = runtime.Process.Rules.Definitions.Advances[0];
                Equal(failure == 3 ? "世界" : "Rule edited", live.Identity.Name); Equal(enabled, live.Enabled);
                Equal(AdvanceReference.Never, live.Prerequisites[0]); Equal((sbyte)-128, live.AiValue);
                Equal(gold, runtime.World.Civilizations[game.Player.Identity.Observer.Value].Gold); Equal(random, runtime.GameplayRandom.Capture());
                Equal(identity, game.RuleIdentity); Equal(true, game.Editor.Status.Available);
                RestoreControlOwner(game, ordinary, (restored, target) =>
                {
                    SameNativeReplayWorld(runtime, target); Equal(identity, restored.RuleIdentity);
                    var next = restored.AdvanceRuleEditor(new(new RuleExportStorage()));
                    Equal(live.Identity.Name, next.Inspect()!.Rows[0].Name); Equal(enabled, next.Inspect()!.Rows[0].Enabled);
                    Equal(true, RuleHostApply(next, AdvanceRuleEditKind.Begin).Receipt.Accepted);
                    Equal(true, RuleHostApply(next, AdvanceRuleEditKind.Cancel).Receipt.Accepted);
                });
            });
    }

    private static void AdvanceRuleHostCycleRepair()
    {
        WithUnitEditorOwner(true, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var rules = runtime.Process.Rules.Definitions;
            rules.Advances[0] = rules.Advances[0] with { Enabled = true };
            rules.Advances[1] = rules.Advances[1] with { Enabled = false }; rules.Advances[2] = rules.Advances[2] with { Enabled = false };
            var storage = new RuleExportStorage(); var port = game.AdvanceRuleEditor(new(storage));
            RuleHostApply(port, AdvanceRuleEditKind.Begin); RuleHostSource(port, storage);
            foreach (var (row, first) in new[] { (0, 1), (1, 2), (2, 1) })
                RuleHostApply(port, AdvanceRuleEditKind.Fields, row, port.Inspect()!.Rows[row].Fields with { First = first });
            var before = rules.Snapshot(); var failed = RuleHostApply(port, AdvanceRuleEditKind.Finish);
            Equal(false, failed.Receipt.Accepted); Equal("invalid_rules", failed.Receipt.Code); Equal(true, failed.Open);
            Equal(before, rules.Snapshot()); Equal(0, storage.Calls.Count);
            RuleHostApply(port, AdvanceRuleEditKind.Fields, 2, port.Inspect()!.Rows[2].Fields with { First = -1 });
            Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Finish).Exported);
            Equal(AdvanceReference.None, rules.Advances[0].Prerequisites[0]); Equal(false, rules.Advances[1].Enabled);
        });
    }

    private static void AdvanceRuleHostReplay()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var storage = new RuleExportStorage(); var port = game.AdvanceRuleEditor(new(storage));
        RuleHostApply(port, AdvanceRuleEditKind.Begin); RuleHostApply(port, AdvanceRuleEditKind.Rename, 0, name: "Discarded"); RuleHostApply(port, AdvanceRuleEditKind.Cancel);
        RuleHostApply(port, AdvanceRuleEditKind.Begin); RuleHostSource(port, storage);
        RuleHostApply(port, AdvanceRuleEditKind.Fields, 0, port.Inspect()!.Rows[0].Fields with { AiValue = int.MaxValue });
        RuleHostApply(port, AdvanceRuleEditKind.Finish); RuleHostApply(port, AdvanceRuleEditKind.Finish);
        RuleHostApply(port, AdvanceRuleEditKind.Begin); RuleHostApply(port, AdvanceRuleEditKind.Rename, 0, name: "Committed");
        storage.FailWrite = true; Equal(false, RuleHostApply(port, AdvanceRuleEditKind.Finish).Exported);
        var tape = RoundTripOwnerTape(recording.Capture()); storage.Files.Clear();
        using (var target = new GeneratedOwnerFixture()) using (var restored = target.Start(999)!)
        {
            SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => throw new Exception("No rule file access during replay"));
            SameNativeReplayWorld(source.Loaded!, target.Loaded!);
        }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.AdvanceRules { Output.WriteSucceeded: true });
        var original = (SinglePlayerReplayInput.AdvanceRules)tape.Frames[index].Input;
        foreach (var changed in new[] { original with { WorldSha256 = ReplayScript }, original with { DraftSha256 = ReplayScript },
            original with { Output = original.Output with { Reads = new([]) } }, original with { Result = original.Result with { HomeBackup = !original.Result.HomeBackup } },
            original with { Output = original.Output with { AttemptedSha256 = ReplayScript } } })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var restored = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, restored, ReplayOwnerInitialization, _ => target.Storage));
        }
    }

    private static void AdvanceRuleHostNativeReplay()
    {
        WithScenarioCreationOwner((game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            using var recording = BeginFixtureNativeReplay(game);
            var storage = new RuleExportStorage(); var port = game.AdvanceRuleEditor(new(storage));
            RuleHostApply(port, AdvanceRuleEditKind.Begin); RuleHostSource(port, storage);
            RuleHostApply(port, AdvanceRuleEditKind.Rename, 0, name: "Scenario rule");
            RuleHostApply(port, AdvanceRuleEditKind.Fields, 0, port.Inspect()!.Rows[0].Fields with { First = -2 });
            Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Finish).Exported);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(22u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
        });
    }

    private static void AdvanceRuleHostCodec()
    {
        var edit = new AdvanceRuleEdit((AdvanceRuleEditKind)999, 2, 3, -1, new(-3, 100, 256, 5, int.MinValue, int.MaxValue), "世界", "BAD");
        var input = new SinglePlayerReplayInput.AdvanceRules(edit, new(new(false, "invalid_edit"), 3, true, false, null, true),
            new(new([new("HOME\\RULES.TXT", true, new([0, 255])), new("OTHER", false, null)]), false, "HOME\\RULES.BAK", null, ReplayScript), ReplayScript, ReplayScript);
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(22u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes)); BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 21);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        var tooMany = input with { Output = input.Output with { Reads = new(Enumerable.Repeat(input.Output.Reads[0], 3)) } };
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.AdvanceRuleInputCost(tooMany));
    }
    private static void AdvanceRuleHostLanguage()
    {
        using var fixture = new LoadedOwnerFixture(); var original = fixture.Services.Input;
        fixture.Services = fixture.Services with
        {
            Input = (runtime, files) =>
        {
            var input = original(runtime, files); files.Text.Extension = "FRE"; return input;
        }
        };
        using var game = fixture.Load().Game!;
        OwnedCommand(game, SinglePlayerSession.Advance); OwnedCommand(game, SinglePlayerSession.Advance);
        game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var storage = new RuleExportStorage(); var port = game.AdvanceRuleEditor(new(storage));
        Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Begin).Receipt.Accepted);
        Equal("FRE", port.Inspect()!.Files!.Language); RuleHostSource(port, storage);
        Equal(true, RuleHostApply(port, AdvanceRuleEditKind.Finish).Exported);
        Equal(true, storage.Calls.Any(call => call.Contains("RULES.FRE", StringComparison.Ordinal)));
    }

}
