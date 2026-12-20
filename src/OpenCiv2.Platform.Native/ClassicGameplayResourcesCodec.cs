using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;

namespace OpenCiv2.Platform.Native;

/// <summary>OC2GRC01/02/03/04/05/06/07/08/09/10 local classic gameplay resource closure. Version2 retains graphics;
/// version3 retains council movies; version4 also retains wonder movies; version5 retains herald selections and ranges; version6 retains ending movies; version7 retains launch media; version8 retains P03 artwork; version9 retains selected desktop bases; version10 adds the Modern base of a classic import; version11 records skipped local categories. Decode is inert and bounded.</summary>
public static partial class ClassicGameplayResourcesCodec
{
    private const int ModernFlag = 16;
    private const int CategoryMask = (int)(ClassicSaveExclusions.Artwork | ClassicSaveExclusions.Sound | ClassicSaveExclusions.Articles | ClassicSaveExclusions.Rules);
    private const int MaximumModernBaseBytes = 4 * 1024 * 1024;
    public const int MaximumWaves = 128, MaximumWaveBytes = 64 * 1024 * 1024;
    public const int MaximumBytes = 144 * 1024 * 1024 + ClassicAssetArchiveCodec.MaximumBytes + 12 + ClassicCouncilVideos.MaximumBytes + ClassicWonderVideos.MaximumBytes + ClassicHeraldVideos.MaximumBytes + ClassicEndingVideos.MaximumBytes + ClassicLaunchVideos.MaximumBytes + 12;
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
        bool graphics = saved.Graphics.Families.Count != 0;
        bool launches = saved.Bases is not null || saved.Artwork is not null || saved.LaunchVideos.IsCaptured;
        bool endings = saved.EndingVideos.IsCaptured || launches;
        bool heralds = saved.HeraldVideos.IsCaptured || endings;
        bool wonders = saved.WonderVideos.IsCaptured || heralds;
        bool videos = saved.CouncilVideos.IsCaptured || wonders;
        int exclusions = (int)saved.Context.Exclusions;
        if ((exclusions & ~CategoryMask) != 0 || exclusions != 0 && saved.Bases is null)
        { throw new InvalidDataException("Invalid classic save content choices"); }
        if (saved.Context.ModernBase is not null && saved.Bases is null)
        { throw new InvalidDataException("A Modern save import requires captured desktop settings"); }
        output.Append(exclusions != 0 ? "OC2GRC11"u8 : saved.Context.ModernBase is not null ? "OC2GRC10"u8 : saved.Bases is not null ? "OC2GRC09"u8 : saved.Artwork is not null ? "OC2GRC08"u8 : launches ? "OC2GRC07"u8 : endings ? "OC2GRC06"u8 : heralds ? "OC2GRC05"u8 : wonders ? "OC2GRC04"u8 : videos ? "OC2GRC03"u8 : graphics ? "OC2GRC02"u8 : "OC2GRC01"u8);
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
        if (graphics || videos)
        {
            byte[] image = ClassicAssetArchiveCodec.Encode(saved.Graphics);
            output.I32(image.Length);
            output.Append(image);
        }
        if (videos)
        {
            byte[] image = saved.CouncilVideos.Encode();
            output.I32(image.Length);
            output.Append(image);
        }
        if (wonders)
        { byte[] image = saved.WonderVideos.Encode(); output.I32(image.Length); output.Append(image); }
        if (heralds)
        { byte[] image = saved.HeraldVideos.Encode(); output.I32(image.Length); output.Append(image); }
        if (endings)
        { byte[] image = saved.EndingVideos.Encode(); output.I32(image.Length); output.Append(image); }
        if (launches)
        { byte[] image = saved.LaunchVideos.Encode(); output.I32(image.Length); output.Append(image); }
        if (saved.Bases is not null)
        { output.I32(saved.Artwork is null ? 0 : 1); }
        if (saved.Artwork is { } artwork)
        {
            WriteArtwork(output, artwork);
        }
        if (saved.Bases is { } selected)
        { WriteBases(output, selected); }
        if (exclusions != 0)
        { output.I32(exclusions | (saved.Context.ModernBase is not null ? ModernFlag : 0)); }
        if (saved.Context.ModernBase is { } modern)
        {
            byte[] pack = ContentArchiveCodec.Encode(modern);
            if (pack.Length > MaximumModernBaseBytes)
            { throw new InvalidDataException("Modern save base exceeds its size limit"); }
            output.I32(pack.Length);
            output.Append(pack);
        }
        output.Append(SHA256.HashData(output.ToArray()));
        byte[] bytes = output.ToArray();
        if (bytes.Length > MaximumBytes)
        { throw new InvalidDataException("Classic gameplay resource envelope exceeds its limit"); }
        return bytes;
    }
    public static ClassicGameplayResources Decode(ReadOnlySpan<byte> bytes)
    {
        bool modern = bytes.StartsWith("OC2GRC10"u8);
        bool categories = bytes.StartsWith("OC2GRC11"u8);
        bool bases = categories || modern || bytes.StartsWith("OC2GRC09"u8);
        bool artwork = bases || bytes.StartsWith("OC2GRC08"u8);
        bool launches = artwork || bytes.StartsWith("OC2GRC07"u8);
        bool endings = launches || bytes.StartsWith("OC2GRC06"u8);
        bool heralds = endings || bytes.StartsWith("OC2GRC05"u8);
        bool wonders = heralds || bytes.StartsWith("OC2GRC04"u8);
        bool videos = wonders || bytes.StartsWith("OC2GRC03"u8);
        bool graphics = videos || bytes.StartsWith("OC2GRC02"u8);
        if (bytes.Length is < 80 or > MaximumBytes || !graphics && !bytes.StartsWith("OC2GRC01"u8)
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
            var art = ClassicAssetArchive.Empty;
            if (graphics)
            {
                length = input.I32();
                if (length < 0 || length > ClassicAssetArchiveCodec.MaximumBytes)
                { throw new InvalidDataException("Invalid classic gameplay graphics length"); }
                art = ClassicAssetArchiveCodec.Decode(input.Take(length));
                if (!videos && art.Families.Count == 0)
                { throw new InvalidDataException("Empty graphics must use the original resource envelope"); }
            }
            var movies = ClassicCouncilVideos.Empty;
            if (videos)
            {
                length = input.I32();
                if (length < 0 || length > ClassicCouncilVideos.MaximumBytes)
                {
                    throw new InvalidDataException("Invalid council video archive length");
                }

                movies = ClassicCouncilVideos.Decode(input.Take(length));
                if (!movies.IsCaptured && !wonders)
                {
                    throw new InvalidDataException("Uncaptured videos must use an older resource envelope");
                }
            }
            var wonderMovies = ClassicWonderVideos.Empty;
            if (wonders)
            {
                length = input.I32();
                if (length < 0 || length > ClassicWonderVideos.MaximumBytes)
                {
                    throw new InvalidDataException("Invalid wonder movie archive length");
                }

                wonderMovies = ClassicWonderVideos.Decode(input.Take(length));
                if (!wonderMovies.IsCaptured && !heralds)
                {
                    throw new InvalidDataException("Uncaptured wonder movies must use an older envelope");
                }
            }
            var heraldMovies = ClassicHeraldVideos.Empty;
            if (heralds)
            {
                length = input.I32();
                if (length < 0 || length > ClassicHeraldVideos.MaximumBytes)
                {
                    throw new InvalidDataException("Invalid herald movie archive length");
                }

                heraldMovies = ClassicHeraldVideos.Decode(input.Take(length));
                if (!heraldMovies.IsCaptured && !endings)
                {
                    throw new InvalidDataException("Uncaptured heralds must use an older envelope");
                }
            }
            var endingMovies = ClassicEndingVideos.Empty;
            if (endings)
            {
                length = input.I32();
                if (length < 0 || length > ClassicEndingVideos.MaximumBytes)
                { throw new InvalidDataException("Invalid ending movie archive length"); }
                endingMovies = ClassicEndingVideos.Decode(input.Take(length));
                if (!endingMovies.IsCaptured && !launches)
                { throw new InvalidDataException("Uncaptured ending movies must use an older envelope"); }
            }
            var launchMovies = ClassicLaunchVideos.Empty;
            if (launches)
            {
                length = input.I32();
                if (length < 0 || length > ClassicLaunchVideos.MaximumBytes)
                { throw new InvalidDataException("Invalid launch movie length"); }
                launchMovies = ClassicLaunchVideos.Decode(input.Take(length));
                if (!launchMovies.IsCaptured && !artwork)
                { throw new InvalidDataException("Uncaptured launch movies must use an older envelope"); }
            }
            ClassicArtwork? selection = null;
            if (artwork && (!bases || HasArtwork(ref input)))
            {
                selection = ReadArtwork(ref input);
            }
            var chosen = bases ? ReadBases(ref input) : null;
            if (categories)
            {
                int flags = input.I32();
                if ((flags & ~(CategoryMask | ModernFlag)) != 0 || (flags & CategoryMask) == 0)
                { throw new InvalidDataException("Invalid classic save content choices"); }
                context = context with { Exclusions = (ClassicSaveExclusions)(flags & CategoryMask) };
                modern = (flags & ModernFlag) != 0;
            }
            if (modern)
            {
                int size = input.I32();
                if (size is <= 0 or > MaximumModernBaseBytes)
                { throw new InvalidDataException("Invalid Modern save base size"); }
                var archive = ContentArchiveCodec.Decode(input.Take(size));
                ClassicContent.Validate(archive.Load());
                context = context with { ModernBase = archive };
            }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing classic gameplay resource bytes"); }
            return new(working, context, scenario, home, text, new(waves), art, movies, wonderMovies, heraldMovies, endingMovies, launchMovies, selection, chosen);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated classic gameplay resources", error); }
    }
    public static void WriteArtwork(ByteWriter output, ClassicArtwork artwork)
    {
        output.I32(artwork.Sheets.Count);
        foreach (var sheet in artwork.Sheets)
        {
            Text(output, sheet.Source);
            output.I32(sheet.Bytes.Count);
            output.Append(sheet.Bytes.ToArray());
        }
        output.I32(artwork.Rejected.Count);
        foreach (string name in artwork.Rejected)
        { Text(output, name); }
        output.I32(artwork.Pictures.Count);
        foreach (var (id, png) in artwork.Pictures)
        {
            Text(output, id);
            output.I32(png?.Count ?? -1);
            if (png is not null)
            { output.Append(png.ToArray()); }
        }
    }

    public static ClassicArtwork ReadArtwork(ref ByteReader input)
    {
        int size = input.I32();
        if (size is < 0 or > 8)
        { throw new InvalidDataException("Invalid artwork count"); }
        var sheets = new ClassicArtwork.Sheet[size];
        for (int i = 0; i < size; i++)
        {
            string name = Text(ref input);
            int bytesRead = input.I32();
            if (bytesRead is < 1 or > 4194304)
            { throw new InvalidDataException("Invalid sheet size"); }
            sheets[i] = new(name, new(input.Take(bytesRead).ToArray()));
        }
        size = input.I32();
        if (size is < 0 or > 20)
        { throw new InvalidDataException("Invalid artwork failure count"); }
        var rejected = new string[size];
        for (int i = 0; i < size; i++)
        { rejected[i] = Text(ref input); }
        size = input.I32();
        if (size is < 0 or > MapArtSelection.MaxPictures)
        { throw new InvalidDataException("Invalid illustration count"); }
        var pictures = new DesktopPicture[size];
        int remaining = MapArtSelection.MaxPictureBytes;
        for (int i = 0; i < size; i++)
        {
            string id = Text(ref input);
            int length = input.I32();
            if (length is < -1 or 0 or > 4194304 || length > remaining)
            { throw new InvalidDataException("Invalid illustration size"); }
            remaining -= Math.Max(0, length);
            pictures[i] = new(id, length < 0 ? null : new(input.Take(length).ToArray()));
        }
        return ClassicArtwork.Restore(sheets, rejected, new(pictures));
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
