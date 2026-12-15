using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopNativeReplayCodec
{
    internal const int MaximumEnvironmentBytes = 64 * 1024 * 1024 + ClassicCouncilVideos.MaximumBytes + ClassicWonderVideos.MaximumBytes + ClassicHeraldVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicEndingVideos.MaximumBytes + OpenCiv2.Platform.Native.ClassicLaunchVideos.MaximumBytes + 20;
    internal static bool Recognizes(ReadOnlySpan<byte> bytes) => bytes.StartsWith("OC2DNR01"u8);
    internal static byte[] Encode(NativeScenarioReplayDocument document, byte[] environment, byte[] finalWorld)
    {
        _ = DecodeEnvironment(environment);
        byte[] replay = NativeScenarioReplayCodec.Encode(document);
        if (finalWorld.Length != 32 || 80L + replay.Length + environment.Length > DesktopReplaySegment.MaximumBytes)
        { throw new InvalidDataException("Native desktop replay exceeds its limits"); }
        var w = new ByteWriter();
        w.Append("OC2DNR01"u8);
        w.I32(replay.Length);
        w.Append(replay);
        w.I32(environment.Length);
        w.Append(environment);
        w.Append(finalWorld);
        w.Append(SHA256.HashData(w.ToArray()));
        return w.ToArray();
    }
    internal static (NativeScenarioReplayDocument Document, byte[] Environment, byte[] WorldHash) Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 80 or > DesktopReplaySegment.MaximumBytes || !Recognizes(bytes)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid native desktop replay envelope"); }
        try
        {
            var r = new ByteReader(bytes[8..^32]);
            byte[] replay = Blob(ref r, NativeScenarioReplayCodec.MaximumBytes);
            byte[] environment = Blob(ref r, MaximumEnvironmentBytes);
            byte[] hash = r.Take(32).ToArray();
            if (!r.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native desktop replay bytes"); }
            return (NativeScenarioReplayCodec.Decode(replay), environment, hash);
        }
        catch (DecodeException e) { throw new InvalidDataException("Truncated native desktop replay", e); }
    }
    internal static byte[] EncodeEnvironment(DesktopNativeEnvironment environment)
    {
        if (!Path.IsPathFullyQualified(environment.StorageRoot))
        { throw new InvalidDataException("Replay storage identity must be absolute"); }
        if (environment.Text.Length > MaximumEnvironmentBytes || environment.Storage.Count > ReplayGameStorage.MaximumFiles || environment.Waves.Length > 128)
        { throw new InvalidDataException("Native replay environment exceeds its limits"); }
        long size = environment.Text.Length + environment.Storage.Sum(p => (long)p.Value.Length)
            + environment.Waves.Sum(w => (long)(w.Bytes?.Length ?? 0));
        byte[]? graphics = environment.Graphics.Families.Count == 0 ? null : ClassicAssetArchiveCodec.Encode(environment.Graphics);
        byte[]? launches = environment.Bases is not null || environment.Artwork is not null || environment.LaunchVideos.IsCaptured ? environment.LaunchVideos.Encode() : null;
        byte[]? endings = environment.EndingVideos.IsCaptured || launches is not null ? environment.EndingVideos.Encode() : null;
        byte[]? heralds = environment.HeraldVideos.IsCaptured || endings is not null ? environment.HeraldVideos.Encode() : null;
        byte[]? wonders = environment.WonderVideos.IsCaptured || heralds is not null ? environment.WonderVideos.Encode() : null;
        byte[]? videos = environment.CouncilVideos.IsCaptured || wonders is not null ? environment.CouncilVideos.Encode() : null;
        size += (graphics?.Length ?? 0) + (videos?.Length ?? 0) + (wonders?.Length ?? 0) + (heralds?.Length ?? 0) + (endings?.Length ?? 0) + (launches?.Length ?? 0);
        size += DesktopSoundPublicationCodec.Validate(environment.SoundPublications,
            environment.Waves.Where(w => w.Working == environment.Working).Select(w => w.Path));
        if (size > MaximumEnvironmentBytes)
        { throw new InvalidDataException("Native replay input byte limit exceeded"); }
        _ = ClassicTextSnapshotCodec.Decode(environment.Text);
        var w = new ByteWriter();
        w.Append(environment.Bases is not null ? "OC2ENV10"u8 : environment.Artwork is not null ? "OC2ENV09"u8 : launches is not null ? "OC2ENV08"u8 : endings is not null ? "OC2ENV07"u8 : heralds is not null ? "OC2ENV06"u8 : wonders is not null ? "OC2ENV05"u8 : videos is not null ? "OC2ENV04"u8 : graphics is not null ? "OC2ENV03"u8 : environment.SoundPublications.Length == 0 ? "OC2ENV01"u8 : "OC2ENV02"u8);
        Text(w, environment.Home);
        Text(w, environment.Working);
        Text(w, environment.StorageRoot);
        WriteBlob(w, environment.Text);
        w.I32(environment.Storage.Count);
        foreach (var (name, bytes) in environment.Storage.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            ReplayGameStorage.Leaf(name);
            if (bytes.Length > ReplayGameStorage.MaximumFileBytes)
            { throw new InvalidDataException("Replay storage file exceeds its limit"); }
            Text(w, name);
            WriteBlob(w, bytes);
        }
        w.I32(environment.Waves.Length);
        var seen = new HashSet<(string, string)>();
        foreach (var wave in environment.Waves.OrderBy(w => w.Working, StringComparer.Ordinal).ThenBy(w => w.Path, StringComparer.Ordinal))
        {
            if (!seen.Add((wave.Working, wave.Path)) || wave.Bytes?.Length > DesktopReplayWaves.MaximumBytes)
            { throw new InvalidDataException("Duplicate or oversized replay wave"); }
            Text(w, wave.Working);
            Text(w, wave.Path);
            w.I32(wave.Bytes?.Length ?? -1);
            if (wave.Bytes is { } bytes)
            { w.Append(bytes); }
        }
        w.I32(environment.View.Cursor.X);
        w.I32(environment.View.Cursor.Y);
        w.U8(environment.View.SelectedCity is null ? (byte)0 : (byte)1);
        if (environment.View.SelectedCity is { } city)
        {
            if (city.Token.Value == 0)
            { throw new InvalidDataException("Invalid replay selected city"); }
            w.U16(city.Slot.Value);
            w.U32(city.Token.Value);
        }
        if (environment.SoundPublications.Length != 0 || graphics is not null || videos is not null)
        { DesktopSoundPublicationCodec.Write(w, environment.SoundPublications); }
        if (graphics is not null || videos is not null)
        { WriteBlob(w, graphics ?? ClassicAssetArchiveCodec.Encode(ClassicAssetArchive.Empty)); }
        if (videos is not null)
        { WriteBlob(w, videos); }
        if (wonders is not null)
        { WriteBlob(w, wonders); }
        if (heralds is not null)
        { WriteBlob(w, heralds); }
        if (endings is not null)
        { WriteBlob(w, endings); }
        if (launches is not null)
        { WriteBlob(w, launches); }
        if (environment.Bases is not null)
        { w.I32(environment.Artwork is null ? 0 : 1); }
        if (environment.Artwork is { } art)
        { ClassicGameplayResourcesCodec.WriteArtwork(w, art); }
        if (environment.Bases is { } selected)
        { ClassicGameplayResourcesCodec.WriteBases(w, selected); }
        byte[] result = w.ToArray();
        if (result.Length > MaximumEnvironmentBytes)
        { throw new InvalidDataException("Native replay environment byte limit exceeded"); }
        return result;
    }
    internal static DesktopNativeEnvironment DecodeEnvironment(ReadOnlySpan<byte> bytes)
    {
        bool bases = bytes.StartsWith("OC2ENV10"u8);
        bool artwork = bases || bytes.StartsWith("OC2ENV09"u8);
        bool launches = artwork || bytes.StartsWith("OC2ENV08"u8);
        bool endings = launches || bytes.StartsWith("OC2ENV07"u8);
        bool heralds = endings || bytes.StartsWith("OC2ENV06"u8);
        bool wonders = heralds || bytes.StartsWith("OC2ENV05"u8);
        bool videos = wonders || bytes.StartsWith("OC2ENV04"u8);
        bool graphics = videos || bytes.StartsWith("OC2ENV03"u8);
        bool sounds = graphics || bytes.StartsWith("OC2ENV02"u8);
        if (bytes.Length is < 8 or > MaximumEnvironmentBytes || !sounds && !bytes.StartsWith("OC2ENV01"u8))
        { throw new InvalidDataException("Invalid native replay environment"); }
        try
        {
            var r = new ByteReader(bytes[8..]);
            string home = Text(ref r), working = Text(ref r), root = Text(ref r);
            byte[] text = Blob(ref r, ClassicTextSnapshotCodec.MaximumBytes);
            int count = Count(ref r, ReplayGameStorage.MaximumFiles);
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            for (int i = 0; i < count; ++i)
            {
                string name = Text(ref r);
                if (!files.TryAdd(name, Blob(ref r, ReplayGameStorage.MaximumFileBytes)))
                { throw new InvalidDataException("Duplicate replay storage name"); }
            }
            var waves = new DesktopReplayWave[Count(ref r, 128)];
            for (int i = 0; i < waves.Length; ++i)
            {
                string directory = Text(ref r), path = Text(ref r);
                int length = r.I32();
                if (length is < -1 or > DesktopReplayWaves.MaximumBytes)
                { throw new InvalidDataException("Invalid replay wave length"); }
                waves[i] = new(directory, path, length == -1 ? null : r.Take(length).ToArray());
            }
            var cursor = new MapPoint(r.I32(), r.I32());
            byte present = r.U8();
            if (present > 1)
            { throw new InvalidDataException("Invalid replay view flag"); }
            CityTarget? city = present == 0 ? null : new(new(r.U16()), new(r.U32()));
            var publications = sounds ? DesktopSoundPublicationCodec.Read(ref r) : [];
            var art = graphics ? ClassicAssetArchiveCodec.Decode(Blob(ref r, ClassicAssetArchiveCodec.MaximumBytes)) : ClassicAssetArchive.Empty;
            var movies = videos ? ClassicCouncilVideos.Decode(Blob(ref r, ClassicCouncilVideos.MaximumBytes)) : ClassicCouncilVideos.Empty;
            var wonderMovies = wonders ? ClassicWonderVideos.Decode(Blob(ref r, ClassicWonderVideos.MaximumBytes)) : ClassicWonderVideos.Empty;
            var heraldMovies = heralds ? ClassicHeraldVideos.Decode(Blob(ref r, ClassicHeraldVideos.MaximumBytes)) : ClassicHeraldVideos.Empty;
            var endingMovies = endings ? ClassicEndingVideos.Decode(Blob(ref r, ClassicEndingVideos.MaximumBytes)) : ClassicEndingVideos.Empty;
            var launchMovies = launches ? ClassicLaunchVideos.Decode(Blob(ref r, ClassicLaunchVideos.MaximumBytes)) : ClassicLaunchVideos.Empty;
            var pictures = artwork && (!bases || ClassicGameplayResourcesCodec.HasArtwork(ref r)) ? ClassicGameplayResourcesCodec.ReadArtwork(ref r) : null;
            var chosen = bases ? ClassicGameplayResourcesCodec.ReadBases(ref r) : null;
            if (!r.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing replay environment bytes"); }
            var environment = new DesktopNativeEnvironment(home, working, root, text, files, waves, new(cursor, city))
            { SoundPublications = publications, Graphics = art, CouncilVideos = movies, WonderVideos = wonderMovies, HeraldVideos = heraldMovies, EndingVideos = endingMovies, LaunchVideos = launchMovies, Artwork = pictures, Bases = chosen };
            if (!EncodeEnvironment(environment).AsSpan().SequenceEqual(bytes))
            { throw new InvalidDataException("Noncanonical replay environment"); }
            return environment;
        }
        catch (DecodeException e) { throw new InvalidDataException("Truncated replay environment", e); }
        catch (ArgumentException e) { throw new InvalidDataException("Invalid replay environment", e); }
    }
    internal static int Count(ref ByteReader r, int maximum, int minimumBytes = 8)
    {
        int count = r.I32();
        if (count < 0 || count > maximum || count > r.Remaining.Length / minimumBytes)
        { throw new InvalidDataException("Invalid replay resource count"); }
        return count;
    }
    private static byte[] Blob(ref ByteReader r, int maximum)
    {
        int count = r.I32();
        if (count < 0 || count > maximum)
        { throw new InvalidDataException("Invalid replay resource length"); }
        return r.Take(count).ToArray();
    }
    private static void WriteBlob(ByteWriter w, byte[] bytes) { w.I32(bytes.Length); w.Append(bytes); }
    internal static void Text(ByteWriter w, string text)
    {
        if (text is null || text.Length > 32768 || text.Contains('\0'))
        { throw new InvalidDataException("Invalid replay resource name"); }
        w.I32(text.Length);
        foreach (char c in text)
        { w.U16(c); }
    }
    internal static string Text(ref ByteReader r)
    {
        int length = r.I32();
        if (length is < 0 or > 32768 || length > r.Remaining.Length / 2)
        { throw new InvalidDataException("Invalid replay name length"); }
        var chars = new char[length];
        for (int i = 0; i < length; ++i)
        { chars[i] = (char)r.U16(); }
        return new(chars);
    }
}
