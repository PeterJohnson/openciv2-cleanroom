using System.Collections.Frozen;
using System.Text.Json;
using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

public sealed record DesktopPicture(string Id, OwnedList<byte>? Png);

public sealed partial class MapArtSelection
{
    // Aliases are a closed vocabulary. Neither an atlas key nor an alias is opened as a path.
    private static readonly Lazy<FrozenDictionary<string, string>> pictureKeys = new(Keys);
    public static IReadOnlyDictionary<string, string> PictureKeys => pictureKeys.Value;
    private const string Manifest = "desktop-art.json";
    public const int MaxPictures = 384, MaxPictureBytes = 32 * 1024 * 1024;
    private const int MaxPixels = 24_000_000;

    private static FrozenDictionary<string, string> Keys()
    {
        var keys = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["title"] = "desktop/title",
            ["hall"] = "resource/pv.dll/gifs/100",
            ["orbit"] = "resource/ss.dll/gifs/20000",
            ["arrival"] = "resource/ss.dll/gifs/498"
        };
        void Range(string prefix, int count, Func<int, string> key)
        {
            for (int i = 0; i < count; i++)
            { keys.Add(prefix + i, key(i)); }
        }
        foreach (int i in new[] { 1, 2, 4 })
        { keys.Add($"editor-{i}", $"resource/civ2.exe/14/{i}"); }
        foreach (int i in new[] { 500, 505, 507, 508, 509, 510 })
        { keys.Add($"pointer-{i}", $"resource/civ2.exe/12/{i}"); }
        Range("setup-", 13, i => $"resource/intro.dll/gifs/{901 + i}");
        Range("leader-", 42, i => $"resource/mk.dll/gifs/{220 + i}");
        Range("wonder-", 28, i => $"resource/wonder.dll/gifs/{20000 + i}");
        Range("advance-", 100, i => $"advance/{i}");
        Range("panorama-", 15, i => $"resource/cv.dll/gifs/{340 + i}");
        Range("house-", 4, i => $"city/house-{i}");
        Range("bonus-", 7, i => $"palace/bonus-{i}");
        Range("tool-", 15, i => $"crop/file/editorpt/{1 + 33 * i},447,32,32");
        Range("government-", 7, i => RuleIconBindings.GovernmentPicture(i)!);
        Range("treaty-", 4, i => $"crop/resource/tiles.dll/gifs/86/{2 + 66 * i},200,64,64");
        foreach (string part in new[] { "arch", "rug", "dais", "columns", "tapestry", "brazier", "throne", "ceiling-medallion" })
        {
            for (int level = 1; level <= 4; level++)
            { keys.Add($"{part}-{level}", $"palace/{part}-{level}"); }
        }
        foreach (string part in new[] { "structural-dock", "structural-spine", "structural-cross", "structural-elbow",
            "empty", "propulsion", "engine-active", "fuel", "solar", "habitation", "life-support" })
        { keys.Add("ship-" + part, "ship/" + part); }
        foreach (string site in new[] { "coastal", "river", "inland" })
        {
            foreach (string side in new[] { "front", "rear" })
            { keys.Add($"wall-{site}-{side}", $"city/wall-{site}-{side}"); }
        }
        keys.Add("gate", "city/city-panorama.gate");
        foreach (var pair in CityFacilities)
        { keys.Add("facility-" + pair.Key, pair.Value.Key); }
        return keys.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public static OwnedList<DesktopPicture> ReadPictures(Func<string, Stream?> open)
    {
        var pictures = new List<DesktopPicture>();
        try
        {
            using var index = open(Manifest);
            if (index is null)
            { return new([]); }
            using var json = JsonDocument.Parse(Read(index, 64 * 1024));
            if (json.RootElement.ValueKind != JsonValueKind.Object)
            { throw new InvalidDataException(); }
            var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var item in json.RootElement.EnumerateObject())
            {
                if (!PictureKeys.ContainsKey(item.Name) || item.Value.ValueKind != JsonValueKind.String ||
                    !entries.TryAdd(item.Name, item.Value.GetString()!) || entries.Count > MaxPictures)
                { throw new InvalidDataException(); }
            }
            int budget = MaxPictureBytes, pixels = MaxPixels;
            foreach (var (id, file) in entries)
            {
                try
                {
                    if (!file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || file.Length > 128 ||
                        file.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '-' or '_')))
                    { throw new InvalidDataException(); }
                    using var stream = open(file) ?? throw new FileNotFoundException();
                    byte[] png = Read(stream, Math.Min(4 * 1024 * 1024, budget));
                    budget -= png.Length;
                    var (width, height) = AtlasPng.Dimensions(png);
                    if (width * height > pixels)
                    { throw new InvalidDataException(); }
                    pixels -= width * height;
                    AtlasPng.Decode(png);
                    pictures.Add(new(id, new(png)));
                }
                catch (Exception e) when (PictureError(e))
                { pictures.Add(new(id, null)); }
            }
        }
        catch (Exception e) when (PictureError(e))
        { return new([new(Manifest, null)]); }
        return new(pictures);
    }

    private static bool PictureError(Exception error) =>
        error is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException or JsonException or OverflowException;

    public MapArtSelection WithPictures(OwnedList<DesktopPicture> pictures)
    {
        if (pictures.Count == 0)
        { return this; }
        var combined = images.ToDictionary();
        var receipts = Sources.ToList();
        var diagnostics = Diagnostics.ToList();
        string previous = "";
        long pixels = 0;
        foreach (var (id, data) in pictures)
        {
            if (id == Manifest && pictures.Count == 1 && data is null)
            { diagnostics.Add("Invalid desktop-art.json. Check the image identifiers and file names."); break; }
            if (!PictureKeys.TryGetValue(id, out string? key) || string.CompareOrdinal(previous, id) >= 0)
            { throw new InvalidDataException("Unknown or unordered picture identifier"); }
            previous = id;
            if (data is null)
            { diagnostics.Add($"Check {id} in desktop-art.json for a missing or invalid RGBA PNG."); continue; }
            byte[] bytes = data.ToArray();
            var (width, height) = AtlasPng.Dimensions(bytes);
            pixels += (long)width * height;
            if (pixels > MaxPixels)
            { throw new InvalidDataException("Illustrations exceed the pixel limit"); }
            combined[key] = new(AtlasPng.Decode(bytes));
            receipts.Add(new("picture/" + id, Hash(bytes)));
        }
        return new(combined, colors.ToDictionary(), receipts, diagnostics);
    }
}
