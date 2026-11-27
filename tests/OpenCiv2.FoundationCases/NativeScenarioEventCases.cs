using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Native content §8, F06 §11 and S02 §10: explicit resource/source ownership.
    private static OwnedList<string> NativeEventNames() => new(Enumerable.Range(0, 8).Select(i => "Civ" + i));

    private static void NativeScenarioMediaBindings()
    {
        var pack = NativeEventPack(new(NativeEventRow("""{"type":"scenarioLoaded"}""",
            """{"playSound":{"sound":"sound.event"},"playMusic":{"track":1}}""")));
        var f = new EventFixture(); List<ResolvedResource> sounds = []; List<int> tracks = [];
        var native = new NativeScenarioEvents(pack, sounds.Add, tracks.Add);
        native.Install(f.World, NativeEventRules(), NativeEventNames());
        var media = native.WithClassicFallback(f.Media); f.BindMedia(media);
        var entry = f.World.Events.Collection.At(0);
        f.World.Globals.GameOptions.Sound = false;
        Equal(0, f.Presentation.Wave(entry)); Equal(0, sounds.Count);
        f.World.Globals.GameOptions.Sound = true; f.Media.FailProbe = true;
        Equal(1, f.Presentation.Wave(entry)); Equal(pack.Resources[0], sounds.Single());
        Equal(1, f.Presentation.Cd(entry)); Sequence(new[] { 1 }, tracks); Equal(0, f.Media.Calls.Count);
        entry.SetString(34, new("renamed.wav"));
        Throws<InvalidOperationException>(() => f.Presentation.Wave(entry)); Equal(1, sounds.Count); Equal(0, f.Media.Calls.Count);
        entry.SetString(34, new("event.wav")); entry.Values.CdTrack = 0;
        Throws<InvalidOperationException>(() => f.Presentation.Cd(entry)); Equal(1, tracks.Count);
        f.World.Events.Collection.Reset();
        Throws<InvalidOperationException>(() => f.Presentation.Wave(entry));
        Throws<InvalidOperationException>(() => f.Presentation.Cd(entry));
        // A new classic record with the same filename is not the removed native record.
        var classic = f.Text(); classic.SetString(34, new("event.wav")); classic.Values.CdTrack = 2;
        f.Media.FailProbe = false; f.Media.Waves.Add("scenario\\SOUND\\event.wav"); f.Media.Counts.Enqueue(10);
        Equal(1, f.Presentation.Wave(classic)); Equal(1, f.Presentation.Cd(classic));
        Sequence(new[] { "probe:scenario\\SOUND\\event.wav", "wave:scenario\\SOUND\\event.wav", "count", "cd:2:True" }, f.Media.Calls);
        Equal(1, sounds.Count); Equal(1, tracks.Count);
        Throws<InvalidOperationException>(() => native.Install(f.World, NativeEventRules(), NativeEventNames()));
        // Equal paths in another candidate still carry that candidate's declared owner and bytes.
        var otherPack = NativeEventPack(new(NativeEventRow("""{"type":"scenarioLoaded"}""",
            """{"playSound":{"sound":"sound.event"}}""")), "authored.other", [9, 8]);
        var other = new EventFixture();
        var otherNative = new NativeScenarioEvents(otherPack, sounds.Add, tracks.Add);
        otherNative.Install(other.World, NativeEventRules(), NativeEventNames());
        other.BindMedia(otherNative.WithClassicFallback(other.Media)); other.World.Globals.GameOptions.Sound = true;
        Equal(1, other.Presentation.Wave(other.World.Events.Collection.At(0)));
        Equal(otherPack.Resources[0], sounds[1]); Equal("authored.other", sounds[1].File.Owner.Id);
        Sequence(new byte[] { 9, 8 }, sounds[1].File.Bytes);
        Equal(0, other.Media.Calls.Count);
    }

    private static void NativeScenarioInstallAdmission()
    {
        var pack = NativeEventPack(new(NativeEventRow("""{"type":"scenarioLoaded"}""",
            """{"playSound":{"sound":"sound.event"}}""")));
        var world = new EventFixture().World; var existing = world.Events.Collection.Append();
        existing.Values.Actions.Consumed = true; existing.Values.WhoCiv = 6;
        world.Events.Loaded = true;
        var native = new NativeScenarioEvents(pack, _ => throw new IOException(), _ => { });
        Throws<InvalidOperationException>(() => native.Install(world, NativeEventRules(), NativeEventNames()));
        Equal(existing, world.Events.Collection.At(0)); Equal(6, existing.Values.WhoCiv); Equal(true, existing.Values.Actions.Consumed);
        Equal(null, native.Catalog);
        world.Events.Loaded = false;
        var bad = new NativeScenarioEvents(NativeEventPack(new(NativeEventRow("""{"type":"unknown"}"""))), _ => { }, _ => { });
        ContentError("invalid-content", () => bad.Install(world, NativeEventRules(), NativeEventNames()));
        Equal(existing, world.Events.Collection.At(0)); Equal(false, world.Events.Loaded); Equal(null, bad.Catalog);
        native.Install(world, NativeEventRules(), NativeEventNames());
        Equal(true, world.Events.Loaded); Equal(false, world.Events.Collection.Contains(existing));
        world.Globals.GameOptions.Sound = true; var classic = new ScenarioMedia { FailProbe = true };
        var presentation = new ScenarioPresentationActions(world, native.WithClassicFallback(classic), lines => lines, () => { });
        Throws<IOException>(() => presentation.Wave(world.Events.Collection.At(0)));
        Equal(0, classic.Calls.Count); // A failed native playback never retries a classic path.
    }

    private static void NativeScenarioRetainedLoad()
    {
        foreach (bool music in new[] { true, false })
        {
            using var f = new RetainedLoadFixture(); List<ResolvedResource> sounds = []; List<int> tracks = [];
            var pack = NativeEventPack(new(NativeEventRow("""{"type":"scenarioLoaded"}""", """
                {"playSound":{"sound":"sound.event"},"playMusic":{"track":1},
                 "changeTreasury":{"receiver":{"civilizationSlot":1},"amount":23},
                 "showText":{"lines":["Native loaded",""]}}
                """, true)));
            var native = new NativeScenarioEvents(pack, sounds.Add, tracks.Add);
            f.Load.Services = f.Load.Services with
            {
                NativeEvents = native,
                LoadEvents = () => throw new InvalidOperationException("Native selection must not parse classic events")
            };
            f.Load.ResourceExists = false;
            f.Load.File.Runtime.Process.OrdinaryPreferences.GameOptions.Music = music;
            f.Events.BindMedia(native.WithClassicFallback(f.Events.Media));
            using var op = f.Begin(); var pending = op.Resume();
            Equal(true, f.World.Events.Loaded); Equal(1, f.World.Events.Collection.Count); Equal(true, native.Catalog is not null);
            Equal(false, f.Load.File.Trace.Any(s => s.Contains("EVENTS.", StringComparison.Ordinal)));
            if (music)
            {
                Equal(true, pending is ScenarioText); Equal(pending, op.Resume());
                Sequence(new[] { "Native loaded", "" }, f.Events.Texts.Single());
                Equal(33, f.World.Civilizations[1].Gold); Equal(pack.Resources[0], sounds.Single()); Sequence(new[] { 1 }, tracks);
                Equal(false, f.World.Events.Collection.At(0).Values.Actions.Consumed); Equal(false, f.Load.File.Trace.Contains("music"));
                Equal(null, op.Resume(new(0))); Equal(true, f.World.Events.Collection.At(0).Values.Actions.Consumed);
            }
            else
            {
                Equal(null, pending); Equal(10, f.World.Civilizations[1].Gold); Equal(0, sounds.Count); Equal(0, tracks.Count);
                Equal(false, f.World.Events.Collection.At(0).Values.Actions.Consumed);
            }
            Equal(true, op.Completed); Equal((CoreLoadStatus?)CoreLoadStatus.Success, op.Result);
            Equal(true, f.Load.File.Trace.Contains("music")); Equal(false, f.World.Entities.Units.Storage[0].Token.Occupied);
            Equal(0, f.Events.Media.Calls.Count);
        }
    }

    private static void NativeScenarioLoadSavedState()
    {
        using var f = new LoadDialogFixture();
        f.File.Bytes = ClassicFiles.EncodeStoredSave(DialogSave(true) with
        {
            Events = new([new(new() { Actions = 0x80000021, WhoCiv = 6, WhomCiv = 2 }, new(new OwnedList<byte>?[35]))])
        });
        // An invalid fresh source is deliberately irrelevant when the file has runtime events.
        var native = new NativeScenarioEvents(NativeEventPack(new(NativeEventRow("""{"type":"unknown"}"""))), _ => { }, _ => { });
        f.Services = f.Services with { NativeEvents = native, LoadEvents = () => throw new Exception("Saved events replaced") };
        Equal((CoreLoadStatus?)CoreLoadStatus.Success, f.Load()); Equal(null, native.Catalog);
        Equal(6, f.File.Runtime.World.Events.Collection.At(0).Values.WhoCiv);
        Equal(2, f.File.Runtime.World.Events.Collection.At(0).Values.WhomCiv);
        Equal(StateConversion.DecodeEventActions(0x80000021U), f.File.Runtime.World.Events.Collection.At(0).Values.Actions);
        Equal(false, f.File.Trace.Any(s => s.Contains("EVENTS.", StringComparison.Ordinal)));
    }
}
