using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static UnitRuleResult UnitHostApply(IUnitRuleEditor port, UnitRuleEditKind kind,
        int row = 0, UnitRuleValues? fields = null, string? name = null, UnitRuleAbilityReply? abilities = null)
    {
        var view = port.Inspect()!;
        return port.Apply(new(kind, view.Revision, kind == UnitRuleEditKind.Begin ? 0 : view.Session, row, fields, name, abilities));
    }
    private static void UnitHostSource(IUnitRuleEditor port, RuleExportStorage storage)
    {
        var files = port.Inspect()!.Files!;
        storage.Files[RuleHostPath(files.Home, "RULES." + files.Language)] = ByteText("home\r\n@UNITS\r\nold\r\n\r\n@OTHER\r\nkeep\r\n");
        storage.Files[RuleHostPath(files.Scenario, "RULES." + files.Language)] = ByteText("scenario\r\n@UNITS\r\nold\r\n\r\n@OTHER\r\nkeep\r\n");
    }
    // S04 §5: trusted, exclusive drafts; invalid raw choices must not wrap into valid bytes.
    private static void UnitRuleHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            var storage = new RuleExportStorage(); var events = new EventExportStorage(); var port = game.UnitRuleEditor(new(storage, events));
            Equal(null, port.Inspect()); Equal("editor_disabled", port.Apply(new(UnitRuleEditKind.Begin, 0)).Receipt.Code);
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var initial = port.Inspect()!;
            Equal("stale_target", port.Apply(new(UnitRuleEditKind.Begin, initial.Revision - 1)).Receipt.Code);
            Equal("invalid_language", port.Apply(new(UnitRuleEditKind.Begin, initial.Revision, Language: "BAK")).Receipt.Code);
            var improvements = game.ImprovementRuleEditor(new(storage));
            ImprovementHostApply(improvements, ImprovementRuleEditKind.Begin);
            Equal("editor_busy", port.Apply(new(UnitRuleEditKind.Begin, improvements.Inspect()!.Revision)).Receipt.Code);
            Equal(null, port.Inspect()); ImprovementHostApply(improvements, ImprovementRuleEditKind.Cancel);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            Equal(true, UnitHostApply(port, UnitRuleEditKind.Begin).Receipt.Accepted);
            var opened = port.Inspect()!; Equal(62, opened.Rows.Count); Equal(100, opened.Advances.Count);
            Equal(false, game.Editor.Status.Available); Equal(false, game.CanSaveContinuation);
            Equal(false, ordinary ? game.CanCaptureNativeOwner : game.CanCaptureNativeScenarioOwner);
            Equal("editor_busy", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
            Equal(false, game.AdvanceOne()); Throws<InvalidOperationException>(game.RequestStop);
            Equal("editor_busy", improvements.Apply(new(ImprovementRuleEditKind.Begin, opened.Revision)).Receipt.Code);
            Equal("stale_target", port.Apply(new(UnitRuleEditKind.Rename, opened.Revision - 1, opened.Session, Name: "Old")).Receipt.Code);
            Equal("stale_editor", port.Apply(new(UnitRuleEditKind.Cancel, opened.Revision, opened.Session + 1)).Receipt.Code);
            Equal("invalid_edit", port.Apply(new(UnitRuleEditKind.Cancel, opened.Revision, opened.Session, Name: "unused")).Receipt.Code);
            foreach (var fields in new[] { opened.Rows[0].Fields with { Prerequisite = 65535 }, opened.Rows[0].Fields with { ObsoleteBy = -3 },
                opened.Rows[0].Fields with { Domain = 256 }, opened.Rows[0].Fields with { Role = 256 } })
            { Equal("invalid_choice", UnitHostApply(port, UnitRuleEditKind.Fields, fields: fields).Receipt.Code); }
            Equal("invalid_choice", UnitHostApply(port, UnitRuleEditKind.Abilities, abilities: new(0, 0x8000)).Receipt.Code);
            Equal("invalid_choice", UnitHostApply(port, UnitRuleEditKind.Rename, 62, name: "Bad").Receipt.Code);
            UnitHostApply(port, UnitRuleEditKind.Rename, name: "Discarded");
            var other = game.UnitRuleEditor(new(new RuleExportStorage { FailRead = true }, new EventExportStorage()));
            Equal(port.Inspect(), other.Inspect()); Equal(true, UnitHostApply(other, UnitRuleEditKind.Cancel).Receipt.Accepted);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(0, storage.Calls.Count); Equal(0, events.Calls.Count);
            Equal(true, UnitHostApply(port, UnitRuleEditKind.Begin).Session > opened.Session);
            UnitHostApply(port, UnitRuleEditKind.Rename, name: "Discarded");
            var rules = runtime.Process.Rules.Definitions; var snapshot = rules.Snapshot(); game.Dispose(); Equal(snapshot, rules.Snapshot());
        });
    }

    private static void UnitRuleHostPublication()
    {
        foreach (bool ordinary in new[] { false, true }) foreach (bool fail in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var rules = runtime.Process.Rules.Definitions;
                RuleCompatibility.RestoreUnitFlags(rules, UnitEditorRetainedFlags());
                var storage = new RuleExportStorage { FailWrite = fail }; var events = new EventExportStorage(); var port = game.UnitRuleEditor(new(storage, events));
                UnitHostApply(port, UnitRuleEditKind.Begin); UnitHostSource(port, storage);
                var opening = port.Inspect()!; var before = rules.Snapshot(); var random = runtime.GameplayRandom.Capture();
                var fields = opening.Rows[0].Fields with { Cost = -1, Movement = int.MaxValue, HitPoints = 99, Attack = 128, Holds = 17, Range = 19 };
                Equal(true, UnitHostApply(port, UnitRuleEditKind.Fields, fields: fields).Receipt.Accepted);
                Equal(true, UnitHostApply(port, UnitRuleEditKind.Rename, name: "Changed unit").Receipt.Accepted);
                uint flags = opening.Rows[0].Flags;
                UnitHostApply(port, UnitRuleEditKind.Abilities, abilities: new(-1, uint.MaxValue)); Equal(flags, port.Inspect()!.Rows[0].Flags);
                UnitHostApply(port, UnitRuleEditKind.Abilities, abilities: new(0, 3)); Equal(3U, port.Inspect()!.Rows[0].Flags);
                Equal(before, rules.Snapshot());
                var notice = UnitHostApply(port, UnitRuleEditKind.Finish); Equal(true, notice.ClampNotice); Equal(true, notice.Open);
                Equal(0, storage.Calls.Count); Equal(0, events.Calls.Count); Equal(before, rules.Snapshot());
                var result = UnitHostApply(port, UnitRuleEditKind.Finish);
                Equal(true, result.Receipt.Accepted); Equal(!fail, result.Exported); Equal(false, result.Open);
                Equal(opening.Files!.Home == opening.Files.Scenario, result.HomeBackup);
                Equal((byte)1, rules.Units[0].CostRows); Equal((byte)120, rules.Units[0].HitPoints); Equal((byte)127, rules.Units[0].Attack);
                Equal((byte)(opening.MaximumMovement!.Value * rules.Cosmic.RoadMovementMultiplier), rules.Units[0].Movement);
                Equal((byte)17, rules.Units[0].Capacity); Equal((byte)19, rules.Units[0].Range);
                Equal("Changed unit", rules.Units[0].Identity.Name); Equal(0U, RuleCompatibility.CaptureUnitFlags(rules)![0]);
                Equal(0x8000U, RuleCompatibility.CaptureUnitFlags(rules)![1]); Equal(random, runtime.GameplayRandom.Capture());
                RestoreControlOwner(game, ordinary, (restored, target) =>
                {
                    SameNativeReplayWorld(runtime, target);
                    Equal(port.Inspect()!.Rows, restored.UnitRuleEditor(new(new RuleExportStorage(), new EventExportStorage())).Inspect()!.Rows);
                });
            });
    }

    private sealed class UnitHostObservedStorage(IExportFileStorage storage, Action<string> observe) : IExportFileStorage
    {
        public byte[]? ReadAll(string path) { observe(path); return storage.ReadAll(path); }
        public void ReplaceAll(string path, ReadOnlySpan<byte> bytes) { observe(path); storage.ReplaceAll(path, bytes); }
        public void ReplaceWithBackup(string path, string backup, ReadOnlySpan<byte> bytes) { observe(path); storage.ReplaceWithBackup(path, backup, bytes); }
    }
    // S04 §5: retained names propagate even when events are unloaded. Each output fails independently.
    private static void UnitRuleHostEventOutputs()
    {
        foreach (int failure in Enumerable.Range(0, 4)) WithUnitEditorOwner(true, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var rules = runtime.Process.Rules.Definitions;
            string first = rules.Units[0].Identity.Name, second = rules.Units[1].Identity.Name;
            var entry = runtime.World.Events.Collection.Append(); entry.Values.Trigger = EventTrigger.Turn; entry.Values.Turn = -1;
            entry.Values.UnitType = 17; entry.Values.MoveUnitType = 18; entry.Values.CreateUnitType = 19;
            var values = entry.Values; var shared = new EventString(first);
            entry.SetString(0, shared); entry.SetString(25, shared); entry.SetString(29, new(first)); entry.SetString(32, new(first));
            Equal(false, runtime.World.Events.Loaded);
            var storage = new RuleExportStorage { FailWrite = (failure & 1) != 0 };
            var eventStorage = new RuleExportStorage { FailRead = (failure & 2) != 0 };
            eventStorage.Files["EVENTS.TXT"] = ByteText("@BEGINEVENTS\n@ENDEVENTS\n");
            bool eventAttempted = false;
            var port = game.UnitRuleEditor(new(new UnitHostObservedStorage(storage, _ =>
            { Equal(true, eventAttempted); Equal(second, rules.Units[0].Identity.Name); Equal("Final", rules.Units[1].Identity.Name); }),
                new UnitHostObservedStorage(eventStorage, _ =>
                { eventAttempted = true; Equal(first, rules.Units[0].Identity.Name); Equal(second, rules.Units[1].Identity.Name); Equal("Final", shared.Value); })));
            UnitHostApply(port, UnitRuleEditKind.Begin); UnitHostSource(port, storage);
            UnitHostApply(port, UnitRuleEditKind.Rename, name: second); UnitHostApply(port, UnitRuleEditKind.Rename, 1, name: "Final");
            var result = UnitHostApply(port, UnitRuleEditKind.Finish);
            Equal(6, result.RenamedReferences); Equal((failure & 1) == 0, result.Exported); Equal((failure & 2) == 0, result.EventsExported);
            Equal(new[] { "", "rule_output_failed", "event_output_failed", "event_and_rule_output_failed" }[failure], result.Receipt.Code);
            Equal(values, entry.Values); Equal(false, runtime.World.Events.Loaded);
            Equal(true, entry.Strings[0] == entry.Strings[25]); Equal("Final", entry.Strings[32].Value);
        });
    }

    private static void UnitRuleHostContinuation()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var port = game.UnitRuleEditor(new(new RuleExportStorage(), new EventExportStorage())); UnitHostApply(port, UnitRuleEditKind.Begin);
            UnitHostApply(port, UnitRuleEditKind.Rename, name: "Retained 世界"); UnitHostApply(port, UnitRuleEditKind.Abilities, abilities: new(0, 3));
            Equal(false, UnitHostApply(port, UnitRuleEditKind.Finish).Exported); var definitions = runtime.Process.Rules.Definitions.Snapshot();
            using var bytes = new MemoryStream();
            var storage = new CallbackStorage { ReplaceFile = _ => new CallbackOutput(b => { bytes.Write(b); return true; }, () => true) };
            Equal(CoreSaveStatus.Success, game.SaveContinuation("edited.oc2save", storage));
            using var target = new LoadedOwnerFixture();
            using var restored = ordinary ? LoadRuleCandidate(target, bytes.ToArray()) : ResumeNativeOwner(target, bytes.ToArray(), []);
            Equal(definitions, target.Candidate!.Process.Rules.Definitions.Snapshot());
            OwnedCommand(restored, SinglePlayerSession.Advance);
            Equal(CoreSaveStatus.Success, restored.SaveContinuation("again.oc2save", target.Source.Storage));
            var again = target.Source.Files["again.oc2save"];
            Equal(definitions, ordinary ? RuleContinuationCodec.Decode(again).Definitions : ScenarioContinuationCodec.Decode(again).Definitions);
        });
    }

    private static void UnitRuleHostReplay()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var storage = new RuleExportStorage(); var port = game.UnitRuleEditor(new(storage, new EventExportStorage()));
        UnitHostApply(port, UnitRuleEditKind.Begin); UnitHostApply(port, UnitRuleEditKind.Rename, name: "Discarded"); UnitHostApply(port, UnitRuleEditKind.Cancel);
        var advance = game.AdvanceRuleEditor(new(storage)); RuleHostApply(advance, AdvanceRuleEditKind.Begin); RuleHostSource(advance, storage);
        RuleHostApply(advance, AdvanceRuleEditKind.Rename, name: "Technology"); RuleHostApply(advance, AdvanceRuleEditKind.Finish);
        var improvement = game.ImprovementRuleEditor(new(storage)); ImprovementHostApply(improvement, ImprovementRuleEditKind.Begin); ImprovementHostSource(improvement, storage);
        ImprovementHostApply(improvement, ImprovementRuleEditKind.Rename, name: "Building"); ImprovementHostApply(improvement, ImprovementRuleEditKind.Finish);
        UnitHostApply(port, UnitRuleEditKind.Begin); UnitHostSource(port, storage);
        UnitHostApply(port, UnitRuleEditKind.Fields, fields: port.Inspect()!.Rows[0].Fields with { Cost = int.MaxValue });
        UnitHostApply(port, UnitRuleEditKind.Abilities, abilities: new(0, 7));
        UnitHostApply(port, UnitRuleEditKind.Finish); UnitHostApply(port, UnitRuleEditKind.Finish);
        UnitHostApply(port, UnitRuleEditKind.Begin); UnitHostApply(port, UnitRuleEditKind.Rename, name: "Committed");
        storage.FailWrite = true; Equal(false, UnitHostApply(port, UnitRuleEditKind.Finish).Exported);
        var tape = RoundTripOwnerTape(recording.Capture()); storage.Files.Clear();
        using (var target = new GeneratedOwnerFixture()) using (var restored = target.Start(999)!)
        {
            SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => throw new Exception("No external files during replay"));
            SameNativeReplayWorld(source.Loaded!, target.Loaded!);
        }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.UnitRules { Output.WriteSucceeded: true });
        var original = (SinglePlayerReplayInput.UnitRules)tape.Frames[index].Input;
        foreach (var changed in new[] { original with { WorldSha256 = ReplayScript }, original with { DraftSha256 = ReplayScript }, original with { MediaSha256 = ReplayScript },
            original with { Output = original.Output with { Reads = new([]) } }, original with { Output = original.Output with { AttemptedSha256 = ReplayScript } },
            original with { Result = original.Result with { HomeBackup = !original.Result.HomeBackup } } })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var restored = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, restored, ReplayOwnerInitialization, _ => target.Storage));
        }
    }

    private static void UnitRuleHostNativeReplay()
    {
        foreach (bool fail in new[] { false, true }) WithScenarioCreationOwner((game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            // Use the admitted event editor to add retained unit-name references before recording.
            var events = game.EventEditor(new(_ => true, new EventExportStorage())); EventHostApply(events, EventWorldEditKind.Begin);
            foreach (var previous in events.Inspect()!.Events)
            { Equal(true, EventHostApply(events, EventWorldEditKind.DeleteTrigger, previous.Identity).Receipt.Accepted); }
            Equal(true, EventHostApply(events, EventWorldEditKind.AddTrigger, trigger: new EventTriggerEdit.Turn(-1)).Receipt.Accepted);
            EventHostApply(events, EventWorldEditKind.Finish);
            var entry = runtime.World.Events.Collection.At(runtime.World.Events.Collection.Count - 1);
            entry.SetString(0, new(runtime.Process.Rules.Definitions.Units[0].Identity.Name));
            using var recording = BeginFixtureNativeReplay(game);
            var storage = new RuleExportStorage(); var port = game.UnitRuleEditor(new(storage, new EventExportStorage { FailWrite = fail }));
            UnitHostApply(port, UnitRuleEditKind.Begin); UnitHostSource(port, storage); UnitHostApply(port, UnitRuleEditKind.Rename, name: "Scenario unit");
            var result = UnitHostApply(port, UnitRuleEditKind.Finish); Equal(true, result.Exported); Equal(!fail, result.EventsExported); Equal(1, result.RenamedReferences);
            Equal("Scenario unit", entry.Strings[0].Value);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(24u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
            int index = Enumerable.Range(0, document.Replay.Tape.Frames.Count).First(i => document.Replay.Tape.Frames[i].Input is SinglePlayerReplayInput.UnitRules { EventsOutput.WriteSucceeded: not null });
            var original = (SinglePlayerReplayInput.UnitRules)document.Replay.Tape.Frames[index].Input;
            foreach (var output in new[] { original.EventsOutput with { AttemptedSha256 = ReplayScript }, original.EventsOutput with { Reads = new([]) } })
            {
                var frames = document.Replay.Tape.Frames.ToArray(); frames[index] = frames[index] with { Input = original with { EventsOutput = output } };
                var corrupt = document with { Replay = document.Replay with { Tape = document.Replay.Tape with { Frames = new(frames) } } };
                Throws<InvalidDataException>(() => WithReplayedNativeScenario(corrupt, (_, _) => { }));
            }
            RestoreControlOwner(game, false, (_, target) => SameNativeReplayWorld(runtime, target));
            using var bytes = new MemoryStream();
            var save = new CallbackStorage { ReplaceFile = _ => new CallbackOutput(b => { bytes.Write(b); return true; }, () => true) };
            Equal(CoreSaveStatus.Success, game.SaveContinuation("renamed.oc2save", save));
            using var target = new LoadedOwnerFixture(); using var restored = ResumeNativeOwner(target, bytes.ToArray(), []);
            Equal("Scenario unit", target.Candidate!.World.Events.Collection.At(runtime.World.Events.Collection.Count - 1).Strings[0].Value);
        });
    }

    // S04 shared-name propagation retains matching native media and falls back only for changed filenames.
    private static void UnitRuleHostNativeMedia()
    {
        foreach (bool alias in new[] { false, true })
        {
            var pack = NativeEventPack(new(NativeEventRow("""{"type":"turn","turn":"every"}""", """{"playSound":{"sound":"sound.event"}}""")));
            var fixture = new EventFixture(); var played = new List<OpenCiv2.Formats.Content.ResolvedResource>();
            var native = new NativeScenarioEvents(pack, played.Add, _ => { });
            native.Install(fixture.World, NativeEventRules(), NativeEventNames()); fixture.BindMedia(native.WithClassicFallback(fixture.Media));
            var entry = fixture.World.Events.Collection.At(0); var old = native.CaptureBindings(fixture.World);
            var name = alias ? entry.Strings[ScenarioPresentationActions.WaveNameField] : new EventString("Old unit");
            string original = name.Value; entry.SetString(0, name); var values = entry.Values;
            Equal(1, ScenarioEventUnitNames.Rename(fixture.World.Events.Collection, original, "RENAMED"));
            Sequence(alias ? new[] { "RENAMED" } : Array.Empty<string>(), native.PreviewClassicWaves(fixture.World, fixture.World.Events.Collection));
            native.AcceptUnitRuleChanges(fixture.World);
            var accepted = native.CaptureBindings(fixture.World);
            Equal(old.Events, accepted.Events); Equal(old.Rules, accepted.Rules); Equal(values, entry.Values);
            Equal(alias ? null : "sound.event", accepted.EditedSounds![0]);
            Equal(alias, entry.Strings[0] == entry.Strings[ScenarioPresentationActions.WaveNameField]);
            fixture.World.Globals.GameOptions.Sound = true; fixture.Media.Waves.Add("scenario\\SOUND\\RENAMED.WAV");
            Equal(1, fixture.Presentation.Wave(entry)); Equal(alias ? 0 : 1, played.Count);
            var saved = NativeEventSnapshotCodec.Decode(NativeEventSnapshotCodec.Encode(native.Capture(fixture.World)));
            var target = new EventFixture(); var rebound = new NativeScenarioEvents(pack, _ => { }, _ => { });
            rebound.Restore(target.World, NativeEventRules(), NativeEventNames(), saved); Equal(saved, rebound.Capture(target.World));
            // Exact-world rebinding preserves aliases as well as the resource choice.
            var exact = new EventFixture(); exact.World.Events.Collection.Restore(fixture.World.Events.Collection.Capture()); exact.World.Events.Loaded = true;
            var exactNative = new NativeScenarioEvents(pack, _ => { }, _ => { }); exactNative.Rebind(exact.World, accepted);
            Equal(accepted, exactNative.CaptureBindings(exact.World)); Equal(fixture.World.Events.Collection.Capture(), exact.World.Events.Collection.Capture());
        }
    }

    private static void UnitRuleHostCodec()
    {
        var edit = new UnitRuleEdit((UnitRuleEditKind)999, 2, 3, -1, new(65535, -3, 256, 256, int.MinValue, int.MaxValue, 3, 4, 5, 6, 7, 8), "世界", new(-1, uint.MaxValue), "BAD");
        var output = new RuleFileOutput(new([new("HOME\\RULES.TXT", true, new([0, 255])), new("OTHER", false, null)]), false, "HOME\\RULES.BAK", null, ReplayScript);
        var input = new SinglePlayerReplayInput.UnitRules(edit, new(new(false, "invalid_edit"), 3, true, false, null, false, 19, true), output, output, ReplayScript, ReplayScript, ReplayScript);
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(24u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes)); BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
        var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 23);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.UnitRuleInputCost(input with { EventsOutput = output with { Reads = new(Enumerable.Repeat(output.Reads[0], 3)) } }));
        // Raw tape fits, but two independent sources retained per frame exceed the memory budget.
        var large = output with { Reads = new([new("source", true, new(new byte[1024 * 1024]))]) };
        var heavy = input with { Output = large, EventsOutput = large };
        var frames = new OwnedList<SinglePlayerReplayFrame>(Enumerable.Repeat(document.Tape.Frames[0] with { Input = heavy }, 17));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { Frames = frames } }));
        var improvement = new SinglePlayerReplayInput.ImprovementRules(new(ImprovementRuleEditKind.Begin, 0),
            new(new(true, ""), 1, true, false, null, false), large with { Reads = new([large.Reads[0], large.Reads[0]]) }, ReplayScript, ReplayScript);
        frames = new(Enumerable.Repeat(document.Tape.Frames[0] with { Input = improvement }, 17));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { Frames = frames } }));
    }

    private static void UnitRuleHostLanguageAndZeroRoad()
    {
        WithUnitEditorOwner(true, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var rules = runtime.Process.Rules.Definitions;
            var storage = new RuleExportStorage(); var port = game.UnitRuleEditor(new(storage, new EventExportStorage()));
            var cosmic = rules.Cosmic; rules.Cosmic = cosmic with { RoadMovementMultiplier = 0 };
            Equal(null, port.Inspect()!.MaximumMovement); Equal(0, port.Inspect()!.Rows.Count);
            Equal("invalid_rules", UnitHostApply(port, UnitRuleEditKind.Begin).Receipt.Code); Equal(true, game.Editor.Status.Available);
            rules.Cosmic = cosmic;
            Equal(true, port.Apply(new(UnitRuleEditKind.Begin, port.Inspect()!.Revision, Language: "FRE")).Receipt.Accepted);
            Equal("FRE", port.Inspect()!.Files!.Language); Equal("FRE", port.Inspect()!.EventFiles.Language);
            UnitHostSource(port, storage); Equal(true, UnitHostApply(port, UnitRuleEditKind.Finish).Exported);
            Equal(true, storage.Calls.Any(c => c.Contains("RULES.FRE", StringComparison.Ordinal)));
        });
    }
}
