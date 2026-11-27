using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

/// <summary>Bounded exact-source archive for scenario content persistence. Validation uses
/// the existing pack resolver. This envelope contains no world, task state or execution grant.</summary>
public static class ContentArchiveCodec
{
    public const int MaximumBytes = ContentArchive.MaximumSourceBytes + 64 * 1024 * 1024;
    private const int MaximumTextBytes = 4096;
    private static ReadOnlySpan<byte> Magic => "OC2PACK1"u8;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    public static byte[] Encode(ContentArchive archive)
    {
        archive.Load();
        var output = new ByteWriter();
        output.Append(Magic);
        void Block(ReadOnlySpan<byte> bytes, int maximum)
        {
            if (bytes.Length > maximum || (long)output.Count + bytes.Length + 4 + 32 > MaximumBytes)
            { throw new InvalidDataException("Content archive block exceeds its byte budget."); }
            output.I32(bytes.Length);
            output.Append(bytes);
        }
        void Text(string value) => Block(Utf8.GetBytes(value), MaximumTextBytes);
        void Source(ContentSource source)
        {
            Text(source.Identity);
            Block(source.Bytes.ToArray(), ContentArchive.MaximumSourceBytes);
        }
        Text(archive.Locale);
        output.I32(archive.Packs.Count);
        foreach (var pack in archive.Packs)
        {
            Source(pack.Manifest);
            output.I32(pack.Files.Count);
            foreach (var file in pack.Files.OrderBy(f => f.Directory, StringComparer.Ordinal).ThenBy(f => f.Path, StringComparer.Ordinal))
            {
                Text(file.Directory);
                Text(file.Path);
                Source(file.Source);
            }
        }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static ContentArchive Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 48 or > MaximumBytes || !bytes.StartsWith(Magic))
        { throw new InvalidDataException("Unsupported content archive."); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Content archive integrity failure."); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            string locale = Text(ref input);
            int count = Count(ref input, ContentArchive.MaximumPacks);
            if (count == 0)
            { throw new InvalidDataException("Content archive requires a selected pack."); }
            var packs = new List<ArchivedContentPack>();
            int remainingFiles = ContentArchive.MaximumFiles, remainingBytes = ContentArchive.MaximumSourceBytes;
            for (int i = 0; i < count; ++i)
            {
                var manifest = Source(ref input, ref remainingBytes);
                int files = Count(ref input, remainingFiles);
                remainingFiles -= files;
                var sources = new List<ArchivedContentFile>();
                (string Directory, string Path)? previous = null;
                for (int f = 0; f < files; ++f)
                {
                    string directory = Text(ref input), path = Text(ref input);
                    if (previous is { } old && (string.CompareOrdinal(old.Directory, directory) > 0
                        || old.Directory == directory && string.CompareOrdinal(old.Path, path) >= 0))
                    { throw new InvalidDataException("Content files require unique canonical ordering."); }
                    previous = (directory, path);
                    sources.Add(new(directory, path, Source(ref input, ref remainingBytes)));
                }
                packs.Add(new(manifest, new(sources)));
            }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing content archive bytes."); }
            var archive = new ContentArchive(locale, new(packs));
            archive.Load();
            return archive;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated content archive.", error); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("Invalid content archive text.", error); }
    }

    private static int Count(ref ByteReader input, int maximum)
    {
        int count = input.I32();
        if (count < 0 || count > maximum)
        { throw new InvalidDataException("Content archive length or count exceeds its budget."); }
        return count;
    }
    private static byte[] Block(ref ByteReader input, int maximum) => input.Take(Count(ref input, maximum)).ToArray();
    private static string Text(ref ByteReader input) => Utf8.GetString(Block(ref input, MaximumTextBytes));
    private static ContentSource Source(ref ByteReader input, ref int remaining)
    {
        string identity = Text(ref input);
        var bytes = Block(ref input, remaining);
        remaining -= bytes.Length;
        return new(identity, new(bytes));
    }
}
