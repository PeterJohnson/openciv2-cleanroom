using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.State;

/// <summary>S02 trigger values are exact alternatives, not combinable flags.</summary>
public enum EventTrigger
{
    None, UnitKilled, CityTaken, Turn, TurnInterval, Negotiation, ScenarioLoaded,
    RandomTurn, NoSchism, ReceivedTechnology, DenyNegotiation, Unrecognized
}

/// <summary>F02/S02 retained semantic operands; serialized presence and opaque bytes belong to Formats.</summary>
public record struct EventValues
{
    public EventTrigger Trigger;
    public EventActions Actions;
    public int UnitType, WhoCiv, TalkerType, WhomCiv, ListenerType, Turn, Denominator, Technology;
    public int MoveOwnerCiv, MoveUnitType, MoveCount;
    public Fixed4<MapPoint> MoveRectangle;
    public MapPoint MoveTo;
    public int AggressionWhomCiv, AggressionWhoCiv, CreateOwnerCiv, CreateUnitType;
    public Fixed10<MapPoint> CreateLocations;
    public int CreateLocationCount;
    public bool CreateVeteran;
    public int AuxiliaryScalar, MoneyReceiverCiv, MoneyAmount;
    public bool DenyNegotiation;
    public int CdTrack, TerrainType;
    public Fixed4<MapPoint> TerrainRectangle;
    public int DestroyCiv, GiveTech, GiveTechCiv;
}

/// <summary>S02 §2 shared logical string identity. Absent differs from present empty.</summary>
public readonly struct EventString : IEquatable<EventString>
{
    private sealed class Backing(string text) { public string Text = text; }

    private readonly Backing? backing;

    public EventString(string text) => backing = new(text ?? throw new ArgumentNullException(nameof(text)));

    public bool Present => backing is not null;
    public string Value
    {
        get => (backing ?? throw new ArgumentOutOfRangeException(nameof(Value), "Event string is absent")).Text;
        set =>
            (backing
                ?? throw new ArgumentOutOfRangeException(nameof(Value), "Event string is absent")).Text = value
                ?? throw new ArgumentNullException(nameof(value));
    }

    public bool Equals(EventString other) => ReferenceEquals(backing, other.backing);

    public override bool Equals(object? obj) => obj is EventString other && Equals(other);

    public override int GetHashCode() => backing?.GetHashCode() ?? 0;

    public static bool operator ==(EventString left, EventString right) => left.Equals(right);

    public static bool operator !=(EventString left, EventString right) => !left.Equals(right);
}
public sealed record EventInput(EventValues Values, OwnedList<string?> Strings);
/// <summary>Owned continuation payload. String references address the snapshot's shared text pool,
/// preserving aliases without sharing mutable EventString backing with a running collection.</summary>
public sealed record EventCollectionRecord(ulong Identity, EventValues Values, OwnedList<int?> Strings);
public sealed record EventCollectionSnapshot(ulong NextIdentity, OwnedList<string> Text,
    OwnedList<EventCollectionRecord> Events);
public sealed class Event
{
    public const int StringCount = 35, TextBegin = 4, OtherBegin = 24;

    internal Event(ulong identity) => Identity = identity;

    public ulong Identity { get; }
    public EventValues Values;
    private readonly EventString[] strings = new EventString[StringCount];
    public Span<EventString> Strings => strings;

    public void SetString(int field, EventString text) => strings[field] = text;
}
public sealed class EventCollection
{
    private List<Event> entries = [];
    private ulong nextIdentity = 1;
    public int Count => entries.Count;
    public bool Pristine => entries.Count == 0 && nextIdentity == 1;

    public Event At(int index) => entries[index];

    public bool Contains(Event? value) => value is not null && entries.Contains(value);

    public Event? Find(ulong identity) => entries.Find(e => e.Identity == identity);

    public EventCollectionSnapshot Capture()
    {
        var indices = new Dictionary<EventString, int>();
        var text = new List<string>();
        var records = new List<EventCollectionRecord>();
        foreach (var entry in entries)
        {
            var references = new int?[Event.StringCount];
            for (int field = 0; field < references.Length; ++field)
            {
                var value = entry.Strings[field];
                if (!value.Present)
                { continue; }
                if (!indices.TryGetValue(value, out int index))
                {
                    index = text.Count;
                    indices.Add(value, index);
                    text.Add(value.Value);
                }
                references[field] = index;
            }
            records.Add(new(entry.Identity, entry.Values, new(references)));
        }
        return new(nextIdentity, new(text), new(records));
    }

