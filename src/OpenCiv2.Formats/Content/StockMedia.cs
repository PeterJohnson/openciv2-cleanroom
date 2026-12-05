using System.Security.Cryptography;
using System.Text.Json;
using OpenCiv2.Base;

namespace OpenCiv2.Formats.Content;

public sealed record StockMediaEntry(string Id, string Kind, string Title, string ClassicPath,
    OwnedList<byte> Bytes, OwnedList<byte>? Audio, int? Track)
{
    public OwnedList<VideoFrameRange> Segments { get; init; } = new([]);
}

/// <summary>P10 free stock baseline. Only the independently pinned data selection is admitted.
/// Scenario and explicit classic resources are resolved by their existing owners first.</summary>
public sealed class StockMedia
{
    public OwnedList<StockMediaEntry> Entries { get; }
    private StockMedia(StockMediaEntry[] entries) => Entries = new(entries);

    public static StockMedia Load(Func<string, Stream> open)
    {
        using var manifest = typeof(StockMedia).Assembly.GetManifestResourceStream("OpenCiv2.Media.media.json")!;
        using var document = JsonDocument.Parse(manifest);
        var files = new Dictionary<string, OwnedList<byte>>(StringComparer.Ordinal);
        foreach (var file in document.RootElement.GetProperty("files").EnumerateObject())
        {
            int size = file.Value.GetProperty("size").GetInt32();
            using var input = open(file.Name);
            byte[] bytes = new byte[size];
            input.ReadExactly(bytes);
            if (input.ReadByte() != -1 || !Convert.ToHexString(SHA256.HashData(bytes)).Equals(
                file.Value.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase))
            { throw new InvalidDataException("Stock media differs from the pinned baseline: " + file.Name); }
            files.Add(file.Name, new(bytes));
        }
        return new(document.RootElement.GetProperty("entries").EnumerateArray().Select(entry => new StockMediaEntry(
            entry.GetProperty("id").GetString()!, entry.GetProperty("kind").GetString()!, entry.GetProperty("title").GetString()!,
            entry.GetProperty("classicPath").GetString()!, files[entry.GetProperty("file").GetString()!],
            entry.TryGetProperty("audio", out var audio) ? files[audio.GetString()!] : null,
            entry.TryGetProperty("track", out var track) ? track.GetInt32() : null)
        { Segments = ReadSegments(entry) }).ToArray());
    }

    private static OwnedList<VideoFrameRange> ReadSegments(JsonElement entry)
    {
        if (!entry.TryGetProperty("segments", out var segments))
        {
            return new([]);
        }

        int frames = entry.GetProperty("frames").GetInt32();
        return new(new[] { "greeting", "idle", "pleased", "refusal", "angry" }.Select(name =>
        {
            var row = segments.GetProperty(name);
            if (row.GetArrayLength() != 2)
            {
                throw new InvalidDataException("Invalid stock video range");
            }

            int first = row[0].GetInt32(), last = row[1].GetInt32();
            if (first < 0 || last < first || last >= frames)
            {
                throw new InvalidDataException("Invalid stock video range");
            }

            return new VideoFrameRange(first, last);
        }));
    }

    public StockMediaEntry? Sound(string filename) => Entries.FirstOrDefault(e => e.Kind == "sound"
        && e.ClassicPath.AsSpan("Sound/".Length).Equals(filename, StringComparison.OrdinalIgnoreCase));
    public StockMediaEntry? Music(int track) => Entries.FirstOrDefault(e => e.Track == track);
}
