using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;

namespace OpenCiv2.Platform.Native;

public sealed record ClassicEndingMovie(string Path, OwnedList<byte>? Bytes, OwnedList<byte>? Soundtrack = null);

/// <summary>P10 selected ending movies. Missing, present-empty and legacy uncaptured
/// inputs remain distinct; restoration never authorizes filesystem lookups.</summary>
public sealed class ClassicEndingVideos
{
    public const int Count = 2, MaximumPayloadBytes = 128 * 1024 * 1024;
    public const int MaximumBytes = MaximumPayloadBytes + Count * (32768 * 2 + 12) + 44;
    public static ClassicEndingVideos Empty { get; } = new([]);
    public OwnedList<ClassicEndingMovie> Movies { get; }
    public bool IsCaptured => Movies.Count == Count;
    public ClassicEndingVideos(IEnumerable<ClassicEndingMovie> movies)
    {
        Movies = new(movies);
        if (Movies.Count is not (0 or Count))
        {
            throw new InvalidDataException("Ending capture requires both selections");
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
            throw new InvalidDataException("Ending movies exceed their capture budget");
        }
    }
    public ClassicEndingMovie? Read(EndingKind kind) => kind switch
    {
        EndingKind.Defeat => IsCaptured ? Movies[0] : null,
        EndingKind.Arrival => IsCaptured ? Movies[1] : null,
        EndingKind.CompetingArrival or EndingKind.Conquest => null,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
    internal static string Path(string home, int ending) => home.TrimEnd('/', '\\')
        + (ending == 0 ? "\\LOSER.AVI" : "\\VIDEO\\WINWIN.AVI");
    public static ClassicEndingVideos WithoutFiles(string home) => new(Enumerable.Range(0, Count).Select(i => new ClassicEndingMovie(Path(home, i), null)));
    internal static ClassicEndingVideos Capture(ClassicStorage storage, string home)
    {
        List<ClassicEndingMovie> movies = [];
        long total = 0;
        for (int ending = 0; ending < Count; ++ending)
        {
            string path = Path(home, ending);
            using var input = storage.OpenReadStream(storage.Working, path, out _);
            if (input is null)
            { movies.Add(new(path, null)); continue; }
            if (input.Length > MaximumPayloadBytes - total)
            { throw new InvalidDataException("Ending movies exceed their capture budget"); }
            byte[] bytes = new byte[checked((int)input.Length)];
            input.ReadExactly(bytes);
            if (input.ReadByte() != -1)
            { throw new IOException("Ending movie changed during capture"); }
            total += bytes.Length;
            movies.Add(new(path, new(bytes)));
        }
        return new(movies);
    }
    public byte[] Encode()
    {
        var output = new ByteWriter();
        output.Append("OC2EVD01"u8);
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
    public static ClassicEndingVideos Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 44 or > MaximumBytes || !bytes.StartsWith("OC2EVD01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        {
            throw new InvalidDataException("Invalid ending movie archive");
        }

        try
        {
            var input = new ByteReader(bytes[8..^32]);
            int count = input.I32();
            if (count is not (0 or Count))
            {
                throw new InvalidDataException("Invalid ending movie count");
            }

            List<ClassicEndingMovie> movies = [];
            int total = 0;
            for (int i = 0; i < count; ++i)
            {
                int length = input.I32();
                if (length is < 0 or > 32768)
                {
                    throw new InvalidDataException("Invalid ending movie path");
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
                throw new InvalidDataException("Trailing ending movie bytes");
            }

            return new(movies);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated ending movie archive", error); }
    }
    private static OwnedList<byte>? Blob(ref ByteReader input, ref int total)
    {
        int length = input.I32();
        if (length < -1 || length > MaximumPayloadBytes - total)
        {
            throw new InvalidDataException("Invalid ending movie length");
        }

        if (length == -1)
        {
            return null;
        }

        total += length;
        return new(input.Take(length).ToArray());
    }
}
