using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;

internal sealed record DesktopOrdinaryMedia(ClassicGameplayResources Resources, DesktopSoundPublication[] Publications);

/// <summary>Ordinary replay's complete initial text context, first wave inputs, and ordered
/// native alias observations. The enclosing capsule binds these inert bytes by SHA-256.</summary>
internal static class DesktopOrdinaryMediaCodec
{
    internal const int MaximumBytes = 64 * 1024 * 1024 + ClassicCouncilVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicWonderVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicHeraldVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicEndingVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicLaunchVideos.MaximumBytes + 20;
    internal static byte[] Encode(DesktopOrdinaryMedia media)
    {
        long cost = DesktopSoundPublicationCodec.Validate(media.Publications, media.Resources.Waves.Select(w => w.Path));
        byte[] resources = ClassicGameplayResourcesCodec.Encode(media.Resources);
        if (16L + resources.Length + cost > MaximumBytes)
        { throw new InvalidDataException("Ordinary replay media exceeds its limit"); }
        var w = new ByteWriter();
        w.Append("OC2OMD01"u8);
        w.I32(resources.Length);
        w.Append(resources);
        DesktopSoundPublicationCodec.Write(w, media.Publications);
        return w.ToArray();
    }
    internal static DesktopOrdinaryMedia Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 16 or > MaximumBytes || !bytes.StartsWith("OC2OMD01"u8))
        { throw new InvalidDataException("Invalid ordinary replay media"); }
        try
        {
            var r = new ByteReader(bytes[8..]);
            int length = r.I32();
            if (length < 0 || length > MaximumBytes)
            { throw new InvalidDataException("Invalid ordinary media resource length"); }
            var resources = ClassicGameplayResourcesCodec.Decode(r.Take(length));
            var publications = DesktopSoundPublicationCodec.Read(ref r);
            if (!r.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing ordinary replay media"); }
            _ = DesktopSoundPublicationCodec.Validate(publications, resources.Waves.Select(w => w.Path));
            return new(resources, publications);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated ordinary replay media", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid ordinary replay media", error); }
    }
}

internal static class DesktopSoundPublicationCodec
{
    internal static long Validate(DesktopSoundPublication[] publications, IEnumerable<string> wavePaths)
    {
        if (publications.Length > SinglePlayerReplayCodec.MaximumFrames)
        { throw new InvalidDataException("Too many sound publications"); }
        var known = wavePaths.ToHashSet(StringComparer.Ordinal);
        long cost = 0;
        foreach (var p in publications)
        {
            if (p.Paths.Count is < 1 or > 128 || !p.Paths.Contains(p.Destination)
                || !p.Paths.SequenceEqual(p.Paths.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
                || p.Paths.Any(path => !known.Contains(path)))
            { throw new InvalidDataException("Invalid sound publication paths"); }
            cost += 8L + 2L * p.Destination.Length + p.Paths.Sum(path => 4L + 2L * path.Length);
        }
        return cost;
    }
    internal static void Write(ByteWriter w, DesktopSoundPublication[] publications)
    {
        w.I32(publications.Length);
        foreach (var p in publications)
        {
            DesktopNativeReplayCodec.Text(w, p.Destination);
            w.I32(p.Paths.Count);
            foreach (string path in p.Paths)
            { DesktopNativeReplayCodec.Text(w, path); }
        }
    }
    internal static DesktopSoundPublication[] Read(ref ByteReader r)
    {
        var result = new DesktopSoundPublication[DesktopNativeReplayCodec.Count(ref r, SinglePlayerReplayCodec.MaximumFrames)];
        for (int i = 0; i < result.Length; ++i)
        {
            string destination = DesktopNativeReplayCodec.Text(ref r);
            var paths = new string[DesktopNativeReplayCodec.Count(ref r, 128, 4)];
            for (int j = 0; j < paths.Length; ++j)
            { paths[j] = DesktopNativeReplayCodec.Text(ref r); }
            result[i] = new(destination, new(paths));
        }
        return result;
    }
}
