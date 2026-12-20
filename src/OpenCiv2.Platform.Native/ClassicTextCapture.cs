using OpenCiv2.Base;
using OpenCiv2.Formats.Classic;
using OpenCiv2.IO.Native;

namespace OpenCiv2.Platform.Native;

/// <summary>One exact native lookup, including absence. Paths are opaque replay identities,
/// never permission to open a file while replaying.</summary>
public sealed record ClassicTextResource(string Working, string Directory, string Name,
    string ResolvedPath, OwnedList<byte>? Bytes);

/// <summary>Owned external text dependencies. An undeclared lookup fails rather than consulting disk.</summary>
public sealed class ClassicTextSnapshot
{
    private readonly Dictionary<(string Working, string Directory, string Name), ClassicTextResource> resources;
    public OwnedList<ClassicTextResource> Resources { get; }
    public ClassicTextSnapshot(OwnedList<ClassicTextResource> resources)
    {
        ClassicTextSnapshotCodec.Validate(resources);
        Resources = resources;
        this.resources = resources.ToDictionary(r => (r.Working, r.Directory, r.Name));
    }
    public OpenedText Open(string working, string directory, string name)
    {
        if (!resources.TryGetValue((working, directory, name), out var resource))
        { throw new InvalidDataException("Replay requested an uncaptured classic text resource"); }
        return Open(resource);
    }
    /// <summary>Extend a replay/input closure without rereading or replacing first bytes or
    /// first absences. The new immutable snapshot enforces the aggregate codec budget.</summary>
    public ClassicTextSnapshot RetainFirst(ClassicTextSnapshot additional)
    {
        ArgumentNullException.ThrowIfNull(additional);
        var combined = new Dictionary<(string Working, string Directory, string Name), ClassicTextResource>(resources);
        foreach (var resource in additional.Resources)
        { combined.TryAdd((resource.Working, resource.Directory, resource.Name), resource); }
        return new(new(combined.Values.OrderBy(r => r.Working, StringComparer.Ordinal)
            .ThenBy(r => r.Directory, StringComparer.Ordinal).ThenBy(r => r.Name, StringComparer.Ordinal)));
    }
    internal static OpenedText Open(ClassicTextResource resource) => resource.Bytes is { } bytes
        ? ClassicTextFiles.Captured(resource.ResolvedPath, bytes.ToArray()) : new();
}

/// <summary>Freeze each first lookup through the real native resolver. The complete lookup context
/// distinguishes relative paths across directory changes, and preserves native symlink/case selection.
/// A failed or over-budget capture rejects export while subsequent gameplay continues through native I/O.</summary>
public sealed class ClassicTextCapture(ClassicStorage storage)
{
    private readonly Dictionary<(string Working, string Directory, string Name), ClassicTextResource> resources = [];
    private long retainedBytes;
    public bool Valid { get; private set; } = true;
    public string? Failure { get; private set; }
    internal OpenedText Omit(string directory, string name)
    {
        resources.TryAdd((storage.Working, directory, name), new(storage.Working, directory, name, "", null));
        return new();
    }

    public OpenedText Open(string directory, string name)
    {
        var key = (storage.Working, directory, name);
        if (resources.TryGetValue(key, out var existing))
        { return ClassicTextSnapshot.Open(existing); }
        if (!Valid)
        { return new ClassicTextFiles(storage).Open(directory, name); }
        try
        {
            ClassicTextSnapshotCodec.Path(key.Working);
            ClassicTextSnapshotCodec.Path(directory);
            ClassicTextSnapshotCodec.Path(name);
            if (resources.Count == ClassicTextSnapshotCodec.MaximumFiles)
            { throw new InvalidDataException("Classic text capture file limit exceeded"); }
            using var input = storage.OpenReadStream(directory, name, out string path);
            string resolved = input is null ? "" : ClassicStorage.ClassicPath(path);
            ClassicTextSnapshotCodec.Path(resolved);
            long cost = 20L + 2L * (key.Working.Length + directory.Length + name.Length + resolved.Length);
            if (input is not null)
            {
                if (input.Length > ClassicTextSnapshotCodec.MaximumFileBytes)
                { throw new InvalidDataException("Classic text capture file byte limit exceeded"); }
                cost += input.Length;
            }
            if (retainedBytes + cost > ClassicTextSnapshotCodec.MaximumPayloadBytes)
            { throw new InvalidDataException("Classic text capture byte limit exceeded"); }
            byte[]? bytes = input is null ? null : new byte[checked((int)input.Length)];
            if (bytes is not null)
            {
                input!.ReadExactly(bytes);
                if (input.ReadByte() != -1)
                { throw new IOException("Classic text input changed during capture"); }
            }
            var resource = new ClassicTextResource(key.Working, directory, name, resolved, bytes is null ? null : new(bytes));
            resources.Add(key, resource);
            retainedBytes += cost;
            return ClassicTextSnapshot.Open(resource);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            Valid = false;
            Failure = error.Message;
            return new ClassicTextFiles(storage).Open(directory, name);
        }
    }
    public ClassicTextSnapshot Capture()
    {
        if (!Valid)
        { throw new InvalidOperationException("Classic text recording is incomplete: " + Failure); }
        return new(new(resources.Values.OrderBy(r => r.Working, StringComparer.Ordinal)
            .ThenBy(r => r.Directory, StringComparer.Ordinal).ThenBy(r => r.Name, StringComparer.Ordinal)));
    }
}
