using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal sealed record DesktopHotseatReplayEnvironment(ClassicGameplayResources Resources, bool PrepareScenarioText,
    string StorageRoot, Dictionary<string, byte[]> Storage, SinglePlayerReplayView View)
{
    public DesktopTimerInitial? Timer { get; init; }
}

/// <summary>Private native owner journal with retained desktop services. Decoding grants no authority.</summary>
internal static class DesktopHotseatReplayCodec
{
    internal static bool Recognizes(ReadOnlySpan<byte> bytes) => bytes.StartsWith("OC2DHR01"u8) || bytes.StartsWith("OC2DHR02"u8);
    internal static byte[] Environment(DesktopHotseatReplayEnvironment value)
    {
        _ = new ReplayGameStorage(value.StorageRoot, value.Storage);
        var w = new ByteWriter();
        Blob(w, ClassicGameplayResourcesCodec.Encode(value.Resources));
        w.U8(value.PrepareScenarioText ? (byte)1 : (byte)0);
        DesktopNativeReplayCodec.Text(w, value.StorageRoot);
        w.I32(value.Storage.Count);
        foreach (var (name, bytes) in value.Storage.OrderBy(p => p.Key, StringComparer.Ordinal))
        { DesktopNativeReplayCodec.Text(w, name); Blob(w, bytes); }
        w.I32(value.View.Cursor.X);
        w.I32(value.View.Cursor.Y);
        w.U8(value.View.SelectedCity is null ? (byte)0 : (byte)1);
        if (value.View.SelectedCity is { } city)
        { w.U16(city.Slot.Value); w.U32(city.Token.Value); }
        if (value.Timer is { } timer)
        { Blob(w, DesktopReplayTimerCodec.Initial(timer)); }
        byte[] result = w.ToArray();
        if (result.Length > DesktopReplaySegment.MaximumBytes)
        { throw new InvalidDataException("Hotseat replay services exceed their limit"); }
        return result;
    }
    internal static DesktopHotseatReplayEnvironment Environment(ReadOnlySpan<byte> bytes)
    {
        try
        {
            var r = new ByteReader(bytes);
            var resources = ClassicGameplayResourcesCodec.Decode(Blob(ref r, ClassicGameplayResourcesCodec.MaximumBytes));
            bool prepare = Flag(ref r);
            string root = DesktopNativeReplayCodec.Text(ref r);
            if (!Path.IsPathFullyQualified(root))
            { throw new InvalidDataException("Hotseat replay storage identity must be absolute"); }
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            int count = DesktopNativeReplayCodec.Count(ref r, ReplayGameStorage.MaximumFiles);
            for (int i = 0; i < count; ++i)
            {
                string name = DesktopNativeReplayCodec.Text(ref r);
                if (!files.TryAdd(name, Blob(ref r, ReplayGameStorage.MaximumFileBytes)))
                { throw new InvalidDataException("Duplicate hotseat replay storage name"); }
            }
            var cursor = new MapPoint(r.I32(), r.I32());
            CityTarget? city = Flag(ref r) ? new(new(r.U16()), new(r.U32())) : null;
            var timer = r.Remaining.IsEmpty ? null : DesktopReplayTimerCodec.Initial(Blob(ref r, DesktopReplayTimerCodec.MaximumBytes));
            if (!r.Remaining.IsEmpty || city?.Token.Value == 0)
            { throw new InvalidDataException("Invalid hotseat replay view or trailing services"); }
            var result = new DesktopHotseatReplayEnvironment(resources, prepare, root, files, new(cursor, city)) { Timer = timer };
            if (!Environment(result).AsSpan().SequenceEqual(bytes))
            { throw new InvalidDataException("Noncanonical hotseat replay services"); }
            return result;
        }
        catch (DecodeException e) { throw new InvalidDataException("Truncated hotseat replay services", e); }
        catch (ArgumentException e) { throw new InvalidDataException("Invalid hotseat replay services", e); }
    }
    internal static byte[] Encode(HotseatReplayDocument document, byte[] environment, byte[] worldHash, byte[]? timerFrames = null)
    {
        byte[] replay = HotseatReplayCodec.Encode(document);
        if (worldHash.Length != 32 || 80L + replay.Length + environment.Length + (timerFrames is null ? 0 : 4L + timerFrames.Length) > DesktopReplaySegment.MaximumBytes)
        { throw new InvalidDataException("Hotseat desktop replay exceeds its limits"); }
        var w = new ByteWriter();
        w.Append(timerFrames is null ? "OC2DHR01"u8 : "OC2DHR02"u8);
        Blob(w, replay);
        Blob(w, environment);
        if (timerFrames is not null)
        { Blob(w, timerFrames); }
        w.Append(worldHash);
        w.Append(SHA256.HashData(w.ToArray()));
        return w.ToArray();
    }
    internal static (HotseatReplayDocument Document, byte[] Environment, byte[] WorldHash, byte[]? TimerFrames) Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 80 or > DesktopReplaySegment.MaximumBytes || !Recognizes(bytes)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid desktop hotseat replay envelope"); }
        try
        {
            var r = new ByteReader(bytes[8..^32]);
            var document = HotseatReplayCodec.Decode(Blob(ref r, HotseatReplayCodec.MaximumBytes));
            byte[] environment = Blob(ref r, DesktopReplaySegment.MaximumBytes);
            byte[]? timer = bytes.StartsWith("OC2DHR02"u8) ? Blob(ref r, DesktopReplayTimerCodec.MaximumBytes) : null;
            byte[] hash = r.Take(32).ToArray();
            if (!r.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing desktop hotseat replay bytes"); }
            return (document, environment, hash, timer);
        }
        catch (DecodeException e) { throw new InvalidDataException("Truncated desktop hotseat replay", e); }
    }
    private static bool Flag(ref ByteReader r) => r.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid hotseat replay flag") };
    private static byte[] Blob(ref ByteReader r, int limit)
    {
        int count = r.I32();
        if (count < 0 || count > limit)
        { throw new InvalidDataException("Invalid hotseat replay component length"); }
        return r.Take(count).ToArray();
    }
    private static void Blob(ByteWriter w, byte[] bytes) { w.I32(bytes.Length); w.Append(bytes); }
}
