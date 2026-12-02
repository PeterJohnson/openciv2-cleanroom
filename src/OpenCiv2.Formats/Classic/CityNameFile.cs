using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Formats.Classic;

public enum ClassicCityFileKind { HomeSkipped, Absent, Replace }
public sealed class ClassicCityFileWrite
{
    public ClassicCityFileKind Kind { get; }
    public string Destination { get; }
    public OwnedList<byte> Bytes { get; }
    internal ClassicCityFileWrite(ClassicCityFileKind kind, string destination, byte[] bytes)
    { Kind = kind; Destination = destination; Bytes = new(bytes); }
}

/// <summary>S04 §7 / X01. Owned CITY header replacement uses atomic publication,
/// rather than the original destructive CITY.TMP sequence. No process chdir or scratch-file deletion.</summary>
public static class ClassicCityNameFile
{
    public static byte[] Rewrite(byte[] source, OwnedList<TribeCityName> names, TextCase comparison)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(comparison);
        if (names.Count != RuleLimits.Tribes)
        { throw new ArgumentException("CITY rewrite requires all tribe names", nameof(names)); }
        var oldNames = names.Select(name => ClassicText.EncodeWindows1252(name.Before, "CITY old header")).ToArray();
        using var output = new MemoryStream();
        int offset = 0;
        while (offset < source.Length)
        {
            int start = offset, count = 0;
            while (offset < source.Length && count < 255)
            {
                byte value = source[offset++];
                ++count;
                if (value == '\r' && offset < source.Length && source[offset] == '\n')
                { ++offset; value = (byte)'\n'; }
                if (value == '\n')
                { break; }
            }
            var chunk = source.AsSpan(start, offset - start);
            bool replaced = false;
            if (chunk[0] == '@' && !(chunk.Length >= 5 && comparison.Equal(chunk.Slice(1, 4), "STOP"u8)))
            {
                for (int tribe = 0; tribe < names.Count; ++tribe)
                {
                    var old = oldNames[tribe];
                    if (chunk.Length - 1 < old.Length || !comparison.Equal(chunk.Slice(1, old.Length), old))
                    { continue; }
                    string name = names[tribe].After;
                    if (name.IndexOfAny(['\0', '\u001a', '\r', '\n']) >= 0)
                    { throw new InvalidDataException("CITY header name contains structural control characters"); }
                    output.Write(ClassicText.EncodeWindows1252(comparison.UppercasePath("@" + name), "CITY header"));
                    output.Write("\r\n"u8);
                    replaced = true;
                    break;
                }
            }
            if (!replaced)
            { output.Write(chunk); }
        }
        return output.ToArray();
    }

    public static ClassicCityFileWrite Prepare(IBackupFileStorage storage, OwnedList<TribeCityName> names,
        string scenarioDirectory, string homeDirectory, TextCase comparison, string languageExtension = "TXT")
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(comparison);
        Directory(scenarioDirectory);
        Directory(homeDirectory);
        ArgumentException.ThrowIfNullOrEmpty(languageExtension);
        if (languageExtension.IndexOfAny(['/', '\\', '\0', '.', ':']) >= 0
            || string.Equals(languageExtension, "TMP", StringComparison.OrdinalIgnoreCase))
        { throw new ArgumentException("CITY language extension must name a distinct local file", nameof(languageExtension)); }
        string destination = scenarioDirectory + (scenarioDirectory.EndsWith('/') || scenarioDirectory.EndsWith('\\') ? "" : "\\") + "CITY." + languageExtension;
        if (string.Equals(scenarioDirectory, homeDirectory, StringComparison.Ordinal))
        { return new(ClassicCityFileKind.HomeSkipped, destination, []); }
        var source = storage.ReadAll(destination);
        return source is null ? new(ClassicCityFileKind.Absent, destination, [])
            : new(ClassicCityFileKind.Replace, destination, Rewrite(source, names, comparison));
    }
    public static void Publish(IExportFileStorage storage, ClassicCityFileWrite prepared)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(prepared);
        if (prepared.Kind == ClassicCityFileKind.Replace)
        { storage.ReplaceAll(prepared.Destination, prepared.Bytes.ToArray()); }
    }
    private static void Directory(string value)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        if (value.Contains('\0'))
        { throw new ArgumentException("CITY directories cannot contain NUL", nameof(value)); }
    }
}