    public static void ValidateSnapshot(EventCollectionSnapshot saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.NextIdentity == 0 || saved.Text is null || saved.Events is null || saved.Text.Any(text => text is null))
        { throw new ArgumentException("Incomplete event collection snapshot"); }
        ulong previous = 0;
        int nextText = 0;
        foreach (var entry in saved.Events)
        {
            if (entry is null || entry.Identity <= previous || entry.Identity >= saved.NextIdentity
                || entry.Strings is null || entry.Strings.Count != Event.StringCount)
            { throw new ArgumentException("Invalid event identity or string backing"); }
            previous = entry.Identity;
            foreach (var index in entry.Strings)
            {
                if (index is not { } i)
                { continue; }
                if (i < 0 || i >= saved.Text.Count || i > nextText)
                { throw new ArgumentException("Invalid event text reference"); }
                if (i == nextText)
                { ++nextText; }
            }
        }
        if (nextText != saved.Text.Count)
        { throw new ArgumentException("Unreferenced event text backing"); }
    }

    /// <summary>Install retained IDs and aliases without running S02. Allocation and validation
    /// finish before replacing the collection; old Event references are invalid after success.</summary>
    public void Restore(EventCollectionSnapshot saved)
    {
        ValidateSnapshot(saved);
        var text = saved.Text.Select(value => new EventString(value)).ToArray();
        var replacement = new List<Event>(saved.Events.Count);
        foreach (var record in saved.Events)
        {
            var entry = new Event(record.Identity) { Values = record.Values };
            for (int field = 0; field < Event.StringCount; ++field)
            { if (record.Strings[field] is { } index) { entry.SetString(field, text[index]); } }
            replacement.Add(entry);
        }
        entries = replacement;
        nextIdentity = saved.NextIdentity;
    }

    public Event Append()
    {
        if (nextIdentity == ulong.MaxValue)
        {
            throw new OverflowException("Event logical identities exhausted");
        }

        var result = new Event(nextIdentity);
        entries.Add(result);
        ++nextIdentity;
        return result;
    }

    public void Reset() => entries.Clear();

    internal void RemoveForEditor(Event entry) => entries.Remove(entry);

    /// <summary>S03 cancel restores S02 logical copies and the original event handles. IDs allocated
    /// by cancelled edits stay retired, so stale drafts cannot target a subsequent new event.</summary>
    internal void RestoreEditorBackup(EventCollection backup, Event[] originals)
    {
        if (backup.Count != originals.Length)
        { throw new ArgumentException("Editor backup mismatch"); }
        var restored = new EventCollection();
        restored.CopyFrom(backup);
        var replacement = new List<Event>(originals);
        for (int i = 0; i < originals.Length; ++i)
        {
            originals[i].Values = restored.At(i).Values;
            restored.At(i).Strings.CopyTo(originals[i].Strings);
        }
        entries = replacement;
    }

    /// <summary>S02 §2: append payloads before copying strings from both heads; text holes retain aliases.</summary>
    public void CopyFrom(EventCollection source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (ReferenceEquals(this, source))
        {
            throw new ArgumentException("Event self-copy has no finite admitted traversal", nameof(source));
        }

        foreach (var from in source.entries)
        {
            var to = Append();
            to.Values = from.Values;
            from.Strings.CopyTo(to.Strings);
        }
        for (int i = 0; i < source.Count; ++i)
        {
            var from = source.At(i);
            var to = At(i);
            for (int field = 0; field < Event.StringCount; ++field)
            {
                if (field >= Event.TextBegin && field < Event.OtherBegin && !from.Strings[field].Present)
                {
                    field = Event.OtherBegin - 1;
                    continue;
                }
                if (from.Strings[field].Present)
                {
                    to.SetString(field, new(from.Strings[field].Value));
                }
            }
        }
    }

    public void Compact()
    {
        var replacement = new EventCollection();
        replacement.CopyFrom(this);
        for (int i = 0; i < Count; ++i)
        {
            replacement.At(i).Strings.CopyTo(At(i).Strings);
        }
    }

    /// <summary>Prepare complete replacement before publication; IDs remain monotonic within the collection.</summary>
    public void Install(OwnedList<EventInput> input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var replacement = new EventCollection { nextIdentity = nextIdentity };
        foreach (var source in input)
        {
            if (source.Strings.Count != Event.StringCount)
            {
                throw new ArgumentException("Event input requires 35 optional string fields", nameof(input));
            }

            var entry = replacement.Append();
            entry.Values = source.Values;
            for (int field = 0; field < Event.StringCount; ++field)
            {
                if (source.Strings[field] is { } text)
                {
                    entry.SetString(field, new(text));
                }
            }
        }
        entries = replacement.entries;
        nextIdentity = replacement.nextIdentity;
    }
}
public sealed class EventState
{
    public EventCollection Collection { get; } = new();
    public bool Loaded;
}
