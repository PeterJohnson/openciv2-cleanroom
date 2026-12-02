using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    private const int MaximumEventFileBytes = 16 * 1024 * 1024, MaximumEventList = 4096;
    public static long EventEditorInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.EventEditor edit)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteEventEditor(writer, edit);
        return writer.Bytes().LongLength * 2;
    }
    private static void OptionalText(Writer writer, string? text)
    { writer.Bool(text is not null); if (text is not null) { writer.Text(text); } }
    private static string? OptionalText(ref Reader reader) => reader.Bool() ? reader.Text() : null;
    private static void OptionalBool(Writer writer, bool? value)
    { writer.Bool(value.HasValue); if (value is { } item) { writer.Bool(item); } }
    private static bool? OptionalBool(ref Reader reader) => reader.Bool() ? reader.Bool() : null;
    private static void EventName(Writer writer, EventCityName? name)
    { writer.Bool(name is not null); if (name is not null) { OptionalText(writer, name.Value); writer.Bool(name.AcceptUnknown); } }
    private static EventCityName EventName(ref Reader reader) => reader.Bool() ? new(OptionalText(ref reader)!, reader.Bool()) : null!;
    private static void EventPoint(Writer writer, MapPoint point) { writer.I32(point.X); writer.I32(point.Y); }
    private static MapPoint EventPoint(ref Reader reader) => new(reader.I32(), reader.I32());
    private static void EventPoints(Writer writer, OwnedList<MapPoint>? points)
    {
        writer.Bool(points is not null);
        if (points is null)
        { return; }
        writer.Count(points.Count, MaximumEventList);
        foreach (var point in points)
        { EventPoint(writer, point); }
    }
    private static OwnedList<MapPoint> EventPoints(ref Reader reader)
    {
        if (!reader.Bool())
        { return null!; }
        int count = reader.Count(MaximumEventList);
        var result = new MapPoint[count];
        for (int i = 0; i < count; ++i)
        { result[i] = EventPoint(ref reader); }
        return new(result);
    }
    private static void EventLines(Writer writer, OwnedList<string?>? lines)
    {
        writer.Bool(lines is not null);
        if (lines is null)
        { return; }
        writer.Count(lines.Count, MaximumEventList);
        foreach (string? line in lines)
        { OptionalText(writer, line); }
    }
    private static OwnedList<string?> EventLines(ref Reader reader)
    {
        if (!reader.Bool())
        { return null!; }
        int count = reader.Count(MaximumEventList);
        var lines = new string?[count];
        for (int i = 0; i < count; ++i)
        { lines[i] = OptionalText(ref reader); }
        return new(lines);
    }
    private static void WriteEventTrigger(Writer w, EventTriggerEdit? edit)
    {
        switch (edit)
        {
            case null:
                w.U8(0);
                break;
            case EventTriggerEdit.UnitKilled e:
                w.U8(1);
                w.I32(e.Unit);
                w.I32(e.Attacker);
                w.I32(e.Defender);
                break;
            case EventTriggerEdit.CityTaken e:
                w.U8(2);
                EventName(w, e.City);
                w.I32(e.Attacker);
                w.I32(e.Defender);
                break;
            case EventTriggerEdit.Turn e:
                w.U8(3);
                w.I32(e.Value);
                break;
            case EventTriggerEdit.TurnInterval e:
                w.U8(4);
                w.I32(e.Value);
                break;
            case EventTriggerEdit.Negotiation e:
                w.U8(5);
                w.I32(e.Talker);
                w.I32(e.TalkerClass);
                w.I32(e.Listener);
                w.I32(e.ListenerClass);
                break;
            case EventTriggerEdit.ScenarioLoaded:
                w.U8(6);
                break;
            case EventTriggerEdit.RandomTurn e:
                w.U8(7);
                w.I32(e.Denominator);
                break;
            case EventTriggerEdit.NoSchism e:
                w.U8(8);
                w.I32(e.Defender);
                break;
            case EventTriggerEdit.ReceivedTechnology e:
                w.U8(9);
                w.I32(e.Receiver);
                w.I32(e.Technology);
                break;
            default:
                throw new ArgumentException("Unknown event trigger draft");
        }
    }
    private static EventTriggerEdit? ReadEventTrigger(ref Reader r) => r.U8() switch
    {
        0 => null,
        1 => new EventTriggerEdit.UnitKilled(r.I32(), r.I32(), r.I32()),
        2 => new EventTriggerEdit.CityTaken(EventName(ref r), r.I32(), r.I32()),
        3 => new EventTriggerEdit.Turn(r.I32()),
        4 => new EventTriggerEdit.TurnInterval(r.I32()),
        5 => new EventTriggerEdit.Negotiation(r.I32(), r.I32(), r.I32(), r.I32()),
        6 => new EventTriggerEdit.ScenarioLoaded(),
        7 => new EventTriggerEdit.RandomTurn(r.I32()),
        8 => new EventTriggerEdit.NoSchism(r.I32()),
        9 => new EventTriggerEdit.ReceivedTechnology(r.I32(), r.I32()),
        _ => throw new ArgumentException("Unknown event trigger draft")
    };
    private static void WriteEventAction(Writer w, EventActionEdit? edit)
    {
        switch (edit)
        {
            case null:
                w.U8(0);
                break;
            case EventActionEdit.Text e:
                w.U8(1);
                EventLines(w, e.Lines);
                break;
            case EventActionEdit.MoveUnit e:
                w.U8(2);
                w.I32(e.Unit);
                w.I32(e.Owner);
                EventPoints(w, e.Rectangle);
                EventPoint(w, e.Destination);
                w.Bool(e.Quantity.HasValue);
                if (e.Quantity is { } quantity)
                { w.I32(quantity); }
                break;
            case EventActionEdit.CreateUnit e:
                w.U8(3);
                w.I32(e.Unit);
                w.I32(e.Owner);
                w.Bool(e.Veteran);
                EventName(w, e.Home);
                EventPoints(w, e.Locations);
                break;
            case EventActionEdit.ChangeMoney e:
                w.U8(4);
                w.I32(e.Receiver);
                w.I32(e.Amount);
                break;
            case EventActionEdit.PlayWaveFile e:
                w.U8(5);
                OptionalText(w, e.Filename);
                break;
            case EventActionEdit.MakeAggression e:
                w.U8(6);
                w.I32(e.Who);
                w.I32(e.Whom);
                break;
            case EventActionEdit.JustOnce:
                w.U8(7);
                break;
            case EventActionEdit.PlayCdTrack e:
                w.U8(8);
                w.I32(e.Track);
                break;
            case EventActionEdit.SuppressWonderMovies:
                w.U8(9);
                break;
            case EventActionEdit.ChangeTerrain e:
                w.U8(10);
                w.I32(e.Terrain);
                EventPoints(w, e.Rectangle);
                break;
            case EventActionEdit.DestroyCivilization e:
                w.U8(11);
                w.I32(e.Whom);
                break;
            case EventActionEdit.GiveTechnology e:
                w.U8(12);
                w.I32(e.Receiver);
                w.I32(e.Technology);
                break;
            case EventActionEdit.Consumed:
                w.U8(13);
                break;
            case EventActionEdit.NativeSound e:
                w.U8(14);
                OptionalText(w, e.Resource);
                break;
            default:
                throw new ArgumentException("Unknown event action draft");
        }
    }
    private static EventActionEdit? ReadEventAction(ref Reader r) => r.U8() switch
    {
        0 => null,
        1 => new EventActionEdit.Text(EventLines(ref r)),
        2 => new EventActionEdit.MoveUnit(r.I32(), r.I32(), EventPoints(ref r), EventPoint(ref r), r.Bool() ? r.I32() : null),
        3 => new EventActionEdit.CreateUnit(r.I32(), r.I32(), r.Bool(), EventName(ref r), EventPoints(ref r)),
        4 => new EventActionEdit.ChangeMoney(r.I32(), r.I32()),
        5 => new EventActionEdit.PlayWaveFile(OptionalText(ref r)!),
        6 => new EventActionEdit.MakeAggression(r.I32(), r.I32()),
        7 => new EventActionEdit.JustOnce(),
        8 => new EventActionEdit.PlayCdTrack(r.I32()),
        9 => new EventActionEdit.SuppressWonderMovies(),
        10 => new EventActionEdit.ChangeTerrain(r.I32(), EventPoints(ref r)),
        11 => new EventActionEdit.DestroyCivilization(r.I32()),
        12 => new EventActionEdit.GiveTechnology(r.I32(), r.I32()),
        13 => new EventActionEdit.Consumed(),
        14 => new EventActionEdit.NativeSound(OptionalText(ref r)!),
        _ => throw new ArgumentException("Unknown event action draft")
    };
    private static void WriteEventEditor(Writer w, SinglePlayerReplayInput.EventEditor input)
    {
        var edit = input.Edit;
        w.I32((int)edit.Kind);
        w.U64(edit.Revision);
        w.U64(edit.Session);
        w.U64(edit.Event);
        WriteEventTrigger(w, edit.Trigger);
        WriteEventAction(w, edit.Action);
        w.Bool(edit.ActionKind.HasValue);
        if (edit.ActionKind is { } kind)
        { w.I32((int)kind); }
        OptionalText(w, edit.Language);
        var result = input.Result;
        WriteReceipt(w, result.Receipt);
        w.U64(result.Session);
        w.U64(result.AddedEvent);
        w.Bool(result.Open);
        w.Bool(result.ClampNotice);
        OptionalBool(w, result.Exported);
        var output = input.Output;
        w.Count(output.CityNames.Count, 256);
        foreach (var check in output.CityNames)
        { w.Text(check.Name); w.Bool(check.Known); }
        OptionalBool(w, output.ReadSucceeded);
        w.Bool(output.Previous is not null);
        if (output.Previous is { } previous)
        { w.Count(previous.Count, MaximumEventFileBytes); w.Raw(previous.ToArray()); }
        OptionalBool(w, output.WriteSucceeded);
        w.Bool(output.AttemptedSha256 is not null);
        if (output.AttemptedSha256 is { } hash)
        { w.Hash(hash); }
        w.Hash(input.WorldSha256);
        w.Hash(input.MediaSha256);
    }
    private static SinglePlayerReplayInput.EventEditor ReadEventEditor(ref Reader r)
    {
        var kind = (EventWorldEditKind)r.I32();
        ulong revision = r.U64(), session = r.U64(), target = r.U64();
        var trigger = ReadEventTrigger(ref r);
        var action = ReadEventAction(ref r);
        EventActionKind? actionKind = r.Bool() ? (EventActionKind)r.I32() : null;
        var edit = new EventWorldEdit(kind, revision, session, target, trigger, action, actionKind, OptionalText(ref r));
        var result = new EventWorldResult(ReadReceipt(ref r), r.U64(), r.U64(), r.Bool(), r.Bool(), OptionalBool(ref r));
        int count = r.Count(256);
        var names = new EventCityNameCheck[count];
        for (int i = 0; i < count; ++i)
        { names[i] = new(r.Text(), r.Bool()); }
        bool? read = OptionalBool(ref r);
        OwnedList<byte>? previous = r.Bool() ? new(r.Raw(r.Count(MaximumEventFileBytes)).ToArray()) : null;
        bool? write = OptionalBool(ref r);
        string? attempted = r.Bool() ? r.Hash() : null;
        return new(edit, result, new(new(names), read, previous, write, attempted), r.Hash(), r.Hash());
    }
}
