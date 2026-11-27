using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ContentArchive NativeSnapshotArchive(JsonArray rows)
    {
        var input = new PackInput();
        input.Manifest["files"]!["events"] = input.Source("events.json", new JsonObject
        { ["format"] = "openciv2-events/1", ["events"] = rows.DeepClone() }.ToJsonString());
        var sound = input.Source("event.wav", [8, 6, 4, 2]); sound["id"] = "sound.event"; sound["kind"] = "audio";
        input.Manifest["resources"] = new JsonArray(sound);
        var archive = ContentArchive.Capture(input.Mount()); input.Files.Clear(); return archive;
    }

    private static void NativeEventSnapshotRoundTrip()
    {
        var pack = NativeEventPack(new(NativeEventRow("""{"type":"scenarioLoaded"}""")));
        var f = new EventFixture(); var native = new NativeScenarioEvents(pack, _ => { }, _ => { });
        native.Install(f.World, NativeEventRules(), NativeEventNames());
        var entry = f.World.Events.Collection.At(0);
        entry.Values.Actions = new()
        {
            Consumed = true,
            JustOnce = true,
            Text = true,
            MoveUnit = true,
            CreateUnit = true,
            ChangeMoney = true,
            PlayWaveFile = true,
            MakeAggression = true,
            PlayCdTrack = true,
            SuppressWonderMovies = true,
            ChangeTerrain = true,
            DestroyCivilization = true,
            GiveTechnology = true
        };
        entry.Values.WhoCiv = 6; entry.Values.WhomCiv = 2; entry.Values.MoneyAmount = int.MinValue;
        entry.Values.CreateLocations[9] = new(-17, int.MaxValue); entry.Values.MoveRectangle[3] = new(91, -8);
        entry.Values.TerrainRectangle[2] = new(77, 12); entry.Values.DenyNegotiation = true;
        entry.Values.CreateVeteran = true; entry.Values.AuxiliaryScalar = 123; entry.Values.MoveCount = -2;
        entry.SetString(4, new("世界 — saved text 😀")); entry.SetString(5, new("")); entry.SetString(7, new("after a hole\0retained"));
        var snapshot = native.Capture(f.World);
        byte[] bytes = NativeEventSnapshotCodec.Encode(snapshot);
        var restored = NativeEventSnapshotCodec.Decode(bytes);
        Equal(snapshot, restored); BytesEqual(bytes, NativeEventSnapshotCodec.Encode(restored));
        Equal(null, restored.Events[0].State.Strings[6]); Equal("", restored.Events[0].State.Strings[5]);
        entry.Strings[4].Value = "changed after capture"; entry.Values.CreateLocations[9] = default;
        Equal("世界 — saved text 😀", snapshot.Events[0].State.Strings[4]);
        Equal(new MapPoint(-17, int.MaxValue), snapshot.Events[0].State.Values.CreateLocations[9]);
        var emptyPack = NativeEventPack(new()); var emptyWorld = new EventFixture();
        var empty = new NativeScenarioEvents(emptyPack, _ => { }, _ => { });
        empty.Install(emptyWorld.World, NativeEventRules(), NativeEventNames());
        var emptySaved = NativeEventSnapshotCodec.Decode(NativeEventSnapshotCodec.Encode(empty.Capture(emptyWorld.World)));
        Equal(0, emptySaved.Events.Count);
        var emptyTarget = new EventFixture();
        new NativeScenarioEvents(emptyPack, _ => { }, _ => { }).Restore(emptyTarget.World, NativeEventRules(), NativeEventNames(), emptySaved);
        Equal(true, emptyTarget.World.Events.Loaded); Equal(0, emptyTarget.World.Events.Collection.Count);
    }

    private static void NativeEventSnapshotResume()
    {
        var loaded = NativeEventRow("""{"type":"scenarioLoaded"}""", """
            {"changeTreasury":{"receiver":{"civilizationSlot":1},"amount":7},
             "showText":{"lines":["原文",""]}}
            """, true);
        var city = NativeEventRow("""{"type":"cityTaken","cityName":"Target","attacker":{"special":"anybody"},"defender":{"special":"anybody"}}""", """
            {"playSound":{"sound":"sound.event"},"playMusic":{"track":2},
             "changeTreasury":{"receiver":{"special":"trigger-attacker"},"amount":5}}
            """); city["id"] = "event.city";
        var archive = NativeSnapshotArchive(new(loaded, city)); var pack = archive.Load();
        var f = new EventFixture(); var native = new NativeScenarioEvents(pack, _ => { }, _ => { });
        native.Install(f.World, NativeEventRules(), NativeEventNames()); f.BindMedia(native.WithClassicFallback(f.Media));
        f.World.Globals.GameOptions.Sound = true;
        using (var op = f.Triggers.BeginLoaded("native-save/loaded"))
        {
            Equal(true, op.Resume() is ScenarioText); Equal(false, f.World.Events.Collection.At(0).Values.Actions.Consumed);
            Equal(null, op.Resume(new(0))); Equal((int?)1, op.Result);
        }
        using (var op = f.Triggers.BeginTaken(() => "Target", 1, 2, "native-save/taken")) { FinishTrigger(op, 1); }
        var mutable = f.World.Events.Collection.At(1); mutable.Values.MoneyAmount = 9;
        mutable.SetString(4, new("Retained text after owner changes"));
        var bytes = NativeEventSnapshotCodec.Encode(native.Capture(f.World));
        // Restore into a new candidate using only the persisted source archive and runtime snapshot.
        var restoredPack = ContentArchiveCodec.Decode(ContentArchiveCodec.Encode(archive)).Load();
        var next = new EventFixture(); List<ResolvedResource> sounds = []; List<int> tracks = [];
        var resumed = new NativeScenarioEvents(restoredPack, sounds.Add, tracks.Add);
        resumed.Restore(next.World, NativeEventRules(), new(Enumerable.Repeat("Renamed civilization", 8)), NativeEventSnapshotCodec.Decode(bytes));
        next.BindMedia(resumed.WithClassicFallback(next.Media)); next.Media.FailProbe = true;
        next.World.Globals.GameOptions.Sound = true;
        next.World.Civilizations[1].Gold = f.World.Civilizations[1].Gold;
        int gold = next.World.Civilizations[1].Gold;
        using (var op = next.Triggers.BeginLoaded("native-resume/loaded")) { FinishTrigger(op, 1); }
        Equal(gold, next.World.Civilizations[1].Gold); Equal(0, next.Texts.Count);
        using (var op = next.Triggers.BeginTaken(() => "Target", 3, 2, "native-resume/other")) { FinishTrigger(op, 0); }
        Equal(0, sounds.Count);
        using (var op = next.Triggers.BeginTaken(() => "Target", 1, 2, "native-resume/same")) { FinishTrigger(op, 1); }
        Equal(gold + 9, next.World.Civilizations[1].Gold);
        Equal(restoredPack.Resources[0], sounds.Single()); Sequence(new[] { 2 }, tracks); Equal(0, next.Media.Calls.Count);
        Equal(1, next.World.Events.Collection.At(1).Values.WhoCiv); Equal(2, next.World.Events.Collection.At(1).Values.WhomCiv);
        Equal("Anybody", next.World.Events.Collection.At(1).Strings[2].Value);
        Equal("Retained text after owner changes", next.World.Events.Collection.At(1).Strings[4].Value);
        Equal(NativeEventSnapshotCodec.Decode(bytes), resumed.Capture(next.World));
    }

    private static void NativeEventSnapshotRestoreAdmission()
    {
        var first = NativeEventRow("""{"type":"scenarioLoaded"}""", """{"playSound":{"sound":"sound.event"}}""");
        var second = first.DeepClone(); second["id"] = "event.second";
        var pack = NativeEventPack(new(first, second));
        var original = new EventFixture(); var initial = new NativeScenarioEvents(pack, _ => { }, _ => { });
        initial.Install(original.World, NativeEventRules(), NativeEventNames()); var snapshot = initial.Capture(original.World);
        var target = new EventFixture(); var native = new NativeScenarioEvents(pack, _ => { }, _ => { });
        void Reject(NativeEventSnapshot changed)
        {
            Throws<InvalidDataException>(() => native.Restore(target.World, NativeEventRules(), NativeEventNames(), changed));
            Equal(false, target.World.Events.Loaded); Equal(0, target.World.Events.Collection.Count); Equal(null, native.Catalog);
        }
        Reject(snapshot with { Owner = snapshot.Owner with { Id = "different.owner" } });
        Reject(snapshot with { Source = snapshot.Source with { Sha256 = new('a', 64) } });
        Reject(snapshot with { Events = new([]) });
        Reject(snapshot with { Events = new([snapshot.Events[0] with { Id = "different.event" }, snapshot.Events[1]]) });
        Reject(snapshot with { Events = new(snapshot.Events.Reverse()) });
        var strings = snapshot.Events[1].State.Strings.ToArray(); strings[34] = "other.wav";
        Reject(snapshot with { Events = new([snapshot.Events[0], snapshot.Events[1] with { State = snapshot.Events[1].State with { Strings = new(strings) } }]) });
        target.World.Events.Loaded = true;
        Throws<InvalidOperationException>(() => native.Restore(target.World, NativeEventRules(), NativeEventNames(), snapshot));
        target.World.Events.Loaded = false;
        native.Restore(target.World, NativeEventRules(), NativeEventNames(), snapshot);
        Equal(snapshot, native.Capture(target.World));
        Throws<InvalidOperationException>(() => native.Restore(target.World, NativeEventRules(), NativeEventNames(), snapshot));
        Throws<InvalidOperationException>(() => native.Capture(original.World));
        target.World.Events.Collection.Reset();
        Throws<InvalidOperationException>(() => native.Capture(target.World));
    }

    private static void NativeEventSnapshotCodecAdmission()
    {
        var pack = NativeEventPack(new(NativeEventRow("""{"type":"scenarioLoaded"}""")));
        var f = new EventFixture(); var native = new NativeScenarioEvents(pack, _ => { }, _ => { });
        native.Install(f.World, NativeEventRules(), NativeEventNames()); var snapshot = native.Capture(f.World);
        byte[] bytes = NativeEventSnapshotCodec.Encode(snapshot);
        var damaged = bytes.ToArray(); damaged[15] ^= 1;
        Throws<InvalidDataException>(() => NativeEventSnapshotCodec.Decode(damaged));
        Throws<InvalidDataException>(() => NativeEventSnapshotCodec.Decode(bytes.AsSpan(0, 50)));
        Throws<InvalidDataException>(() => NativeEventSnapshotCodec.Encode(snapshot with { Events = new([snapshot.Events[0], snapshot.Events[0]]) }));
        var strings = snapshot.Events[0].State.Strings.ToArray(); strings[4] = new('x', NativeEventSnapshotCodec.MaximumStringBytes + 1);
        Throws<InvalidDataException>(() => NativeEventSnapshotCodec.Encode(snapshot with
        {
            Events = new([snapshot.Events[0] with
            { State = snapshot.Events[0].State with { Strings = new(strings) } }])
        }));
        int record = 8 + 4 + new[] { snapshot.Owner.Id, snapshot.Owner.Revision, snapshot.Owner.Sha256,
            snapshot.Source.Path, snapshot.Source.Identity, snapshot.Source.Sha256, snapshot.Events[0].Id }.Sum(s => 4 + Encoding.UTF8.GetByteCount(s));
        var noncanonical = bytes.ToArray(); noncanonical[record + 8] = 1; // F06 string pointer marker is not native scalar state.
        SHA256.HashData(noncanonical.AsSpan(0, noncanonical.Length - 32)).CopyTo(noncanonical, noncanonical.Length - 32);
        Throws<InvalidDataException>(() => NativeEventSnapshotCodec.Decode(noncanonical));
        byte[] trailing = [.. bytes[..^32], 0];
        Throws<InvalidDataException>(() => NativeEventSnapshotCodec.Decode([.. trailing, .. SHA256.HashData(trailing)]));
        byte[] truncated = bytes[..(record + 20)];
        Throws<InvalidDataException>(() => NativeEventSnapshotCodec.Decode([.. truncated, .. SHA256.HashData(truncated)]));
    }
}
