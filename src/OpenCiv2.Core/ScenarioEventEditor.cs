using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

/// <summary>S03 §§8–11 live accepted edits under an exclusive host-owned editor session.
/// The owner must stop gameplay and external collection replacement until Finish/Cancel/Dispose.
/// Name queries are pure; this API does not grant player or script editing authority.</summary>
public sealed partial class ScenarioEventEditor : IDisposable
{
    private readonly EventCollection collection;
    private readonly Func<int, string> civilizationName, unitName;
    private readonly Func<string, bool> knownCityName;
    private readonly EventEditorLimits limits;
    private readonly Func<string, string?>? nativeSoundPath;
    private EventCollection? backup;
    private Event[]? originals;
    public bool Running => backup is not null;
    public bool ClampOccurred { get; private set; }

    public ScenarioEventEditor(EventState state, Func<int, string> civilizationName,
        Func<int, string> unitName, Func<string, bool> knownCityName, EventEditorLimits limits,
        Func<string, string?>? nativeSoundPath = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(civilizationName);
        ArgumentNullException.ThrowIfNull(unitName);
        ArgumentNullException.ThrowIfNull(knownCityName);
        ArgumentNullException.ThrowIfNull(limits);
        if (limits.Records < 0 || limits.TextUnits < 0)
        { throw new ArgumentOutOfRangeException(nameof(limits)); }
        collection = state.Collection;
        this.civilizationName = civilizationName;
        this.unitName = unitName;
        this.knownCityName = knownCityName;
        this.limits = limits;
        this.nativeSoundPath = nativeSoundPath;
        var saved = new EventCollection();
        saved.CopyFrom(collection);
        originals = Enumerable.Range(0, collection.Count).Select(collection.At).ToArray();
        backup = saved;
    }

    public OwnedList<EventEditorEntry> Inspect()
    {
        RequireRunning();
        return new(Enumerable.Range(0, collection.Count).Select(i =>
        {
            var entry = collection.At(i);
            return new EventEditorEntry(entry.Identity, new(entry.Values,
                new(entry.Strings.ToArray().Select(s => s.Present ? s.Value : null))));
        }));
    }

    public EventEditResult AddTrigger(EventTriggerEdit edit, out ulong identity)
    {
        RequireRunning();
        identity = 0;
        var draft = new Draft(default, new EventString[Event.StringCount]);
        if (!Trigger(draft, edit))
        { return EventEditResult.InvalidChoice; }
        if (!Fits(null, draft.Strings))
        { return EventEditResult.CapacityExceeded; }
        var entry = collection.Append();
        Publish(entry, draft);
        identity = entry.Identity;
        return EventEditResult.Applied;
    }

    public EventEditResult EditTrigger(ulong identity, EventTriggerEdit edit)
    {
        RequireRunning();
        if (collection.Find(identity) is not { } entry)
        { return EventEditResult.StaleTarget; }
        var draft = new Draft(entry.Values, entry.Strings.ToArray());
        if (!Trigger(draft, edit) || draft.Values.Trigger != entry.Values.Trigger)
        { return EventEditResult.InvalidChoice; }
        return Apply(entry, draft);
    }

    public EventEditResult DeleteTrigger(ulong identity)
    {
        RequireRunning();
        if (collection.Find(identity) is not { } entry)
        { return EventEditResult.StaleTarget; }
        collection.RemoveForEditor(entry);
        collection.Compact();
        return EventEditResult.Applied;
    }

    public bool CanAddAction(ulong identity, EventActionKind kind)
    {
        RequireRunning();
        return collection.Find(identity) is { } entry && Enum.IsDefined(kind)
            && kind != EventActionKind.Consumed && !Enabled(entry.Values.Actions, kind)
            && entry.Values.Trigger is not (EventTrigger.Negotiation or EventTrigger.NoSchism)
            && (entry.Values.Trigger != EventTrigger.ScenarioLoaded || kind is
                EventActionKind.PlayWaveFile or EventActionKind.PlayCdTrack or EventActionKind.SuppressWonderMovies);
    }

    public EventEditResult AddAction(ulong identity, EventActionEdit edit) => Action(identity, edit, true);
    public EventEditResult EditAction(ulong identity, EventActionEdit edit) => Action(identity, edit, false);

    public EventEditResult DeleteAction(ulong identity, EventActionKind kind)
    {
        RequireRunning();
        if (collection.Find(identity) is not { } entry)
        { return EventEditResult.StaleTarget; }
        if (!Enum.IsDefined(kind))
        { return EventEditResult.InvalidChoice; }
        if (!Enabled(entry.Values.Actions, kind))
        { return EventEditResult.Unavailable; }
        SetEnabled(ref entry.Values.Actions, kind, false);
        if (kind == EventActionKind.Text)
        { entry.SetString(Event.TextBegin, default); }
        collection.Compact();
        return EventEditResult.Applied;
    }

    /// <summary>First Finish acknowledges clamping. A subsequent Finish exports and closes even if
    /// the exporter throws. Accepted payload and the separate Loaded indicator are not rolled back.</summary>
    public EventEditorFinish Finish(Action export)
    {
        RequireRunning();
        ArgumentNullException.ThrowIfNull(export);
        if (ClampOccurred)
        {
            ClampOccurred = false;
            return EventEditorFinish.ClampNotice;
        }
        collection.Compact();
        try
        { export(); }
        finally { Close(); }
        return EventEditorFinish.Exported;
    }

    public void Cancel()
    {
        RequireRunning();
        collection.RestoreEditorBackup(backup!, originals!);
        Close();
    }

    public void Dispose() { if (Running) { Cancel(); } }

    private void Close() { backup = null; originals = null; }
    private void RequireRunning()
    { if (!Running) { throw new InvalidOperationException("The event editor session has ended"); } }

    private EventEditResult Apply(Event entry, Draft draft)
    {
        if (!Fits(entry, draft.Strings))
        { return EventEditResult.CapacityExceeded; }
        Publish(entry, draft);
        return EventEditResult.Applied;
    }
    private void Publish(Event entry, Draft draft)
    {
        entry.Values = draft.Values;
        draft.Strings.CopyTo(entry.Strings);
        ClampOccurred |= draft.Clamped;
        collection.Compact();
    }
    private bool Fits(Event? replaced, EventString[] strings)
    {
        if (collection.Count + (replaced is null ? 1L : 0L) > limits.Records)
        { return false; }
        long units = TextUnits(strings);
        for (int i = 0; i < collection.Count; ++i)
        {
            var entry = collection.At(i);
            if (!ReferenceEquals(entry, replaced))
            { units += TextUnits(entry.Strings); }
        }
        return units <= limits.TextUnits;
    }
    private static long TextUnits(ReadOnlySpan<EventString> strings)
    {
        long result = 0;
        foreach (var value in strings)
        { if (value.Present) { result += (long)value.Value.Length + 1; } }
        return result;
    }
    private sealed class Draft(EventValues values, EventString[] strings)
    {
        public EventValues Values = values;
        public EventString[] Strings = strings;
        public bool Clamped;
        public int Clamp(int value, int minimum, int maximum)
        {
            int result = Math.Clamp(value, minimum, maximum);
            Clamped |= result != value;
            return result;
        }
        public bool Name(int field, string text)
        {
            if (text is null || text.Contains('\0'))
            { return false; }
            Strings[field] = new(text);
            return true;
        }
    }
}
