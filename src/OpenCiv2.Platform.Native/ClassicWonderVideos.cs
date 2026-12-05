using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;

namespace OpenCiv2.Platform.Native;

public sealed record ClassicWonderMovie(string Path, OwnedList<byte>? Bytes, OwnedList<byte>? Soundtrack = null);

/// <summary>P10 selected wonder movies. Missing, present-empty and legacy uncaptured
/// inputs remain distinct; restoration never authorizes filesystem lookups.</summary>
public sealed class ClassicWonderVideos
{
    public const int Count = 28, MaximumPayloadBytes = 128 * 1024 * 1024;
    public const int MaximumBytes = MaximumPayloadBytes + Count * (32768 * 2 + 12) + 44;
    public static ClassicWonderVideos Empty { get; } = new([]);
    public OwnedList<ClassicWonderMovie> Movies { get; }
    public bool IsCaptured => Movies.Count == Count;
    public ClassicWonderVideos(IEnumerable<ClassicWonderMovie> movies)
    {
        Movies = new(movies);
        if (Movies.Count is not (0 or Count))
        {
            throw new InvalidDataException("Wonder capture requires all 28 selections");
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

            total += (long)(movie.Bytes?.Count ?? 0) + (movie.Soundtrack?.Count ?? 0);
        }
        if (total > MaximumPayloadBytes)
        {
            throw new InvalidDataException("Wonder movies exceed their capture budget");
        }
    }
    public ClassicWonderMovie? Read(int wonder)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(wonder);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(wonder, Count);
        return IsCaptured ? Movies[wonder] : null;
    }
    internal static string Path(string directory, int wonder) => directory.TrimEnd('/', '\\')
        + "\\VIDEO\\WONDER" + wonder.ToString("D2", System.Globalization.CultureInfo.InvariantCulture) + ".AVI";
    public static ClassicWonderVideos WithoutFiles(string home) => new(Enumerable.Range(0, Count).Select(i => new ClassicWonderMovie(Path(home, i), null)));
    internal static ClassicWonderVideos Capture(ClassicStorage storage, string scenario, string home)
    {
        List<ClassicWonderMovie> movies = [];
        long total = 0;
        for (int wonder = 0; wonder < Count; ++wonder)
        {
            ClassicWonderMovie selected = new(Path(home, wonder), null);
            foreach (string directory in new[] { scenario, home }.Distinct(StringComparer.Ordinal))
            {
                string path = Path(directory, wonder);
                using var input = storage.OpenReadStream(storage.Working, path, out _);
                if (input is null)
                {
                    continue;
                }

                if (input.Length > MaximumPayloadBytes - total)
                {
                    throw new InvalidDataException("Wonder movies exceed their capture budget");
                }

                byte[] bytes = new byte[checked((int)input.Length)];
                input.ReadExactly(bytes);
                if (input.ReadByte() != -1)
                {
                    throw new IOException("Wonder movie changed during capture");
                }

                selected = new(path, new(bytes));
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
        output.Append("OC2WVD01"u8);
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
    public static ClassicWonderVideos Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 44 or > MaximumBytes || !bytes.StartsWith("OC2WVD01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        {
            throw new InvalidDataException("Invalid wonder movie archive");
        }

        try
        {
            var input = new ByteReader(bytes[8..^32]);
            int count = input.I32();
            if (count is not (0 or Count))
            {
                throw new InvalidDataException("Invalid wonder movie count");
            }

            List<ClassicWonderMovie> movies = [];
            int total = 0;
            for (int i = 0; i < count; ++i)
            {
                int length = input.I32();
                if (length is < 0 or > 32768)
                {
                    throw new InvalidDataException("Invalid wonder movie path");
                }

                char[] path = new char[length];
                for (int c = 0; c < length; ++c)
                {
                    path[c] = (char)input.U16();
                }

                var movie = Blob(ref input, ref total);
                var sound = Blob(ref input, ref total);
                movies.Add(new(new(path), movie, sound));
            }
            if (!input.Remaining.IsEmpty)
            {
                throw new InvalidDataException("Trailing wonder movie bytes");
            }

            return new(movies);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated wonder movie archive", error); }
    }
    private static OwnedList<byte>? Blob(ref ByteReader input, ref int total)
    {
        int length = input.I32();
        if (length < -1 || length > MaximumPayloadBytes - total)
        {
            throw new InvalidDataException("Invalid wonder movie length");
        }

        if (length == -1)
        {
            return null;
        }

        total += length;
        return new(input.Take(length).ToArray());
    }
}
