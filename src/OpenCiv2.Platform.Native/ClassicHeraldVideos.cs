using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;

namespace OpenCiv2.Platform.Native;

public sealed record ClassicHeraldMovie(string Path, OwnedList<byte>? Bytes, OwnedList<byte>? Soundtrack, OwnedList<VideoFrameRange> Segments);

/// <summary>P10 selected herald movies. Missing, present-empty and legacy uncaptured
/// inputs remain distinct; restoration never authorizes filesystem lookups.</summary>
public sealed class ClassicHeraldVideos
{
    public const int Count = 21, MaximumPayloadBytes = 128 * 1024 * 1024;
    public const int MaximumBytes = MaximumPayloadBytes + Count * (32768 * 2 + 52) + 44;
    public static ClassicHeraldVideos Empty { get; } = new([]);
    public OwnedList<ClassicHeraldMovie> Movies { get; }
    public bool IsCaptured => Movies.Count == Count;
    public ClassicHeraldVideos(IEnumerable<ClassicHeraldMovie> movies)
    {
        Movies = new(movies);
        if (Movies.Count is not (0 or Count))
        {
            throw new InvalidDataException("Herald capture requires all 21 selections");
        }

        long total = 0;
        foreach (var movie in Movies)
        {
            ArgumentNullException.ThrowIfNull(movie);
            ClassicTextSnapshotCodec.Path(movie.Path);
            if (movie.Bytes is null && movie.Soundtrack is not null)
            {
                throw new InvalidDataException("A soundtrack requires a movie");
            }

            if (movie.Segments.Count != 5 || movie.Segments.Any(r => r.First < 0 || r.Last < r.First))
            { throw new InvalidDataException("A herald requires five valid authored frame ranges"); }
            total += (long)(movie.Bytes?.Count ?? 0) + (movie.Soundtrack?.Count ?? 0);
        }
        if (total > MaximumPayloadBytes)
        {
            throw new InvalidDataException("Herald movies exceed their capture budget");
        }
    }
    public ClassicHeraldMovie? Read(int herald)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(herald);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(herald, Count);
        return IsCaptured ? Movies[herald] : null;
    }
    // P10 Appendix D §15: external AVI identities and inclusive authored ranges.
    private static readonly string[] Codes = ["ROM", "BAB", "GER", "EGY", "AME", "GRE", "IND", "RUS", "ZUL", "FRE", "AZT", "CHI", "ENG", "MON", "CEL", "JAP", "VIK", "SPA", "PER", "CAR", "SIO"];
    internal static string Path(string directory, int herald) => directory.TrimEnd('/', '\\') + "\\KINGS\\HRLD" + Codes[herald] + ".AVI";
    public static OwnedList<VideoFrameRange> OriginalSegments(int tribe)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tribe);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(tribe, Count);
        return tribe switch
        {
            3 => new([new(0, 29), new(30, 69), new(70, 99), new(100, 129), new(130, 154)]),
            5 => new([new(0, 29), new(30, 69), new(70, 94), new(95, 124), new(125, 149)]),
            8 or 14 => new([new(0, 39), new(40, 59), new(60, 89), new(90, 119), new(120, 149)]),
            16 => new([new(0, 29), new(30, 43), new(44, 66), new(67, 85), new(86, 104)]),
            18 => new([new(0, 29), new(30, 69), new(70, 94), new(95, 124), new(120, 149)]),
            _ => new([new(0, 29), new(30, 59), new(60, 89), new(90, 119), new(120, 149)])
        };
    }
    public static ClassicHeraldVideos WithoutFiles(string home) => new(Enumerable.Range(0, Count).Select(i => new ClassicHeraldMovie(Path(home, i), null, null, OriginalSegments(i))));
    internal static ClassicHeraldVideos Capture(ClassicStorage storage, string scenario, string home)
    {
        List<ClassicHeraldMovie> movies = [];
        long total = 0;
        for (int herald = 0; herald < Count; ++herald)
        {
            ClassicHeraldMovie selected = new(Path(home, herald), null, null, OriginalSegments(herald));
            foreach (string directory in new[] { scenario, home }.Distinct(StringComparer.Ordinal))
            {
                string path = Path(directory, herald);
                using var input = storage.OpenReadStream(storage.Working, path, out _);
                if (input is null)
                {
                    continue;
                }

                if (input.Length > MaximumPayloadBytes - total)
                {
                    throw new InvalidDataException("Herald movies exceed their capture budget");
                }

                byte[] bytes = new byte[checked((int)input.Length)];
                input.ReadExactly(bytes);
                if (input.ReadByte() != -1)
                {
                    throw new IOException("Herald movie changed during capture");
                }

                selected = new(path, new(bytes), null, OriginalSegments(herald));
                total += bytes.Length;
                break;
            }
            movies.Add(selected);
        }
        return new(movies);
    }
    public byte[] Encode()
    {
        var output = new ByteWriter();
        output.Append("OC2HVD01"u8);
        output.I32(Movies.Count);
        foreach (var movie in Movies)
        {
            output.I32(movie.Path.Length);
            foreach (char c in movie.Path)
            {
                output.U16(c);
            }

            Blob(movie.Bytes);
            Blob(movie.Soundtrack);
            foreach (var range in movie.Segments)
            { output.I32(range.First); output.I32(range.Last); }
        }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
        void Blob(OwnedList<byte>? bytes)
        {
            output.I32(bytes?.Count ?? -1);
            if (bytes is not null)
            {
                output.Append(bytes.ToArray());
            }
        }
    }
    public static ClassicHeraldVideos Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 44 or > MaximumBytes || !bytes.StartsWith("OC2HVD01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        {
            throw new InvalidDataException("Invalid herald movie archive");
        }

        try
        {
            var input = new ByteReader(bytes[8..^32]);
            int count = input.I32();
            if (count is not (0 or Count))
            {
                throw new InvalidDataException("Invalid herald movie count");
            }

            List<ClassicHeraldMovie> movies = [];
            int total = 0;
            for (int i = 0; i < count; ++i)
            {
                int length = input.I32();
                if (length is < 0 or > 32768)
                {
                    throw new InvalidDataException("Invalid herald movie path");
                }

                char[] path = new char[length];
                for (int c = 0; c < length; ++c)
                {
                    path[c] = (char)input.U16();
                }

                var movie = Blob(ref input, ref total);
                var sound = Blob(ref input, ref total);
                var ranges = new VideoFrameRange[5];
                for (int r = 0; r < ranges.Length; ++r)
                {
                    ranges[r] = new(input.I32(), input.I32());
                }

                movies.Add(new(new(path), movie, sound, new(ranges)));
            }
            if (!input.Remaining.IsEmpty)
            {
                throw new InvalidDataException("Trailing herald movie bytes");
            }

            return new(movies);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated herald movie archive", error); }
    }
    private static OwnedList<byte>? Blob(ref ByteReader input, ref int total)
    {
        int length = input.I32();
        if (length < -1 || length > MaximumPayloadBytes - total)
        {
            throw new InvalidDataException("Invalid herald movie length");
        }

        if (length == -1)
        {
            return null;
        }

        total += length;
        return new(input.Take(length).ToArray());
    }
}
