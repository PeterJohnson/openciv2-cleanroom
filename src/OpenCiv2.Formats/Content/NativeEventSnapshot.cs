using OpenCiv2.Base;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats.Content;

public sealed record NativeSavedEvent(string Id, EventInput State);

/// <summary>Owned S02 runtime records and their declared native source identities.
/// Capturing this state alone does not capture an operation suspended in an event action.</summary>
public sealed record NativeEventSnapshot(PackIdentity Owner, FileReceipt Source, OwnedList<NativeSavedEvent> Events)
{
    /// <summary>Null retains the original catalog contract. Otherwise one explicit audio resource
    /// ID per current event, with null entries selecting classic filename fallback.</summary>
    public OwnedList<string?>? EditedSounds { get; init; }
}
