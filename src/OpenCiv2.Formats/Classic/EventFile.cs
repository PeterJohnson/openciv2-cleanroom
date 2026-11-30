using OpenCiv2.Core.State;
using OpenCiv2.IO;

namespace OpenCiv2.Formats.Classic;

/// <summary>S03 §12/X01 safe-failure export. Prepare bytes before file publication;
/// encoding or storage errors propagate to the owning editor for truthful reporting.
/// Accepted event edits and the separate Loaded flag are never changed here.</summary>
public static class ClassicEventFile
{
    public static void Write(IBackupFileStorage storage, EventCollection events,
        IReadOnlyList<string> civilizationNames, string languageExtension = "TXT")
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentException.ThrowIfNullOrEmpty(languageExtension);
        if (languageExtension.IndexOfAny(['/', '\\', '\0']) >= 0 || string.Equals(languageExtension, "BAK", StringComparison.OrdinalIgnoreCase))
        { throw new ArgumentException("Event language extension must name a distinct local file", nameof(languageExtension)); }
        string path = "EVENTS." + languageExtension;
        byte[]? previous = storage.ReadAll(path);
        byte[] bytes = ClassicEventWriter.Encode(events, civilizationNames, previous);
        storage.ReplaceWithBackup(path, "EVENTS.BAK", bytes);
    }
}
