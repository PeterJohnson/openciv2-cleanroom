using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

/// <summary>S03 §§8–11 accepted drafts. Creating or discarding a draft changes no live state.</summary>
public abstract record EventTriggerEdit
{
    private EventTriggerEdit() { }
    public sealed record UnitKilled(int Unit, int Attacker, int Defender) : EventTriggerEdit;
    public sealed record CityTaken(EventCityName City, int Attacker, int Defender) : EventTriggerEdit;
    public sealed record Turn(int Value) : EventTriggerEdit;
    public sealed record TurnInterval(int Value) : EventTriggerEdit;
    public sealed record Negotiation(int Talker, int TalkerClass, int Listener, int ListenerClass) : EventTriggerEdit;
    public sealed record ScenarioLoaded : EventTriggerEdit;
    public sealed record RandomTurn(int Denominator) : EventTriggerEdit;
    public sealed record NoSchism(int Defender) : EventTriggerEdit;
    public sealed record ReceivedTechnology(int Receiver, int Technology) : EventTriggerEdit;
}

/// <summary>The host checks CITY text (not live city records); unknown names require explicit acceptance.</summary>
public sealed record EventCityName(string Value, bool AcceptUnknown = false);

public enum EventActionKind
{
    Text, MoveUnit, CreateUnit, ChangeMoney, PlayWaveFile, MakeAggression, JustOnce,
    PlayCdTrack, SuppressWonderMovies, ChangeTerrain, DestroyCivilization, GiveTechnology, Consumed
}

public abstract record EventActionEdit
{
    private EventActionEdit() { }
    public sealed record Text(OwnedList<string?> Lines) : EventActionEdit;
    /// <summary>Null quantity means All. Coordinates are clamped without parity/corner validation.</summary>
    public sealed record MoveUnit(int Unit, int Owner, OwnedList<MapPoint> Rectangle, MapPoint Destination,
        int? Quantity) : EventActionEdit;
    /// <summary>One through ten accepted locations. S03 stores count nine when all ten are supplied.</summary>
    public sealed record CreateUnit(int Unit, int Owner, bool Veteran, EventCityName Home,
        OwnedList<MapPoint> Locations) : EventActionEdit;
    public sealed record ChangeMoney(int Receiver, int Amount) : EventActionEdit;
    public sealed record PlayWaveFile(string Filename) : EventActionEdit;
    /// <summary>Explicit declared audio selection; the trusted owner resolves its path.</summary>
    public sealed record NativeSound(string Resource) : EventActionEdit;
    public sealed record MakeAggression(int Who, int Whom) : EventActionEdit;
    public sealed record JustOnce : EventActionEdit;
    public sealed record PlayCdTrack(int Track) : EventActionEdit;
    public sealed record SuppressWonderMovies : EventActionEdit;
    public sealed record ChangeTerrain(int Terrain, OwnedList<MapPoint> Rectangle) : EventActionEdit;
    public sealed record DestroyCivilization(int Whom) : EventActionEdit;
    public sealed record GiveTechnology(int Receiver, int Technology) : EventActionEdit;
    public sealed record Consumed : EventActionEdit;
}

/// <summary>Host resource policy, not the original native pool. Text counts UTF-16 code units plus
/// one terminator per present field, including retained fields and text after holes.</summary>
public sealed record EventEditorLimits(int Records, int TextUnits);
public enum EventEditResult { Applied, InvalidChoice, StaleTarget, Unavailable, CapacityExceeded }
public enum EventEditorFinish { ClampNotice, Exported }
