using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum EventWorldEditKind { Begin, AddTrigger, EditTrigger, DeleteTrigger, AddAction, EditAction, DeleteAction, Cancel, Finish }
/// <summary>Trusted S03 request. Begin uses Session zero and an optional language extension.
/// Subsequent requests carry the session and revision from the latest inspection.</summary>
public sealed record EventWorldEdit(EventWorldEditKind Kind, ulong Revision, ulong Session = 0, ulong Event = 0,
    EventTriggerEdit? Trigger = null, EventActionEdit? Action = null, EventActionKind? ActionKind = null, string? Language = null);
public sealed record EventWorldResult(InputReceipt Receipt, ulong Session, ulong AddedEvent, bool Open, bool ClampNotice, bool? Exported);
public sealed record EventWorldAction(EventActionKind Kind, EventActionEdit Draft)
{
    // S03 retains all ten pairs even when the stored creation count is nine.
    public int? StoredLocationCount { get; init; }
    public OwnedList<MapPoint>? StoredLocations { get; init; }
}
public sealed record EventWorldRow(ulong Identity, string Kind, EventTriggerEdit? Trigger, OwnedList<EventWorldAction> Actions,
    OwnedList<string?> SavedNames);
public sealed record EventAudioResource(string Id, string Path);
public sealed record EventFileContext(string Directory, string Working, string Search, string Home, string Language);
public sealed record EventWorldInspection(ulong Revision, ulong Session, bool Open, bool ClampOccurred,
    OwnedList<EventWorldRow> Events, OwnedList<string> Civilizations, OwnedList<string> Units,
    OwnedList<string> Technologies, OwnedList<string> Terrain, OwnedList<EventAudioResource> Audio)
{
    public EventEditorLimits? Limits { get; init; }
    public long TextUnits { get; init; }
    public EventFileContext? Files { get; init; }
}
public interface IEventWorldEditor
{
    EventWorldInspection? Inspect();
    bool KnownCityName(string name);
    EventWorldResult Apply(EventWorldEdit edit);
}

/// <summary>Observed external inputs for isolated replay. No recorded path grants file access.</summary>
public sealed record EventCityNameCheck(string Name, bool Known);
public sealed record EventEditorOutput(OwnedList<EventCityNameCheck> CityNames, bool? ReadSucceeded,
    OwnedList<byte>? Previous, bool? WriteSucceeded, string? AttemptedSha256);
