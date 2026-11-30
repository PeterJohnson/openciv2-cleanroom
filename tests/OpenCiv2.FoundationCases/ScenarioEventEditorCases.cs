using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §§8–11 and S02 §2. Contract-derived edits, not original-game observations.
    private static ScenarioEventEditor EventEditor(EventState state, EventEditorLimits? limits = null) =>
        new(state, c => "C" + c, u => "U" + u, name => name.Equals("Rome", StringComparison.OrdinalIgnoreCase),
            limits ?? new(100, 10000));
    private static ulong AddEvent(ScenarioEventEditor editor, EventTriggerEdit draft)
    {
        Equal(EventEditResult.Applied, editor.AddTrigger(draft, out ulong id));
        return id;
    }
    private static void ScenarioEventEditorLifecycle()
    {
        var state = new EventState { Loaded = true }; var first = state.Collection.Append();
        first.Values.Trigger = EventTrigger.Turn; first.Values.Turn = 4;
        first.Values.Actions.Consumed = true; first.Values.WhoCiv = 7;
        var prefix = new EventString("prefix"); var tail = new EventString("tail");
        first.SetString(4, prefix); first.SetString(6, tail); first.SetString(7, tail);
        var second = state.Collection.Append(); second.Values.Trigger = EventTrigger.NoSchism;
        using var editor = EventEditor(state);
        var inspected = editor.Inspect();
        prefix.Value = "external prefix"; tail.Value = "shared tail";
        Equal("prefix", inspected[0].Input.Strings[4]); Equal("tail", inspected[0].Input.Strings[6]);
        Equal(EventEditResult.Applied, editor.EditTrigger(first.Identity, new EventTriggerEdit.Turn(8)));
        Equal(true, ReferenceEquals(first, state.Collection.At(0)));
        Equal(7, first.Values.WhoCiv); Equal(true, first.Values.Actions.Consumed);
        Equal(EventEditResult.Applied, editor.DeleteTrigger(second.Identity));
        ulong added = AddEvent(editor, new EventTriggerEdit.ScenarioLoaded());
        Equal(EventEditResult.StaleTarget, editor.EditTrigger(second.Identity, new EventTriggerEdit.NoSchism(1)));
        state.Loaded = false; // Cancel restores events, not unrelated global state.
        editor.Cancel(); Equal(false, editor.Running); Equal(false, state.Loaded);
        Equal(2, state.Collection.Count); Equal(true, ReferenceEquals(first, state.Collection.At(0)));
        Equal(true, ReferenceEquals(second, state.Collection.At(1))); Equal(4, first.Values.Turn);
        Equal("prefix", first.Strings[4].Value); Equal(false, first.Strings[4] == prefix);
        Equal("shared tail", first.Strings[6].Value); Equal(tail, first.Strings[6]); Equal(tail, first.Strings[7]);
        Equal(true, first.Values.Actions.Consumed);
        Throws<InvalidOperationException>(() => editor.Inspect());
        using var next = EventEditor(state);
        ulong later = AddEvent(next, new EventTriggerEdit.Turn(20)); Equal(true, later > added);
        Equal(EventEditResult.StaleTarget, next.DeleteTrigger(added));
        next.Dispose(); Equal(2, state.Collection.Count);
    }

    private static void ScenarioEventEditorTriggers()
    {
        var state = new EventState(); using var editor = EventEditor(state);
        EventTriggerEdit[] drafts = [new EventTriggerEdit.UnitKilled(61, -2, 7),
            new EventTriggerEdit.CityTaken(new("rOmE"), 1, -2), new EventTriggerEdit.Turn(-1),
            new EventTriggerEdit.TurnInterval(5), new EventTriggerEdit.Negotiation(-2, 1, 7, 4),
            new EventTriggerEdit.ScenarioLoaded(), new EventTriggerEdit.RandomTurn(1000),
            new EventTriggerEdit.NoSchism(-2), new EventTriggerEdit.ReceivedTechnology(7, 99)];
        EventTrigger[] kinds = [EventTrigger.UnitKilled, EventTrigger.CityTaken, EventTrigger.Turn,
            EventTrigger.TurnInterval, EventTrigger.Negotiation, EventTrigger.ScenarioLoaded,
            EventTrigger.RandomTurn, EventTrigger.NoSchism, EventTrigger.ReceivedTechnology];
        for (int i = 0; i < drafts.Length; ++i)
        {
            ulong id = AddEvent(editor, drafts[i]); var entry = state.Collection.Find(id)!;
            Equal(kinds[i], entry.Values.Trigger); Equal(false, entry.Values.DenyNegotiation);
            entry.Values.AuxiliaryScalar = 123; entry.Values.Actions.Consumed = true;
            Equal(EventEditResult.Applied, editor.EditTrigger(id, drafts[i]));
            Equal(123, entry.Values.AuxiliaryScalar); Equal(true, entry.Values.Actions.Consumed);
        }
        Equal("U61", state.Collection.At(0).Strings[0].Value); Equal("ANYBODY", state.Collection.At(0).Strings[2].Value);
        Equal("C7", state.Collection.At(0).Strings[3].Value); Equal("rOmE", state.Collection.At(1).Strings[1].Value);
        Equal(-1, state.Collection.At(2).Values.Turn); Equal(5, state.Collection.At(3).Values.Turn);
        Equal(1, state.Collection.At(4).Values.TalkerType); Equal(4, state.Collection.At(4).Values.ListenerType);
        Equal(1000, state.Collection.At(6).Values.Denominator); Equal(99, state.Collection.At(8).Values.Technology);
        state.Collection.At(4).Values.DenyNegotiation = true;
        Equal(EventEditResult.Applied, editor.EditTrigger(state.Collection.At(4).Identity, new EventTriggerEdit.Negotiation(1, 2, 2, 1)));
        Equal(true, state.Collection.At(4).Values.DenyNegotiation);
        EventTriggerEdit[] invalid = [new EventTriggerEdit.UnitKilled(-2, 1, 1), new EventTriggerEdit.UnitKilled(62, 1, 1),
            new EventTriggerEdit.UnitKilled(0, 0, 1), new EventTriggerEdit.UnitKilled(0, 1, 8),
            new EventTriggerEdit.CityTaken(new("Unknown"), 1, 1), new EventTriggerEdit.CityTaken(new(""), 1, 1),
            new EventTriggerEdit.CityTaken(new(new string('a', 24), true), 1, 1),
            new EventTriggerEdit.Negotiation(1, 0, 1, 4), new EventTriggerEdit.Negotiation(1, 1, 1, 3),
            new EventTriggerEdit.NoSchism(-3), new EventTriggerEdit.ReceivedTechnology(1, 100),
            new EventTriggerEdit.ReceivedTechnology(1, -1)];
        var before = state.Collection.Capture();
        foreach (var draft in invalid)
        {
            Equal(EventEditResult.InvalidChoice, editor.AddTrigger(draft, out ulong id)); Equal(0UL, id);
            Equal(before, state.Collection.Capture());
        }
        Equal(EventEditResult.InvalidChoice, editor.EditTrigger(state.Collection.At(0).Identity, new EventTriggerEdit.Turn(1)));
        Equal(before, state.Collection.Capture());
        AddEvent(editor, new EventTriggerEdit.CityTaken(new("Unknown", true), 1, 1));
        Equal(false, editor.ClampOccurred);
    }

    private static void ScenarioEventEditorActions()
    {
        var state = new EventState(); using var editor = EventEditor(state);
        ulong id = AddEvent(editor, new EventTriggerEdit.UnitKilled(0, -2, -2)); var entry = state.Collection.Find(id)!;
        var rectangle = new OwnedList<MapPoint>([new(4, 3), new(1, 9), new(8, 0), new(0, 4)]);
        EventActionEdit[] drafts = [new EventActionEdit.Text(new(["first", "", "third"])),
            new EventActionEdit.MoveUnit(-2, -3, rectangle, new(9, 2), null),
            new EventActionEdit.CreateUnit(61, -4, true, new("Rome"), new(Enumerable.Range(0, 10).Select(i => new MapPoint(i, i + 1)))),
            new EventActionEdit.ChangeMoney(7, -30000), new EventActionEdit.PlayWaveFile("sound"),
            new EventActionEdit.MakeAggression(7, 1), new EventActionEdit.JustOnce(), new EventActionEdit.PlayCdTrack(24),
            new EventActionEdit.SuppressWonderMovies(), new EventActionEdit.ChangeTerrain(10, rectangle),
            new EventActionEdit.DestroyCivilization(-3), new EventActionEdit.GiveTechnology(-4, 99)];
        foreach (var draft in drafts) { Equal(EventEditResult.Applied, editor.AddAction(id, draft)); }
        var v = entry.Values;
        Equal(true, v.Actions.Text && v.Actions.MoveUnit && v.Actions.CreateUnit && v.Actions.ChangeMoney && v.Actions.PlayWaveFile
            && v.Actions.MakeAggression && v.Actions.JustOnce && v.Actions.PlayCdTrack && v.Actions.SuppressWonderMovies
            && v.Actions.ChangeTerrain && v.Actions.DestroyCivilization && v.Actions.GiveTechnology);
        Equal(false, entry.Strings[5].Present); Equal("third", entry.Strings[6].Value);
        Equal(-2, v.MoveUnitType); Equal(-3, v.MoveOwnerCiv); Equal(-2, v.MoveCount); Equal(new MapPoint(9, 2), v.MoveTo);
        for (int i = 0; i < 4; ++i) { Equal(rectangle[i], v.MoveRectangle[i]); Equal(rectangle[i], v.TerrainRectangle[i]); }
        Equal("ANYUNIT", entry.Strings[25].Value); Equal("TRIGGERATTACKER", entry.Strings[24].Value);
        Equal(61, v.CreateUnitType); Equal(-4, v.CreateOwnerCiv); Equal(true, v.CreateVeteran);
        Equal("TRIGGERDEFENDER", entry.Strings[28].Value); Equal("U61", entry.Strings[29].Value); Equal("Rome", entry.Strings[30].Value);
        Equal(9, v.CreateLocationCount); Equal(new MapPoint(9, 10), v.CreateLocations[9]);
        Equal(7, v.MoneyReceiverCiv); Equal(-30000, v.MoneyAmount); Equal("C7", entry.Strings[33].Value);
        Equal("SOUND.WAV", entry.Strings[34].Value); Equal(7, v.AggressionWhoCiv); Equal(1, v.AggressionWhomCiv);
        Equal("C7", entry.Strings[27].Value); Equal("C1", entry.Strings[26].Value);
        Equal(24, v.CdTrack); Equal(10, v.TerrainType); Equal(-3, v.DestroyCiv); Equal(-4, v.GiveTechCiv); Equal(99, v.GiveTech);
        Equal(false, editor.ClampOccurred);
        Equal(EventEditResult.Unavailable, editor.AddAction(id, new EventActionEdit.Text(new(["duplicate"]))));
        entry.Values.Actions.Consumed = true;
        var tail = entry.Strings[6];
        Equal(EventEditResult.Applied, editor.DeleteAction(id, EventActionKind.Text));
        Equal(false, entry.Values.Actions.Text); Equal(false, entry.Strings[4].Present); Equal(tail, entry.Strings[6]);
        Equal(true, entry.Values.Actions.Consumed);
        Equal(EventEditResult.Applied, editor.AddAction(id, new EventActionEdit.Text(new(["replacement"]))));
        Equal(false, entry.Strings[6].Present);
        Equal(EventEditResult.Applied, editor.EditAction(id, new EventActionEdit.CreateUnit(1, 1, false, new("None", true), new([new(3, 4)]))));
        Equal(1, entry.Values.CreateLocationCount); Equal(default(MapPoint), entry.Values.CreateLocations[9]);
        Equal(EventEditResult.Applied, editor.EditAction(id, new EventActionEdit.PlayWaveFile("a.b")));
        Equal("A.B", entry.Strings[34].Value);
        foreach (var kind in Enum.GetValues<EventActionKind>())
        {
            Equal(EventEditResult.Applied, editor.DeleteAction(id, kind));
            Equal(EventEditResult.Unavailable, editor.DeleteAction(id, kind));
        }
        Equal(default(EventActions), entry.Values.Actions); Equal(99, entry.Values.GiveTech);
    }

    private static void ScenarioEventEditorAvailability()
    {
        var state = new EventState(); using var editor = EventEditor(state);
        ulong loaded = AddEvent(editor, new EventTriggerEdit.ScenarioLoaded());
        ulong negotiation = AddEvent(editor, new EventTriggerEdit.Negotiation(1, 1, 2, 2));
        ulong schism = AddEvent(editor, new EventTriggerEdit.NoSchism(1));
        ulong received = AddEvent(editor, new EventTriggerEdit.ReceivedTechnology(-2, 0));
        foreach (var kind in Enum.GetValues<EventActionKind>())
        {
            Equal(kind is EventActionKind.PlayWaveFile or EventActionKind.PlayCdTrack or EventActionKind.SuppressWonderMovies,
                editor.CanAddAction(loaded, kind));
            Equal(false, editor.CanAddAction(negotiation, kind)); Equal(false, editor.CanAddAction(schism, kind));
        }
        Equal(EventEditResult.Unavailable, editor.AddAction(loaded, new EventActionEdit.ChangeMoney(1, 1)));
        Equal(EventEditResult.Unavailable, editor.AddAction(received, new EventActionEdit.Consumed()));
        Equal(EventEditResult.InvalidChoice, editor.AddAction(received, new EventActionEdit.ChangeMoney(-3, 1)));
        Equal(EventEditResult.Applied, editor.AddAction(received, new EventActionEdit.ChangeMoney(-4, 1)));
        Equal("TRIGGERRECEIVER", state.Collection.Find(received)!.Strings[33].Value);
        // Imported actions remain editable/deletable even when the Add menu excludes them.
        var imported = state.Collection.Find(negotiation)!; imported.Values.Actions.ChangeMoney = true;
        Equal(EventEditResult.Applied, editor.EditAction(negotiation, new EventActionEdit.ChangeMoney(1, 12)));
        Equal(12, imported.Values.MoneyAmount); Equal(false, imported.Values.DenyNegotiation);
        imported.Values.Actions.Consumed = true;
        Equal(EventEditResult.Applied, editor.EditAction(negotiation, new EventActionEdit.Consumed()));
        var before = state.Collection.Capture();
        Equal(EventEditResult.InvalidChoice, editor.EditAction(negotiation, new EventActionEdit.ChangeMoney(0, int.MaxValue)));
        Equal(EventEditResult.InvalidChoice, editor.DeleteAction(negotiation, (EventActionKind)999));
        Equal(EventEditResult.StaleTarget, editor.AddAction(ulong.MaxValue, new EventActionEdit.JustOnce()));
        Equal(false, editor.CanAddAction(ulong.MaxValue, EventActionKind.Text));
        Equal(before, state.Collection.Capture()); Equal(false, editor.ClampOccurred);
        ulong ordinary = AddEvent(editor, new EventTriggerEdit.Turn(1));
        var rectangle = new OwnedList<MapPoint>(Enumerable.Repeat(default(MapPoint), 4));
        EventActionEdit[] invalid = [new EventActionEdit.Text(new(Enumerable.Repeat<string?>("x", 21))),
            new EventActionEdit.Text(new(["bad\0"])), new EventActionEdit.MoveUnit(62, 1, rectangle, default, 1),
            new EventActionEdit.MoveUnit(0, -2, rectangle, default, 1),
            new EventActionEdit.MoveUnit(0, 1, new([default(MapPoint)]), default, 1),
            new EventActionEdit.CreateUnit(-2, 1, false, new("Rome"), new([default(MapPoint)])),
            new EventActionEdit.CreateUnit(1, 1, false, new("Unknown"), new([default(MapPoint)])),
            new EventActionEdit.CreateUnit(1, 1, false, new("Rome"), new([])),
            new EventActionEdit.CreateUnit(1, 1, false, new("Rome"), new(Enumerable.Repeat(default(MapPoint), 11))),
            new EventActionEdit.ChangeMoney(8, 1), new EventActionEdit.PlayWaveFile(new string('a', 11)),
            new EventActionEdit.MakeAggression(-3, 1), new EventActionEdit.MakeAggression(1, 0),
            new EventActionEdit.ChangeTerrain(11, rectangle), new EventActionEdit.ChangeTerrain(0, new([])),
            new EventActionEdit.DestroyCivilization(0), new EventActionEdit.GiveTechnology(1, 100)];
        before = state.Collection.Capture();
        foreach (var draft in invalid)
        {
            Equal(EventEditResult.InvalidChoice, editor.AddAction(ordinary, draft));
            Equal(before, state.Collection.Capture());
        }
        Equal(false, editor.ClampOccurred);
    }

    private static void ScenarioEventEditorLimits()
    {
        var state = new EventState();
        Throws<ArgumentOutOfRangeException>(() => EventEditor(state, new(-1, 5)));
        using var editor = EventEditor(state, new(1, 6));
        ulong id = AddEvent(editor, new EventTriggerEdit.Turn(5));
        Equal(EventEditResult.CapacityExceeded, editor.AddTrigger(new EventTriggerEdit.Turn(-10), out ulong failed));
        Equal(0UL, failed); Equal(false, editor.ClampOccurred);
        Equal(EventEditResult.Applied, editor.AddAction(id, new EventActionEdit.ChangeMoney(1, 5))); // C1 plus terminator: three.
        var before = state.Collection.Capture();
        Equal(EventEditResult.CapacityExceeded, editor.AddAction(id, new EventActionEdit.Text(new(["abc"]))));
        Equal(before, state.Collection.Capture()); Equal(false, editor.ClampOccurred);
        Equal(EventEditResult.Applied, editor.AddAction(id, new EventActionEdit.Text(new([null, "ab"]))));
        Equal(EventEditResult.Applied, editor.DeleteAction(id, EventActionKind.Text)); // Tail still consumes storage.
        Equal(EventEditResult.CapacityExceeded, editor.AddAction(id, new EventActionEdit.PlayWaveFile("a")));
        Equal(EventEditResult.Applied, editor.DeleteTrigger(id));
        ulong next = AddEvent(editor, new EventTriggerEdit.Turn(1));
        Equal(EventEditResult.Applied, editor.AddAction(next, new EventActionEdit.PlayWaveFile("a")));
        Equal("A.WAV", state.Collection.At(0).Strings[34].Value);
        Equal(EventEditResult.InvalidChoice, editor.EditAction(next, new EventActionEdit.PlayWaveFile("bad\0")));
        // Name callbacks are read at Apply, not captured in the draft.
        var another = new EventState(); string name = "old";
        using var live = new ScenarioEventEditor(another, _ => name, _ => "unit", _ => true, new(2, 100));
        var draft = new EventTriggerEdit.NoSchism(7); name = "new";
        ulong liveId = AddEvent(live, draft); Equal("new", another.Collection.Find(liveId)!.Strings[3].Value);
    }

    private static void ScenarioEventEditorFinish()
    {
        var state = new EventState(); using var editor = EventEditor(state);
        ulong turn = AddEvent(editor, new EventTriggerEdit.Turn(-20)); Equal(-1, state.Collection.Find(turn)!.Values.Turn);
        ulong interval = AddEvent(editor, new EventTriggerEdit.TurnInterval(int.MaxValue)); Equal(32767, state.Collection.Find(interval)!.Values.Turn);
        ulong random = AddEvent(editor, new EventTriggerEdit.RandomTurn(0)); Equal(1, state.Collection.Find(random)!.Values.Denominator);
        Equal(EventEditResult.Applied, editor.EditTrigger(random, new EventTriggerEdit.RandomTurn(int.MaxValue)));
        Equal(1000, state.Collection.Find(random)!.Values.Denominator);
        Equal(EventEditResult.Applied, editor.AddAction(turn, new EventActionEdit.ChangeMoney(1, int.MaxValue)));
        Equal(30000, state.Collection.Find(turn)!.Values.MoneyAmount);
        Equal(EventEditResult.Applied, editor.EditAction(turn, new EventActionEdit.ChangeMoney(1, int.MinValue)));
        Equal(-30000, state.Collection.Find(turn)!.Values.MoneyAmount);
        Equal(EventEditResult.Applied, editor.AddAction(turn, new EventActionEdit.PlayCdTrack(1)));
        Equal(2, state.Collection.Find(turn)!.Values.CdTrack);
        Equal(EventEditResult.Applied, editor.EditAction(turn, new EventActionEdit.PlayCdTrack(99)));
        Equal(24, state.Collection.Find(turn)!.Values.CdTrack);
        var rectangle = new OwnedList<MapPoint>(Enumerable.Repeat(new MapPoint(-1, int.MaxValue), 4));
        Equal(EventEditResult.Applied, editor.AddAction(turn, new EventActionEdit.MoveUnit(0, 1, rectangle, new(-1, 40000), int.MaxValue)));
        var entry = state.Collection.Find(turn)!;
        Equal(new MapPoint(0, 32767), entry.Values.MoveTo); Equal(new MapPoint(0, 32767), entry.Values.MoveRectangle[3]);
        Equal(32767, entry.Values.MoveCount);
        Equal(EventEditResult.Applied, editor.EditAction(turn, new EventActionEdit.MoveUnit(0, 1, rectangle, default, -9)));
        Equal(0, entry.Values.MoveCount);
        var storage = new EventExportStorage(); Action export = () => ClassicEventFile.Write(storage, state.Collection, EventWriterNames);
        Equal(EventEditorFinish.ClampNotice, editor.Finish(export)); Equal(0, storage.Calls.Count);
        Equal(true, editor.Running); Equal(false, editor.ClampOccurred);
        Equal(EventEditorFinish.Exported, editor.Finish(export)); Equal(false, editor.Running); Equal(false, state.Loaded);
        Equal(2, storage.Calls.Count); BytesEqual(ClassicEventWriter.Encode(state.Collection, EventWriterNames), storage.Written!);
        Throws<InvalidOperationException>(() => editor.Cancel());
        using var failure = EventEditor(state);
        Equal(EventEditResult.Applied, failure.EditTrigger(turn, new EventTriggerEdit.Turn(18)));
        storage = new() { FailWrite = true };
        Throws<IOException>(() => failure.Finish(export)); Equal(false, failure.Running);
        failure.Dispose(); Equal(18, entry.Values.Turn); Equal(false, state.Loaded);
    }

    private static void ScenarioEventEditorRuntime()
    {
        var f = new EventFixture(); int gold = f.World.Civilizations[1].Gold;
        using var editor = EventEditor(f.World.Events);
        ulong id = AddEvent(editor, new EventTriggerEdit.Turn(12));
        Equal(EventEditResult.Applied, editor.AddAction(id, new EventActionEdit.ChangeMoney(1, 35)));
        Equal(EventEditResult.Applied, editor.AddAction(id, new EventActionEdit.JustOnce()));
        var storage = new EventExportStorage();
        Equal(EventEditorFinish.Exported, editor.Finish(() => ClassicEventFile.Write(storage, f.World.Events.Collection, EventWriterNames)));
        using (var operation = f.Triggers.BeginTurn(11, "miss")) { FinishTrigger(operation, 0); }
        using (var operation = f.Triggers.BeginTurn(12, "edited")) { FinishTrigger(operation, 1); }
        Equal(gold + 35, f.World.Civilizations[1].Gold); Equal(true, f.World.Events.Collection.Find(id)!.Values.Actions.Consumed);
        using (var operation = f.Triggers.BeginTurn(12, "once")) { FinishTrigger(operation, 1); }
        Equal(gold + 35, f.World.Civilizations[1].Gold); f.Consumed();
    }
}
