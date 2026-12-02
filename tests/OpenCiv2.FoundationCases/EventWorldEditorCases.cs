using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static EventWorldResult EventHostApply(IEventWorldEditor port, EventWorldEditKind kind,
        ulong target = 0, EventTriggerEdit? trigger = null, EventActionEdit? action = null, EventActionKind? actionKind = null)
    {
        var view = port.Inspect()!;
        return port.Apply(new(kind, view.Revision, kind == EventWorldEditKind.Begin ? 0 : view.Session, target, trigger, action, actionKind));
    }
    private static ulong EventHostAdd(IEventWorldEditor port, EventTriggerEdit trigger)
    {
        var result = EventHostApply(port, EventWorldEditKind.AddTrigger, trigger: trigger);
        Equal(true, result.Receipt.Accepted); return result.AddedEvent;
    }
    // S03 §§8–12: only an explicit trusted owner can hold the world for live editing.
    private static void EventHostAdmission()
    {
        foreach (bool ordinary in new[] { true, false }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            var storage = new EventExportStorage(); var port = game.EventEditor(new(n => n == "Rome", storage));
            Equal(null, port.Inspect()); Equal("editor_disabled", port.Apply(new(EventWorldEditKind.Begin, 0)).Receipt.Code);
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            var view = port.Inspect()!; Equal(8, view.Civilizations.Count); Equal(62, view.Units.Count);
            Equal(view, port.Inspect()); Equal(true, port.KnownCityName("Rome")); Equal(false, port.KnownCityName("Unknown"));
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            Equal("invalid_language", port.Apply(new(EventWorldEditKind.Begin, view.Revision, Language: "BAK")).Receipt.Code);
            Equal("stale_target", port.Apply(new(EventWorldEditKind.Begin, view.Revision - 1)).Receipt.Code);
            Equal("invalid_edit", port.Apply(new(EventWorldEditKind.Begin, view.Revision, Event: 1)).Receipt.Code);
            var pending = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer));
            Equal("editor_busy", port.Apply(new(EventWorldEditKind.Begin, view.Revision)).Receipt.Code);
            Equal(true, game.Player.Cancel(pending.Correlation.Command).Accepted); game.AdvanceOne();
            Equal(true, EventHostApply(port, EventWorldEditKind.Begin).Receipt.Accepted);
            Equal(false, game.CanSaveContinuation);
            Equal(false, game.Editor.Status.Available); Equal(false, game.Editor.Status.ControlAvailable);
            Equal("editor_busy", game.Editor.Apply(new(WorldEditKind.ToggleMode)).Code);
            Equal("editor_busy", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
            if (!ordinary)
            {
                var scenario = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, [SessionRuntime.ScenarioMoney]));
                Equal("editor_busy", scenario.Submit(ScenarioMoneyRequest(7)).Code);
                game.Revoke(scenario.Identity);
            }
            Equal(false, game.AdvanceOne()); Equal(false, ordinary ? game.CanCaptureNativeOwner : game.CanCaptureNativeScenarioOwner);
            Throws<InvalidOperationException>(() => game.SaveClassic("blocked.sav", new CallbackStorage()));
            Throws<InvalidOperationException>(() => game.RequestStop());
            var session = port.Inspect()!.Session;
            Equal("stale_editor", port.Apply(new(EventWorldEditKind.Cancel, port.Inspect()!.Revision, session + 1)).Receipt.Code);
            // Multiple host handles share the active session, including its services and audit state.
            var other = game.EventEditor(new(_ => throw new Exception("Inactive service"), new EventExportStorage()));
            ulong id = EventHostAdd(port, new EventTriggerEdit.CityTaken(new("Rome"), 1, 2));
            Equal(port.Inspect(), other.Inspect());
            Equal("editor_busy", EventHostApply(other, EventWorldEditKind.Begin).Receipt.Code);
            Equal(true, EventHostApply(other, EventWorldEditKind.DeleteTrigger, id).Receipt.Accepted);
            Equal(true, EventHostApply(other, EventWorldEditKind.Cancel).Receipt.Accepted);
            Equal(true, game.Editor.Status.Available); Equal(0, storage.Calls.Count);
            Equal(true, EventHostApply(port, EventWorldEditKind.Begin).Session > session);
            Equal(true, EventHostAdd(port, new EventTriggerEdit.Turn(10)) > id);
            Equal(true, EventHostApply(port, EventWorldEditKind.Cancel).Receipt.Accepted);
            var collection = runtime.World.Events.Collection; int count = collection.Count;
            EventHostApply(port, EventWorldEditKind.Begin); EventHostAdd(port, new EventTriggerEdit.Turn(11));
            game.Dispose(); Equal(count, collection.Count); Equal(0, storage.Calls.Count);
        });
    }

    private static void EventHostFinish()
    {
        foreach (bool ordinary in new[] { true, false }) foreach (int failure in Enumerable.Range(0, 5))
            WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var storage = new EventExportStorage { FailRead = failure == 1, FailWrite = failure == 2, Previous = failure == 3 ? "malformed old file"u8.ToArray() : null };
                var port = game.EventEditor(new(n => n == "Rome", storage));
                var original = runtime.World.Events.Collection.Count == 0 ? null : runtime.World.Events.Collection.At(0);
                bool loaded = runtime.World.Events.Loaded;
                Equal(true, EventHostApply(port, EventWorldEditKind.Begin).Receipt.Accepted);
                if (original is not null) { Equal(true, EventHostApply(port, EventWorldEditKind.DeleteTrigger, original.Identity).Receipt.Accepted); }
                ulong cancelled = EventHostAdd(port, new EventTriggerEdit.Turn(4));
                Equal(true, EventHostApply(port, EventWorldEditKind.Cancel).Receipt.Accepted);
                if (original is not null) { Equal(true, ReferenceEquals(original, runtime.World.Events.Collection.At(0))); }
                Equal(0, storage.Calls.Count); Equal(loaded, runtime.World.Events.Loaded);
                EventHostApply(port, EventWorldEditKind.Begin);
                if (original is not null) { EventHostApply(port, EventWorldEditKind.DeleteTrigger, original.Identity); }
                ulong id = EventHostAdd(port, new EventTriggerEdit.Turn(7)); Equal(true, id > cancelled);
                Equal(true, EventHostApply(port, EventWorldEditKind.AddAction, id, action: new EventActionEdit.ChangeMoney(1, 25)).Receipt.Accepted);
                Equal(true, EventHostApply(port, EventWorldEditKind.AddAction, id, action: new EventActionEdit.CreateUnit(0, 1, false,
                    new("Rome"), new(Enumerable.Range(0, 10).Select(i => new MapPoint(i, i))))).Receipt.Accepted);
                var creation = port.Inspect()!.Events.Single(e => e.Identity == id).Actions.Single(a => a.Kind == EventActionKind.CreateUnit);
                Equal(9, creation.StoredLocationCount); Equal(new MapPoint(9, 9), creation.StoredLocations![9]);
                Equal(true, EventHostApply(port, EventWorldEditKind.AddAction, id, action: new EventActionEdit.PlayCdTrack(999)).Receipt.Accepted);
                if (failure == 4) { EventHostApply(port, EventWorldEditKind.AddAction, id, action: new EventActionEdit.Text(new(["世界"]))); }
                var finish = EventHostApply(port, EventWorldEditKind.Finish);
                Equal(true, finish.Open); Equal(true, finish.ClampNotice); Equal(null, finish.Exported); Equal(0, storage.Calls.Count);
                finish = EventHostApply(port, EventWorldEditKind.Finish);
                Equal(true, finish.Receipt.Accepted); Equal(false, finish.Open); Equal(failure == 0, finish.Exported);
                Equal(failure == 0 ? "" : "event_output_failed", finish.Receipt.Code);
                Equal(loaded, runtime.World.Events.Loaded); Equal(25, runtime.World.Events.Collection.Find(id)!.Values.MoneyAmount);
                RestoreControlOwner(game, ordinary, (restored, target) =>
                {
                    SameNativeReplayWorld(runtime, target);
                    var next = restored.EventEditor(new(_ => true, new EventExportStorage()));
                    Equal(true, EventHostApply(next, EventWorldEditKind.Begin).Receipt.Accepted);
                    Equal(true, EventHostApply(next, EventWorldEditKind.Cancel).Receipt.Accepted);
                });
            });
    }

    private static void EventHostReplay()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var storage = new EventExportStorage { Previous = "; preamble\n@BEGINEVENTS\n@ENDEVENTS\ntrailer"u8.ToArray() };
        var port = game.EventEditor(new(n => n == "Rome", storage));
        EventHostApply(port, EventWorldEditKind.Begin);
        ulong city = EventHostAdd(port, new EventTriggerEdit.CityTaken(new("Rome"), 1, 2));
        Equal("invalid_choice", EventHostApply(port, EventWorldEditKind.EditTrigger, city,
            trigger: new EventTriggerEdit.CityTaken(new("Unknown"), 1, 2)).Receipt.Code);
        EventHostApply(port, EventWorldEditKind.Cancel);
        EventHostApply(port, EventWorldEditKind.Begin);
        ulong id = EventHostAdd(port, new EventTriggerEdit.Turn(5));
        EventHostApply(port, EventWorldEditKind.AddAction, id, action: new EventActionEdit.ChangeMoney(1, 12));
        EventHostApply(port, EventWorldEditKind.EditAction, id, action: new EventActionEdit.ChangeMoney(1, 13));
        EventHostApply(port, EventWorldEditKind.DeleteAction, id, actionKind: EventActionKind.ChangeMoney);
        var other = game.EventEditor(new(_ => false, new EventExportStorage()));
        Equal("editor_busy", EventHostApply(other, EventWorldEditKind.Begin).Receipt.Code);
        Equal(true, EventHostApply(other, EventWorldEditKind.Finish).Exported);
        EventHostApply(port, EventWorldEditKind.Begin); EventHostAdd(port, new EventTriggerEdit.Turn(6));
        storage.FailWrite = true; Equal(false, EventHostApply(port, EventWorldEditKind.Finish).Exported);
        var tape = RoundTripOwnerTape(recording.Capture());
        using (var target = new GeneratedOwnerFixture()) using (var restored = target.Start(999)!)
        {
            SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => throw new Exception("No external event files"));
            SameNativeReplayWorld(f.Loaded!, target.Loaded!);
        }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.EventEditor { Output.CityNames.Count: > 0 });
        var original = (SinglePlayerReplayInput.EventEditor)tape.Frames[index].Input;
        foreach (var changed in new[] { original with { WorldSha256 = ReplayScript }, original with { MediaSha256 = ReplayScript },
            original with { Result = original.Result with { Session = 0 } }, original with { Output = original.Output with { CityNames = new([]) } } })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var restored = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, restored, ReplayOwnerInitialization, _ => target.Storage));
        }
    }

    private static void EventHostNativeReplay()
    {
        WithUnitEditorOwner(false, (game, runtime, _) =>
        {
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var storage = new EventExportStorage(); var port = game.EventEditor(new(_ => true, storage));
            // Recording begins after an earlier editor session; the persisted revision supplies new session IDs.
            EventHostApply(port, EventWorldEditKind.Begin); EventHostApply(port, EventWorldEditKind.Cancel);
            using var recording = BeginFixtureNativeReplay(game);
            EventHostApply(port, EventWorldEditKind.Begin);
            var source = port.Inspect()!.Events[0];
            EventHostApply(port, EventWorldEditKind.DeleteTrigger, source.Identity);
            ulong id = EventHostAdd(port, new EventTriggerEdit.Turn(-1));
            var resource = port.Inspect()!.Audio.First();
            Equal(true, EventHostApply(port, EventWorldEditKind.AddAction, id, action: new EventActionEdit.NativeSound(resource.Id)).Receipt.Accepted);
            Equal(resource.Path, runtime.World.Events.Collection.Find(id)!.Strings[34].Value);
            Equal(new EventActionEdit.NativeSound(resource.Id), port.Inspect()!.Events.Single(e => e.Identity == id).Actions.Single().Draft);
            Equal("editor_busy", game.EventEditor(new(_ => false, new EventExportStorage())).Apply(new(EventWorldEditKind.Begin, port.Inspect()!.Revision)).Receipt.Code);
            Equal(true, EventHostApply(port, EventWorldEditKind.Finish).Exported);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(21u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
            RestoreControlOwner(game, false, (restored, target) =>
            {
                SameNativeReplayWorld(runtime, target);
                var inspection = restored.EventEditor(new(_ => true, new EventExportStorage())).Inspect()!;
                Equal(new EventActionEdit.NativeSound(resource.Id), inspection.Events.Single(e => e.Identity == id).Actions.Single().Draft);
            });
        });
    }
    private static void EventHostCodec()
    {
        EventTriggerEdit[] triggers = [new EventTriggerEdit.UnitKilled(61, -2, 7),
            new EventTriggerEdit.CityTaken(new("Rome"), 1, 2), new EventTriggerEdit.Turn(-1),
            new EventTriggerEdit.TurnInterval(4), new EventTriggerEdit.Negotiation(1, 2, 3, 4),
            new EventTriggerEdit.ScenarioLoaded(), new EventTriggerEdit.RandomTurn(999),
            new EventTriggerEdit.NoSchism(7), new EventTriggerEdit.ReceivedTechnology(6, 99)];
        var points = new OwnedList<MapPoint>([new(-1, int.MaxValue), new(2, 3)]);
        EventActionEdit[] actions = [new EventActionEdit.Text(new(["first", null, "", "tail"])),
            new EventActionEdit.MoveUnit(1, 2, points, new(4, 5), null),
            new EventActionEdit.CreateUnit(3, 4, true, new("Other", true), points),
            new EventActionEdit.ChangeMoney(5, int.MinValue), new EventActionEdit.PlayWaveFile("a.wav"),
            new EventActionEdit.MakeAggression(2, 3), new EventActionEdit.JustOnce(),
            new EventActionEdit.PlayCdTrack(-1), new EventActionEdit.SuppressWonderMovies(),
            new EventActionEdit.ChangeTerrain(5, points), new EventActionEdit.DestroyCivilization(1),
            new EventActionEdit.GiveTechnology(2, 90), new EventActionEdit.Consumed(), new EventActionEdit.NativeSound("sound.event"),
            new EventActionEdit.Text(null!), new EventActionEdit.CreateUnit(1, 2, false, null!, null!)];
        foreach (var edit in triggers.Select(t => new EventWorldEdit(EventWorldEditKind.AddTrigger, 7, 6, Trigger: t))
            .Concat(actions.Select(a => new EventWorldEdit(EventWorldEditKind.EditAction, 8, 6, 3, Action: a)))
            .Append(new((EventWorldEditKind)999, ulong.MaxValue, ulong.MaxValue, ulong.MaxValue, ActionKind: (EventActionKind)999)))
        {
            var input = new SinglePlayerReplayInput.EventEditor(edit, new(new(false, "invalid_edit"), 6, 0, true, false, null),
                new(new([new("Rome", true)]), true, new([0, 255]), false, ReplayScript), ReplayScript, ReplayScript);
            var document = CodecDocument(input);
            document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
            byte[] bytes = SinglePlayerReplayCodec.Encode(document);
            Equal(21u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
            Equal(document, SinglePlayerReplayCodec.Decode(bytes));
            BytesEqual(bytes, SinglePlayerReplayCodec.Encode(SinglePlayerReplayCodec.Decode(bytes)));
            var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 20);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        }
    }

}
