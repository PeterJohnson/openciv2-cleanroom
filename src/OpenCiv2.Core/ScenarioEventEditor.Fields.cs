using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public sealed partial class ScenarioEventEditor
{
    private static bool Civilization(int value) => value is >= 1 and <= 7;
    private static bool TriggerCivilization(int value) => value == -2 || Civilization(value);
    private static bool Unit(int value) => value is >= 0 and <= 61;
    private static bool Technology(int value) => value is >= 0 and <= 99;
    private static bool ControlClass(int value) => value is 1 or 2 or 4;
    private bool TriggerName(Draft draft, int field, int civilization) =>
        TriggerCivilization(civilization) && draft.Name(field, civilization == -2 ? "ANYBODY" : civilizationName(civilization));
    private bool UnitName(Draft draft, int field, int unit, bool any = false) =>
        (Unit(unit) || any && unit == -2) && draft.Name(field, unit == -2 ? "ANYUNIT" : unitName(unit));
    private static bool Owner(EventTrigger trigger, int civilization) => Civilization(civilization)
        || civilization == -4 || trigger != EventTrigger.ReceivedTechnology && civilization == -3;
    private bool OwnerName(Draft draft, int field, int civilization) =>
        Owner(draft.Values.Trigger, civilization) && draft.Name(field, civilization >= 0 ? civilizationName(civilization)
            : draft.Values.Trigger == EventTrigger.ReceivedTechnology ? "TRIGGERRECEIVER"
            : civilization == -3 ? "TRIGGERATTACKER" : "TRIGGERDEFENDER");
    private bool CityName(Draft draft, int field, EventCityName? name) =>
        name is not null && !string.IsNullOrEmpty(name.Value) && !name.Value.Contains('\0')
        && name.Value.EnumerateRunes().Count() <= 23 && (name.AcceptUnknown || knownCityName(name.Value))
        && draft.Name(field, name.Value);

    private bool Trigger(Draft draft, EventTriggerEdit? edit)
    {
        ref var v = ref draft.Values;
        switch (edit)
        {
            case EventTriggerEdit.UnitKilled e:
                if (!UnitName(draft, 0, e.Unit) || !TriggerName(draft, 2, e.Attacker) || !TriggerName(draft, 3, e.Defender))
                { return false; }
                v.Trigger = EventTrigger.UnitKilled;
                v.UnitType = e.Unit;
                v.WhoCiv = e.Attacker;
                v.WhomCiv = e.Defender;
                return true;
            case EventTriggerEdit.CityTaken e:
                if (!CityName(draft, 1, e.City) || !TriggerName(draft, 2, e.Attacker) || !TriggerName(draft, 3, e.Defender))
                { return false; }
                v.Trigger = EventTrigger.CityTaken;
                v.WhoCiv = e.Attacker;
                v.WhomCiv = e.Defender;
                return true;
            case EventTriggerEdit.Turn e:
                v.Trigger = EventTrigger.Turn;
                v.Turn = draft.Clamp(e.Value, -1, 32767);
                return true;
            case EventTriggerEdit.TurnInterval e:
                v.Trigger = EventTrigger.TurnInterval;
                v.Turn = draft.Clamp(e.Value, 0, 32767);
                return true;
            case EventTriggerEdit.Negotiation e:
                if (!TriggerName(draft, 2, e.Talker) || !ControlClass(e.TalkerClass)
                    || !TriggerName(draft, 3, e.Listener) || !ControlClass(e.ListenerClass))
                { return false; }
                v.Trigger = EventTrigger.Negotiation;
                v.WhoCiv = e.Talker;
                v.TalkerType = e.TalkerClass;
                v.WhomCiv = e.Listener;
                v.ListenerType = e.ListenerClass;
                return true;
            case EventTriggerEdit.ScenarioLoaded:
                v.Trigger = EventTrigger.ScenarioLoaded;
                return true;
            case EventTriggerEdit.RandomTurn e:
                v.Trigger = EventTrigger.RandomTurn;
                v.Denominator = draft.Clamp(e.Denominator, 1, 1000);
                return true;
            case EventTriggerEdit.NoSchism e:
                if (!TriggerName(draft, 3, e.Defender))
                { return false; }
                v.Trigger = EventTrigger.NoSchism;
                v.WhomCiv = e.Defender;
                return true;
            case EventTriggerEdit.ReceivedTechnology e:
                if (!TriggerName(draft, 3, e.Receiver) || !Technology(e.Technology))
                { return false; }
                v.Trigger = EventTrigger.ReceivedTechnology;
                v.WhomCiv = e.Receiver;
                v.Technology = e.Technology;
                return true;
            default:
                return false;
        }
    }

    private EventEditResult Action(ulong identity, EventActionEdit edit, bool add)
    {
        RequireRunning();
        if (collection.Find(identity) is not { } entry)
        { return EventEditResult.StaleTarget; }
        EventActionKind? selected = edit switch
        {
            EventActionEdit.Text => EventActionKind.Text,
            EventActionEdit.MoveUnit => EventActionKind.MoveUnit,
            EventActionEdit.CreateUnit => EventActionKind.CreateUnit,
            EventActionEdit.ChangeMoney => EventActionKind.ChangeMoney,
            EventActionEdit.PlayWaveFile or EventActionEdit.NativeSound => EventActionKind.PlayWaveFile,
            EventActionEdit.MakeAggression => EventActionKind.MakeAggression,
            EventActionEdit.JustOnce => EventActionKind.JustOnce,
            EventActionEdit.PlayCdTrack => EventActionKind.PlayCdTrack,
            EventActionEdit.SuppressWonderMovies => EventActionKind.SuppressWonderMovies,
            EventActionEdit.ChangeTerrain => EventActionKind.ChangeTerrain,
            EventActionEdit.DestroyCivilization => EventActionKind.DestroyCivilization,
            EventActionEdit.GiveTechnology => EventActionKind.GiveTechnology,
            EventActionEdit.Consumed => EventActionKind.Consumed,
            _ => null
        };
        if (selected is not { } kind)
        { return EventEditResult.InvalidChoice; }
        if (add ? !CanAddAction(identity, kind) : !Enabled(entry.Values.Actions, kind))
        { return EventEditResult.Unavailable; }
        var draft = new Draft(entry.Values, entry.Strings.ToArray());
        if (!ActionFields(draft, edit))
        { return EventEditResult.InvalidChoice; }
        SetEnabled(ref draft.Values.Actions, kind, true);
        return Apply(entry, draft);
    }

    private bool ActionFields(Draft draft, EventActionEdit edit)
    {
        ref var v = ref draft.Values;
        switch (edit)
        {
            case EventActionEdit.Text e:
                if (e.Lines is null || e.Lines.Count > 20)
                { return false; }
                Array.Clear(draft.Strings, Event.TextBegin, 20);
                for (int i = 0; i < e.Lines.Count; ++i)
                {
                    if (!string.IsNullOrEmpty(e.Lines[i]) && !draft.Name(Event.TextBegin + i, e.Lines[i]!))
                    { return false; }
                }
                return true;
            case EventActionEdit.MoveUnit e:
                if (!UnitName(draft, 25, e.Unit, any: true) || !OwnerName(draft, 24, e.Owner)
                    || e.Rectangle is null || e.Rectangle.Count != 4)
                { return false; }
                v.MoveUnitType = e.Unit;
                v.MoveOwnerCiv = e.Owner;
                for (int i = 0; i < 4; ++i)
                { v.MoveRectangle[i] = Point(draft, e.Rectangle[i]); }
                v.MoveTo = Point(draft, e.Destination);
                v.MoveCount = e.Quantity is { } quantity ? draft.Clamp(quantity, 0, 32767) : -2;
                return true;
            case EventActionEdit.CreateUnit e:
                if (!UnitName(draft, 29, e.Unit) || !OwnerName(draft, 28, e.Owner) || !CityName(draft, 30, e.Home)
                    || e.Locations is null || e.Locations.Count is < 1 or > 10)
                { return false; }
                v.CreateUnitType = e.Unit;
                v.CreateOwnerCiv = e.Owner;
                v.CreateVeteran = e.Veteran;
                v.CreateLocations = default;
                for (int i = 0; i < e.Locations.Count; ++i)
                { v.CreateLocations[i] = Point(draft, e.Locations[i]); }
                v.CreateLocationCount = Math.Min(e.Locations.Count, 9);
                return true;
            case EventActionEdit.ChangeMoney e:
                if (!OwnerName(draft, 33, e.Receiver))
                { return false; }
                v.MoneyReceiverCiv = e.Receiver;
                v.MoneyAmount = draft.Clamp(e.Amount, -30000, 30000);
                return true;
            case EventActionEdit.PlayWaveFile e:
                if (string.IsNullOrEmpty(e.Filename) || e.Filename.EnumerateRunes().Count() > 10)
                { return false; }
                return draft.Name(34, (e.Filename.Contains('.') ? e.Filename : e.Filename + ".WAV").ToUpperInvariant());
            case EventActionEdit.NativeSound e:
                return e.Resource is not null && nativeSoundPath?.Invoke(e.Resource) is { Length: > 0 } path
                    && draft.Name(34, path);
            case EventActionEdit.MakeAggression e:
                if (!Civilization(e.Who) || !Civilization(e.Whom) || !draft.Name(27, civilizationName(e.Who))
                    || !draft.Name(26, civilizationName(e.Whom)))
                { return false; }
                v.AggressionWhoCiv = e.Who;
                v.AggressionWhomCiv = e.Whom;
                return true;
            case EventActionEdit.PlayCdTrack e:
                v.CdTrack = draft.Clamp(e.Track, 2, 24);
                return true;
            case EventActionEdit.ChangeTerrain e:
                if (e.Terrain is < 0 or > 10 || e.Rectangle is null || e.Rectangle.Count != 4)
                { return false; }
                v.TerrainType = e.Terrain;
                for (int i = 0; i < 4; ++i)
                { v.TerrainRectangle[i] = Point(draft, e.Rectangle[i]); }
                return true;
            case EventActionEdit.DestroyCivilization e:
                if (!Owner(v.Trigger, e.Whom))
                { return false; }
                v.DestroyCiv = e.Whom;
                return true;
            case EventActionEdit.GiveTechnology e:
                if (!Owner(v.Trigger, e.Receiver) || !Technology(e.Technology))
                { return false; }
                v.GiveTechCiv = e.Receiver;
                v.GiveTech = e.Technology;
                return true;
            case EventActionEdit.JustOnce or EventActionEdit.SuppressWonderMovies or EventActionEdit.Consumed:
                return true;
            default:
                return false;
        }
    }

    private static MapPoint Point(Draft draft, MapPoint point) => new(draft.Clamp(point.X, 0, 32767), draft.Clamp(point.Y, 0, 32767));

    private static bool Enabled(EventActions flags, EventActionKind kind) => kind switch
    {
        EventActionKind.Text => flags.Text,
        EventActionKind.MoveUnit => flags.MoveUnit,
        EventActionKind.CreateUnit => flags.CreateUnit,
        EventActionKind.ChangeMoney => flags.ChangeMoney,
        EventActionKind.PlayWaveFile => flags.PlayWaveFile,
        EventActionKind.MakeAggression => flags.MakeAggression,
        EventActionKind.JustOnce => flags.JustOnce,
        EventActionKind.PlayCdTrack => flags.PlayCdTrack,
        EventActionKind.SuppressWonderMovies => flags.SuppressWonderMovies,
        EventActionKind.ChangeTerrain => flags.ChangeTerrain,
        EventActionKind.DestroyCivilization => flags.DestroyCivilization,
        EventActionKind.GiveTechnology => flags.GiveTechnology,
        EventActionKind.Consumed => flags.Consumed,
        _ => false
    };
    private static void SetEnabled(ref EventActions flags, EventActionKind kind, bool value)
    {
        switch (kind)
        {
            case EventActionKind.Text:
                flags.Text = value;
                break;
            case EventActionKind.MoveUnit:
                flags.MoveUnit = value;
                break;
            case EventActionKind.CreateUnit:
                flags.CreateUnit = value;
                break;
            case EventActionKind.ChangeMoney:
                flags.ChangeMoney = value;
                break;
            case EventActionKind.PlayWaveFile:
                flags.PlayWaveFile = value;
                break;
            case EventActionKind.MakeAggression:
                flags.MakeAggression = value;
                break;
            case EventActionKind.JustOnce:
                flags.JustOnce = value;
                break;
            case EventActionKind.PlayCdTrack:
                flags.PlayCdTrack = value;
                break;
            case EventActionKind.SuppressWonderMovies:
                flags.SuppressWonderMovies = value;
                break;
            case EventActionKind.ChangeTerrain:
                flags.ChangeTerrain = value;
                break;
            case EventActionKind.DestroyCivilization:
                flags.DestroyCivilization = value;
                break;
            case EventActionKind.GiveTechnology:
                flags.GiveTechnology = value;
                break;
            case EventActionKind.Consumed:
                flags.Consumed = value;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
    }
}
