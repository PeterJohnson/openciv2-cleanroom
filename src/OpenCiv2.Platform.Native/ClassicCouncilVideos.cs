using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;

namespace OpenCiv2.Platform.Native;

public sealed record ClassicCouncilMovie(string Path, OwnedList<byte>? Bytes);

/// <summary>P09 era movies captured through user-selected scenario/install VIDEO
/// locations. An empty archive is legacy uncaptured input; three entries retain
/// the selected bytes or observed absence. Reading never accesses the filesystem.</summary>
public sealed class ClassicCouncilVideos
{
    public const int MaximumPayloadBytes = 128 * 1024 * 1024;
    public const int MaximumBytes = MaximumPayloadBytes + 3 * (32768 * 2 + 8) + 44;
    public static ClassicCouncilVideos Empty { get; } = new([]);
    public OwnedList<ClassicCouncilMovie> Movies { get; }
    public bool IsCaptured => Movies.Count == 3;
    private readonly ResolvedResource?[] resources;

    public ClassicCouncilVideos(IEnumerable<ClassicCouncilMovie> movies)
    {
        Movies = new(movies);
        if (Movies.Count is not (0 or 3))
        {
            throw new InvalidDataException("Council video capture requires all three eras");
        }

        long total = 0;
        foreach (var movie in Movies)
        {
            ArgumentNullException.ThrowIfNull(movie);
            ClassicTextSnapshotCodec.Path(movie.Path);
            total += movie.Bytes?.Count ?? 0;
        }
        if (total > MaximumPayloadBytes)
        {
            throw new InvalidDataException("Council video capture exceeds its byte limit");
        }

        resources = Movies.Select((movie, era) => movie.Bytes is { } bytes ? Resource(movie, bytes, era) : null).ToArray();
    }
    public ResolvedResource? Read(CouncilEra era)
    {
        _ = CouncilContentNames.Era(era);
        return IsCaptured ? resources[(int)era] : null;
    }
    private static ResolvedResource Resource(ClassicCouncilMovie movie, OwnedList<byte> bytes, int era)
    {
        string hash = ContentIdentity.Sha256(bytes.ToArray());
        return new("classic.council." + CouncilContentNames.Era((CouncilEra)era), ResourceKind.Video,
            new(new("classic.council.video", "1", hash), new(movie.Path, "classic-council-video/1", hash), bytes));
    }
    internal static ClassicCouncilVideos Capture(ClassicStorage storage, string scenario, string home)
    {
        var movies = new List<ClassicCouncilMovie>();
        long total = 0;
        for (int era = 0; era < 3; ++era)
        {
            ClassicCouncilMovie? selected = null;
            foreach (string directory in new[] { scenario, home }.Distinct(StringComparer.Ordinal))
            {
                string path = (directory.Length == 0 ? "" : directory.TrimEnd('/', '\\') + "\\") + "VIDEO\\COUNCIL" + era + ".AVI";
                ClassicTextSnapshotCodec.Path(path);
                using var input = storage.OpenReadStream(storage.Working, path, out _);
                selected = new(path, null);
                if (input is null)
                {
                    continue;
                }

                if (input.Length > MaximumPayloadBytes - total)
                {
                    throw new InvalidDataException("Council video capture exceeds its byte limit");
                }

                byte[] data = new byte[checked((int)input.Length)];
                input.ReadExactly(data);
                if (input.ReadByte() != -1)
                {
                    throw new IOException("Council video changed during capture");
                }

                total += data.Length;
                selected = new(path, new(data));
                break;
            }
            movies.Add(selected!);
        }
        return new(movies);
    }
    public byte[] Encode()
    {
        var output = new ByteWriter();
        output.Append("OC2CVD01"u8);
        output.I32(Movies.Count);
        foreach (var movie in Movies)
        {
            output.I32(movie.Path.Length);
            foreach (char c in movie.Path)
            {
                output.U16(c);
            }

            output.I32(movie.Bytes?.Count ?? -1);
            if (movie.Bytes is { } bytes)
            {
                output.Append(bytes.ToArray());
            }
        }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    public static ClassicCouncilVideos Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 44 or > MaximumBytes || !bytes.StartsWith("OC2CVD01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        {
            throw new InvalidDataException("Invalid council video archive");
        }

        try
        {
            var input = new ByteReader(bytes[8..^32]);
            int count = input.I32();
            if (count is not (0 or 3))
            {
                throw new InvalidDataException("Invalid council video count");
            }

            var movies = new ClassicCouncilMovie[count];
            long total = 0;
            for (int i = 0; i < count; ++i)
            {
                int length = input.I32();
                if (length is < 0 or > 32768 || length > input.Remaining.Length / 2)
                {
                    throw new InvalidDataException("Invalid council video path");
                }

                char[] path = new char[length];
                for (int c = 0; c < length; ++c)
                {
                    path[c] = (char)input.U16();
                }

                length = input.I32();
                if (length < -1 || length > MaximumPayloadBytes - total)
                {
                    throw new InvalidDataException("Invalid council video length");
                }

                movies[i] = new(new(path), length < 0 ? null : new(input.Take(length).ToArray()));
                total += Math.Max(0, length);
            }
            if (!input.Remaining.IsEmpty)
            {
                throw new InvalidDataException("Trailing council video bytes");
            }

            return new(movies);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated council video archive", error); }
    }
}
