using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.IO;

namespace OpenCiv2.Platform.Native;

/// <summary>OC2TXT01 external classic text inputs. Inert, bounded and independent of the filesystem.</summary>
public static class ClassicTextSnapshotCodec
{
    public const int MaximumFiles = 128, MaximumFileBytes = 4 * 1024 * 1024;
    public const int MaximumPayloadBytes = 64 * 1024 * 1024, MaximumBytes = MaximumPayloadBytes + 44;
    private const int MaximumPath = 32768;
    internal static void Path(string value)
    {
        if (value is null || value.Length > MaximumPath || value.Contains('\0'))
        { throw new InvalidDataException("Invalid classic text lookup identity"); }
    }
    internal static void Validate(OwnedList<ClassicTextResource> resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (resources.Count > MaximumFiles)
        { throw new InvalidDataException("Classic text resource count exceeds its limit"); }
        var identities = new HashSet<(string, string, string)>();
        long bytes = 0;
        foreach (var r in resources)
        {
            ArgumentNullException.ThrowIfNull(r);
            Path(r.Working);
            Path(r.Directory);
            Path(r.Name);
            Path(r.ResolvedPath);
            if (!identities.Add((r.Working, r.Directory, r.Name)) || r.Bytes?.Count > MaximumFileBytes
                || (r.Bytes is null ? r.ResolvedPath.Length != 0 : r.ResolvedPath.Length == 0))
            { throw new InvalidDataException("Duplicate or invalid captured classic text resource"); }
            bytes += 20L + 2L * (r.Working.Length + r.Directory.Length + r.Name.Length + r.ResolvedPath.Length) + (r.Bytes?.Count ?? 0);
        }
        if (bytes > MaximumPayloadBytes)
        { throw new InvalidDataException("Classic text resource byte limit exceeded"); }
    }
    public static byte[] Encode(ClassicTextSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Validate(snapshot.Resources);
        var writer = new ByteWriter();
        writer.Append("OC2TXT01"u8);
        writer.I32(snapshot.Resources.Count);
        foreach (var r in snapshot.Resources.OrderBy(r => r.Working, StringComparer.Ordinal)
            .ThenBy(r => r.Directory, StringComparer.Ordinal).ThenBy(r => r.Name, StringComparer.Ordinal))
        {
            Text(r.Working);
            Text(r.Directory);
            Text(r.Name);
            Text(r.ResolvedPath);
            writer.I32(r.Bytes?.Count ?? -1);
            if (r.Bytes is { } bytes)
            { writer.Append(bytes.ToArray()); }
        }
        writer.Append(SHA256.HashData(writer.ToArray()));
        return writer.ToArray();
        void Text(string value)
        { writer.I32(value.Length); foreach (char c in value) { writer.U16(c); } }
    }
    public static ClassicTextSnapshot Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 44 or > MaximumBytes || !bytes.StartsWith("OC2TXT01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid classic text snapshot envelope"); }
        try
        {
            var reader = new ByteReader(bytes[8..^32]);
            int count = reader.I32();
            if (count is < 0 or > MaximumFiles || count > reader.Remaining.Length / 20)
            { throw new InvalidDataException("Invalid classic text resource count"); }
            var resources = new ClassicTextResource[count];
            for (int i = 0; i < count; ++i)
            {
                string working = Text(ref reader), directory = Text(ref reader), name = Text(ref reader), path = Text(ref reader);
                int length = reader.I32();
                if (length is < -1 or > MaximumFileBytes)
                { throw new InvalidDataException("Invalid classic text resource length"); }
                resources[i] = new(working, directory, name, path, length == -1 ? null : new(reader.Take(length).ToArray()));
                if (i > 0 && Compare(resources[i - 1], resources[i]) >= 0)
                { throw new InvalidDataException("Classic text resources are not in canonical order"); }
            }
            if (!reader.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing classic text snapshot bytes"); }
            return new(new(resources));
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated classic text snapshot", error); }
    }
    private static string Text(ref ByteReader reader)
    {
        int count = reader.I32();
        if (count is < 0 or > MaximumPath || count > reader.Remaining.Length / 2)
        { throw new InvalidDataException("Invalid classic text lookup length"); }
        var chars = new char[count];
        for (int i = 0; i < count; ++i)
        { chars[i] = (char)reader.U16(); }
        return new(chars);
    }
    private static int Compare(ClassicTextResource a, ClassicTextResource b)
    {
        int order = StringComparer.Ordinal.Compare(a.Working, b.Working);
        if (order == 0)
        { order = StringComparer.Ordinal.Compare(a.Directory, b.Directory); }
        return order == 0 ? StringComparer.Ordinal.Compare(a.Name, b.Name) : order;
    }
}
