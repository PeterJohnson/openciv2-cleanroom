using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.IO;

namespace OpenCiv2.Platform.Native;

/// <summary>OC2GRC01 local classic gameplay resource closure. Decode is inert and bounded.</summary>
public static class ClassicGameplayResourcesCodec
{
    public const int MaximumWaves = 128, MaximumWaveBytes = 64 * 1024 * 1024;
    public const int MaximumBytes = 144 * 1024 * 1024;
    internal static void Validate(ClassicGameplayResources saved)
    {
        ArgumentNullException.ThrowIfNull(saved.Context);
        ArgumentNullException.ThrowIfNull(saved.Text);
        ArgumentNullException.ThrowIfNull(saved.Waves);
        foreach (string value in new[] { saved.Working, saved.Context.Working, saved.Context.Search, saved.Context.Home,
            saved.Context.Extension, saved.Context.MissionFilename, saved.ScenarioDirectory, saved.MediaHome })
        { ClassicTextSnapshotCodec.Path(value); }
        ClassicTextSnapshotCodec.Validate(saved.Text.Resources);
        if (saved.Text.Resources.Any(r => r.Working != saved.Working)
            || saved.Waves.Count > MaximumWaves)
        { throw new InvalidDataException("Invalid classic gameplay resource context or count"); }
        var names = new HashSet<string>(StringComparer.Ordinal);
        long total = 0;
        foreach (var wave in saved.Waves)
        {
            ArgumentNullException.ThrowIfNull(wave);
            ClassicTextSnapshotCodec.Path(wave.Path);
            if (!names.Add(wave.Path))
            { throw new InvalidDataException("Duplicate classic gameplay wave"); }
            total += wave.Bytes?.Count ?? 0;
        }
        if (total > MaximumWaveBytes)
        { throw new InvalidDataException("Classic gameplay wave bytes exceed their limit"); }
    }
    public static byte[] Encode(ClassicGameplayResources saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        Validate(saved);
        var output = new ByteWriter();
        output.Append("OC2GRC01"u8);
        foreach (string value in new[] { saved.Working, saved.Context.Working, saved.Context.Search, saved.Context.Home,
            saved.Context.Extension, saved.Context.MissionFilename, saved.ScenarioDirectory, saved.MediaHome })
        { Text(output, value); }
        byte[] text = ClassicTextSnapshotCodec.Encode(saved.Text);
        output.I32(text.Length);
        output.Append(text);
        output.I32(saved.Waves.Count);
        foreach (var wave in saved.Waves.OrderBy(w => w.Path, StringComparer.Ordinal))
        {
            Text(output, wave.Path);
            output.I32(wave.Bytes?.Count ?? -1);
            if (wave.Bytes is { } data)
            { output.Append(data.ToArray()); }
        }
        output.Append(SHA256.HashData(output.ToArray()));
        byte[] bytes = output.ToArray();
        if (bytes.Length > MaximumBytes)
        { throw new InvalidDataException("Classic gameplay resource envelope exceeds its limit"); }
        return bytes;
    }
    public static ClassicGameplayResources Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 80 or > MaximumBytes || !bytes.StartsWith("OC2GRC01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid classic gameplay resource envelope"); }
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            string working = Text(ref input);
            var context = new ClassicGameplayTextContext(Text(ref input), Text(ref input), Text(ref input), Text(ref input), Text(ref input));
            string scenario = Text(ref input), home = Text(ref input);
            int length = input.I32();
            if (length < 0 || length > ClassicTextSnapshotCodec.MaximumBytes)
            { throw new InvalidDataException("Invalid classic gameplay text length"); }
            var text = ClassicTextSnapshotCodec.Decode(input.Take(length));
            int count = input.I32();
            if (count is < 0 or > MaximumWaves || count > input.Remaining.Length / 8)
            { throw new InvalidDataException("Invalid classic gameplay wave count"); }
            var waves = new ClassicGameplayWave[count];
            long total = 0;
            for (int i = 0; i < count; ++i)
            {
                string path = Text(ref input);
                length = input.I32();
                if (length is < -1 or > MaximumWaveBytes || total + Math.Max(0, length) > MaximumWaveBytes
                    || i > 0 && StringComparer.Ordinal.Compare(waves[i - 1].Path, path) >= 0)
                { throw new InvalidDataException("Invalid classic gameplay wave length or order"); }
                waves[i] = new(path, length < 0 ? null : new(input.Take(length).ToArray()));
                total += Math.Max(0, length);
            }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing classic gameplay resource bytes"); }
            return new(working, context, scenario, home, text, new(waves));
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated classic gameplay resources", error); }
    }
    private static void Text(ByteWriter output, string value)
    { output.I32(value.Length); foreach (char c in value) { output.U16(c); } }
    private static string Text(ref ByteReader input)
    {
        int count = input.I32();
        if (count is < 0 or > 32768 || count > input.Remaining.Length / 2)
        { throw new InvalidDataException("Invalid classic gameplay resource identity"); }
        var chars = new char[count];
        for (int i = 0; i < count; ++i)
        { chars[i] = (char)input.U16(); }
        return new(chars);
    }
}
