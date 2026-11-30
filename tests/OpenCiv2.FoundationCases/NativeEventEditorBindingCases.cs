using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void RehashEditedEvents(byte[] bytes) => SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);

    // S03 accepted edits with declared native resources. These are cleanroom format/owner tests,
    // not evidence for trusted editor admission, replay or desktop controls.
    private static void NativeEditedEventBindings()
    {
        var first = NativeEventRow("""{"type":"turn","turn":"every"}""", """{"playSound":{"sound":"sound.event"}}""");
        var second = NativeEventRow("""{"type":"scenarioLoaded"}"""); second["id"] = "editor.event.3";
        var pack = NativeEventPack(new(first, second)); var f = new EventFixture();
        List<ResolvedResource> waves = []; List<int> music = [];
        var native = new NativeScenarioEvents(pack, waves.Add, music.Add);
        native.Install(f.World, NativeEventRules(), NativeEventNames()); f.BindMedia(native.WithClassicFallback(f.Media));
        var original = native.Capture(f.World); var choices = native.InspectBindings(f.World);
        var removed = f.World.Events.Collection.At(1);
        using (var cancelled = EventEditor(f.World.Events))
        {
            Equal(EventEditResult.Applied, cancelled.DeleteTrigger(choices[1].Identity));
            Throws<InvalidOperationException>(() => native.Capture(f.World));
            Throws<InvalidDataException>(() => native.AcceptEditorChanges(f.World, choices));
            cancelled.Cancel();
        }
        Equal(original, native.Capture(f.World));
        using var editor = EventEditor(f.World.Events);
        Equal(EventEditResult.Applied, editor.DeleteTrigger(choices[1].Identity));
        ulong added = AddEvent(editor, new EventTriggerEdit.Turn(-1));
        Equal(EventEditResult.Applied, editor.AddAction(added, new EventActionEdit.PlayWaveFile("classic")));
        Equal(EventEditResult.Applied, editor.AddAction(added, new EventActionEdit.PlayCdTrack(3)));
        var accepted = new OwnedList<NativeEventSoundBinding>([choices[0], new(added, null)]);
        Throws<InvalidDataException>(() => native.AcceptEditorChanges(f.World, new([choices[0], new(added + 1, null)])));
        Throws<InvalidDataException>(() => native.AcceptEditorChanges(f.World, new([choices[0], new(added, "unknown.sound")])));
        Throws<InvalidDataException>(() => native.AcceptEditorChanges(f.World, new([choices[0], new(added, "sound.event")])));
        Throws<InvalidOperationException>(() => native.Capture(f.World));
        native.AcceptEditorChanges(f.World, accepted);
        // A failed EVENTS export closes editing but retains the accepted graph and media choices.
        Throws<IOException>(() => editor.Finish(() => throw new IOException("Output unavailable")));
        var saved = native.Capture(f.World);
        Equal("editor.event.3.1", saved.Events[1].Id); Sequence(new string?[] { "sound.event", null }, saved.EditedSounds!);
        Equal(accepted, native.InspectBindings(f.World));
        f.World.Globals.GameOptions.Sound = true;
        Throws<InvalidOperationException>(() => f.Presentation.Wave(removed));
        Equal(0, f.Media.Calls.Count);
        f.Media.Waves.Add("scenario\\SOUND\\CLASSIC.WAV");
        Equal(1, f.Presentation.Wave(f.World.Events.Collection.At(0)));
        Equal(1, f.Presentation.Wave(f.World.Events.Collection.At(1)));
        Equal(1, f.Presentation.Cd(f.World.Events.Collection.At(1)));
        Equal(pack.Resources.Single(r => r.Id == "sound.event"), waves.Single()); Sequence(new[] { 3 }, music);
        Sequence(new[] { "probe:scenario\\SOUND\\CLASSIC.WAV", "wave:scenario\\SOUND\\CLASSIC.WAV" }, f.Media.Calls);
        f.World.Events.Collection.Append(); Throws<InvalidOperationException>(() => native.Capture(f.World));
    }

    private static void NativeEditedEventSnapshot()
    {
        var pack = NativeEventPack(new(NativeEventRow("""{"type":"scenarioLoaded"}""", """{"playSound":{"sound":"sound.event"}}""")));
        var f = new EventFixture(); var native = new NativeScenarioEvents(pack, _ => { }, _ => { });
        native.Install(f.World, NativeEventRules(), NativeEventNames());
        var exact = native.Capture(f.World); Equal("OC2EVT01", Encoding.ASCII.GetString(NativeEventSnapshotCodec.Encode(exact), 0, 8));
        using (var editor = EventEditor(f.World.Events))
        {
            ulong id = AddEvent(editor, new EventTriggerEdit.Turn(7));
            Equal(EventEditResult.Applied, editor.AddAction(id, new EventActionEdit.ChangeMoney(1, 12)));
            Equal(EventEditResult.Applied, editor.AddAction(id, new EventActionEdit.JustOnce()));
            native.AcceptEditorChanges(f.World, new([new(f.World.Events.Collection.At(0).Identity, "sound.event"), new(id, null)]));
            Equal(EventEditorFinish.Exported, editor.Finish(() => { }));
        }
        var saved = native.Capture(f.World); byte[] bytes = NativeEventSnapshotCodec.Encode(saved);
        Equal("OC2EVT02", Encoding.ASCII.GetString(bytes, 0, 8)); Equal(saved, NativeEventSnapshotCodec.Decode(bytes));
        BytesEqual(bytes, NativeEventSnapshotCodec.Encode(NativeEventSnapshotCodec.Decode(bytes)));
        var next = new EventFixture(); var restored = new NativeScenarioEvents(pack, _ => { }, _ => { });
        restored.Restore(next.World, NativeEventRules(), NativeEventNames(), NativeEventSnapshotCodec.Decode(bytes));
        Equal(saved, restored.Capture(next.World));
        int gold = next.World.Civilizations[1].Gold;
        using (var op = next.Triggers.BeginTurn(7, "edited-snapshot")) { FinishTrigger(op, 1); }
        using (var op = next.Triggers.BeginTurn(7, "edited-once")) { FinishTrigger(op, 1); }
        Equal(gold + 12, next.World.Civilizations[1].Gold); next.Consumed();
        var target = new EventFixture(); var unbound = new NativeScenarioEvents(pack, _ => { }, _ => { });
        void Reject(NativeEventSnapshot invalid)
        {
            Throws<InvalidDataException>(() => unbound.Restore(target.World, NativeEventRules(), NativeEventNames(), invalid));
            Equal(0, target.World.Events.Collection.Count); Equal(false, target.World.Events.Loaded); Equal(null, unbound.Catalog);
        }
        Reject(saved with { EditedSounds = null });
        Reject(saved with { EditedSounds = new(["sound.event"]) });
        Reject(saved with { EditedSounds = new(["missing.sound", null]) });
        Reject(saved with { Events = new([saved.Events[0], saved.Events[1] with { Id = saved.Events[0].Id }]) });
        var strings = saved.Events[0].State.Strings.ToArray(); strings[34] = "wrong.wav";
        Reject(saved with { Events = new([saved.Events[0] with { State = saved.Events[0].State with { Strings = new(strings) } }, saved.Events[1]]) });
        Throws<InvalidDataException>(() => NativeEventSnapshotCodec.Encode(saved with { EditedSounds = new([]) }));
        var downgraded = bytes.ToArray(); downgraded[7] = (byte)'1'; RehashEditedEvents(downgraded);
        Throws<InvalidDataException>(() => NativeEventSnapshotCodec.Decode(downgraded));
        // Exact-world rebind preserves the logical IDs and sparse string aliases.
        var entry = f.World.Events.Collection.At(1); var alias = new EventString("tail"); entry.SetString(6, alias); entry.SetString(7, alias);
        var clone = new EventFixture(); clone.World.Events.Collection.Restore(f.World.Events.Collection.Capture()); clone.World.Events.Loaded = true;
        var rebound = new NativeScenarioEvents(pack, _ => { }, _ => { }); rebound.Rebind(clone.World, native.CaptureBindings(f.World));
        Equal(f.World.Events.Collection.Capture(), clone.World.Events.Collection.Capture());
        Equal(native.CaptureBindings(f.World), rebound.CaptureBindings(clone.World));
        using var empty = EventEditor(f.World.Events);
        foreach (var item in empty.Inspect()) { Equal(EventEditResult.Applied, empty.DeleteTrigger(item.Identity)); }
        native.AcceptEditorChanges(f.World, new([])); Equal(EventEditorFinish.Exported, empty.Finish(() => { }));
        var emptySaved = NativeEventSnapshotCodec.Decode(NativeEventSnapshotCodec.Encode(native.Capture(f.World)));
        var emptyTarget = new EventFixture(); new NativeScenarioEvents(pack, _ => { }, _ => { }).Restore(emptyTarget.World, NativeEventRules(), NativeEventNames(), emptySaved);
        Equal(0, emptyTarget.World.Events.Collection.Count); Equal(true, emptyTarget.World.Events.Loaded); Equal(0, emptySaved.EditedSounds!.Count);
    }

    // Author the documented extension on a real existing owner. The UI/host editor port is not
    // implemented yet; this exercises the new wire format and actual cold restoration directly.
    private static byte[] EditedOwnerEnvelope(byte[] original, byte[] world, OwnedList<string> previous,
        NativeEventBindingState bindings, bool hotseat)
    {
        byte[] Strings(IEnumerable<string?> strings)
        {
            var values = strings.ToArray(); var output = new ByteWriter(); output.I32(values.Length);
            foreach (string? value in values)
            { output.I32(value?.Length ?? -1); if (value is not null) { foreach (char c in value) { output.U16(c); } } }
            return output.ToArray();
        }
        int header = original.AsSpan().StartsWith("OC2OWN13"u8) ? 16 : 8;
        var reader = new ByteReader(original.AsSpan(header, original.Length - header - 32));
        var blocks = new List<byte[]>();
        while (!reader.Remaining.IsEmpty) { blocks.Add(reader.Take(reader.I32()).ToArray()); }
        int metadataIndex = hotseat ? 4 : 5; byte[] metadata = blocks[metadataIndex], oldIds = Strings(previous);
        int offset = metadata.AsSpan().IndexOf(oldIds); Equal(true, offset >= 0);
        Equal(-1, metadata.AsSpan(offset + oldIds.Length).IndexOf(oldIds));
        int rules = offset + oldIds.Length; Equal((byte)1, metadata[rules]);
        int names = rules + 5 + BinaryPrimitives.ReadInt32LittleEndian(metadata.AsSpan(rules + 1));
        int count = BinaryPrimitives.ReadInt32LittleEndian(metadata.AsSpan(names)); Equal(8, count);
        int end = names + 4;
        for (int i = 0; i < count; ++i) { end += 4 + 2 * BinaryPrimitives.ReadInt32LittleEndian(metadata.AsSpan(end)); }
        blocks[metadataIndex] = [.. metadata[..offset], .. Strings(bindings.Events), .. metadata[rules..end],
            .. Strings(bindings.EditedSounds!), .. metadata[end..]];
        blocks[0] = world;
        var output = new ByteWriter(); output.Append(hotseat ? "OC2HOT09"u8 : "OC2OWN14"u8); output.Append(original.AsSpan(0, header));
        foreach (byte[] block in blocks) { output.I32(block.Length); output.Append(block); }
        output.Append(SHA256.HashData(output.ToArray())); return output.ToArray();
    }

    private static (OwnedList<string> Previous, NativeEventBindingState Bindings) EditOwnerEvents(SessionRuntime runtime, ResolvedPack pack)
    {
        var rules = runtime.Process.Rules.Definitions.Snapshot(); var names = NativeEventNames();
        var catalog = NativeEventContent.Load(pack, rules, names);
        var ids = new OwnedList<string>(catalog.Events.Select(e => e.Id));
        var native = new NativeScenarioEvents(pack, _ => { }, _ => { });
        native.Rebind(runtime.World, new(catalog.Source.Owner, catalog.Source.Receipt, ids, rules, names));
        using var editor = EventEditor(runtime.World.Events);
        foreach (var entry in editor.Inspect()) { Equal(EventEditResult.Applied, editor.DeleteTrigger(entry.Identity)); }
        ulong id = AddEvent(editor, new EventTriggerEdit.Turn(-1));
        Equal(EventEditResult.Applied, editor.AddAction(id, new EventActionEdit.ChangeMoney(2, 17)));
        Equal(EventEditResult.Applied, editor.AddAction(id, new EventActionEdit.JustOnce()));
        native.AcceptEditorChanges(runtime.World, new([new(id, null)]));
        Equal(EventEditorFinish.Exported, editor.Finish(() => { }));
        return (ids, native.CaptureBindings(runtime.World));
    }

    private static void NativeEditedEventOwner()
    {
        using var f = new LoadedOwnerFixture(); var selection = NativeOwnerSelection(f, []);
        using var game = StartNativeOwner(f, selection); var runtime = f.Candidate!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        byte[] original = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
        var edit = EditOwnerEvents(runtime, selection.Content.Load());
        byte[] world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
        byte[] bytes = EditedOwnerEnvelope(original, world, edit.Previous, edit.Bindings, false);
        var saved = NativeScenarioOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(saved));
        WithRestoredNativeOwnerState(saved, (restored, target) =>
        {
            BytesEqual(world, NativeWorldCodec.Encode(target.World, target.Process));
            BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(restored.Game.CaptureNativeScenarioOwner()));
            Equal(1, target.World.Events.Collection.Count); Equal(17, target.World.Events.Collection.At(0).Values.MoneyAmount);
        });
        byte[] stripped = bytes[8..]; RehashEditedEvents(stripped);
        Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(stripped));
        byte[] damaged = bytes.ToArray(); damaged[15] = (byte)'x'; RehashEditedEvents(damaged);
        Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(damaged));
    }

    private static void NativeEditedEventHotseatOwner()
    {
        using var f = new HotseatScenarioFixture(protect: false); var selection = NativeHotseatSelection(f, []);
        var game = StartNativeHotseat(f, selection).Game!; PumpHotseatOwner(game, () => game.CanSave);
        byte[] original = NativeHotseatOwnerStateCodec.Encode(game.CaptureNativeOwner());
        var edit = EditOwnerEvents(f.Runtime, selection.Content.Load());
        byte[] world = NativeWorldCodec.Encode(f.Runtime.World, f.Runtime.Process);
        byte[] bytes = EditedOwnerEnvelope(original, world, edit.Previous, edit.Bindings, true);
        var saved = NativeHotseatOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeHotseatOwnerStateCodec.Encode(saved));
        using var next = new HotseatNativeRestoreFixture();
        var restored = next.Restore(saved, playWave: _ => { }, playMusic: _ => { });
        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
        BytesEqual(world, NativeWorldCodec.Encode(next.Runtime.World, next.Runtime.Process));
        Equal(1, next.Runtime.World.Events.Collection.Count);
        var again = restored.CaptureNativeOwner(); Equal(true, NativeHotseatOwnerStateCodec.Encode(again).AsSpan().StartsWith("OC2HOT09"u8));
        byte[] stripped = bytes[8..]; RehashEditedEvents(stripped);
        Throws<InvalidDataException>(() => NativeHotseatOwnerStateCodec.Decode(stripped));
    }
}
