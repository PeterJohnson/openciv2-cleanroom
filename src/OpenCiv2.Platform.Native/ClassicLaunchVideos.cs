using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;

namespace OpenCiv2.Platform.Native;

public sealed record ClassicLaunchMovie(string Path, OwnedList<byte>? Bytes, OwnedList<byte>? Soundtrack = null);

/// <summary>P10 selected launch movies. Missing, present-empty and legacy uncaptured
/// inputs remain distinct; restoration never authorizes filesystem lookups.</summary>
public sealed class ClassicLaunchVideos
{
    public const int Count = 1, MaximumPayloadBytes = 64 * 1024 * 1024;
    public const int MaximumBytes = MaximumPayloadBytes + Count * (32768 * 2 + 12) + 44;
    public static ClassicLaunchVideos Empty { get; } = new([]);
    public OwnedList<ClassicLaunchMovie> Movies { get; }
    public bool IsCaptured => Movies.Count == Count;
    public ClassicLaunchVideos(IEnumerable<ClassicLaunchMovie> movies)
    {
        Movies = new(movies);
        if (Movies.Count is not (0 or Count))
        {
            throw new InvalidDataException("Launch capture requires one selection");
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
            throw new InvalidDataException("Launch movies exceed their capture budget");
        }
    }
    public ClassicLaunchMovie? Movie => IsCaptured ? Movies[0] : null;
    internal static string Path(string home) => home.TrimEnd('/', '\\') + "\\VIDEO\\LAUNCH.AVI";
    public static ClassicLaunchVideos WithoutFiles(string home) => new(Enumerable.Range(0, Count).Select(i => new ClassicLaunchMovie(Path(home), null)));
    internal static ClassicLaunchVideos Capture(ClassicStorage storage, string home)
    {
        List<ClassicLaunchMovie> movies = [];
        long total = 0;
        for (int launch = 0; launch < Count; ++launch)
        {
            string path = Path(home);
            using var input = storage.OpenReadStream(storage.Working, path, out _);
            if (input is null)
            { movies.Add(new(path, null)); continue; }
            if (input.Length > MaximumPayloadBytes - total)
            { throw new InvalidDataException("Launch movies exceed their capture budget"); }
            byte[] bytes = new byte[checked((int)input.Length)];
            input.ReadExactly(bytes);
            if (input.ReadByte() != -1)
            { throw new IOException("Launch movie changed during capture"); }
            total += bytes.Length;
            movies.Add(new(path, new(bytes)));
        }
        return new(movies);
    }
    public byte[] Encode()
    {
        var output = new ByteWriter();
        output.Append("OC2LVD01"u8);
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
    public static ClassicLaunchVideos Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 44 or > MaximumBytes || !bytes.StartsWith("OC2LVD01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        {
            throw new InvalidDataException("Invalid launch movie archive");
        }

        try
        {
            var input = new ByteReader(bytes[8..^32]);
            int count = input.I32();
            if (count is not (0 or Count))
            {
                throw new InvalidDataException("Invalid launch movie count");
            }

            List<ClassicLaunchMovie> movies = [];
            int total = 0;
            for (int i = 0; i < count; ++i)
            {
                int length = input.I32();
                if (length is < 0 or > 32768)
                {
                    throw new InvalidDataException("Invalid launch movie path");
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
                throw new InvalidDataException("Trailing launch movie bytes");
            }

            return new(movies);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated launch movie archive", error); }
    }
    private static OwnedList<byte>? Blob(ref ByteReader input, ref int total)
    {
        int length = input.I32();
        if (length < -1 || length > MaximumPayloadBytes - total)
        {
            throw new InvalidDataException("Invalid launch movie length");
        }

        if (length == -1)
        {
            return null;
        }

        total += length;
        return new(input.Take(length).ToArray());
    }
}
