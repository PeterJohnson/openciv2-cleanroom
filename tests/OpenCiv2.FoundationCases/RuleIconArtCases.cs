using System.Text;
using System.Text.Json;
using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void RuleIconBindingsAndClassic()
    {
        // P03 §5 / S04 §9: explicit first/last and building/wonder boundary vectors.
        Equal(86, RuleIconBindings.All.Count); Equal(86, RuleIconBindings.All.Select(b => b.Key).Distinct().Count());
        Equal("crop/file/icons/343,211,36,20", RuleIconBindings.Technology(0, 0));
        Equal("crop/file/icons/491,274,36,20", RuleIconBindings.Technology(4, 3));
        Equal("crop/file/icons/343,1,36,20", RuleIconBindings.Building(1));
        Equal("crop/file/icons/528,85,36,20", RuleIconBindings.Building(38));
        Equal("crop/file/icons/343,106,36,20", RuleIconBindings.Building(39));
        Equal("crop/file/icons/565,169,36,20", RuleIconBindings.Building(66));
        foreach (int item in new[] { int.MinValue, -1, 0, 67, int.MaxValue }) { Equal(null, RuleIconBindings.Building(item)); }
        foreach (var pair in new[] { (-1, 0), (5, 0), (0, -1), (0, 4) }) { Equal(null, RuleIconBindings.Technology(pair.Item1, pair.Item2)); }
        int[] governmentX = [2, 2, 200, 68, 134, 332, 266];
        for (int i = 0; i < governmentX.Length; ++i)
        {
            string key = $"crop/resource/tiles.dll/gifs/86/{governmentX[i]},68,34,34";
            Equal(key, RuleIconBindings.Government(i)); Equal(new ArtPoint(34, 34), RuleIconBindings.LogicalSize(key));
        }
        Equal(null, RuleIconBindings.Government(-1)); Equal(null, RuleIconBindings.Government(7));
        Equal(new ArtPoint(36, 20), RuleIconBindings.LogicalSize(RuleIconBindings.Building(1)!));
        byte[] pixels = Enumerable.Repeat((byte)7, 640 * 480).ToArray();
        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x100000u + (uint)i).ToArray();
        for (int i = 0; i < 86; i++)
        {
            int n = i < 20 ? i : i - 20;
            int x = i < 20 ? 343 + 37 * (n / 4) : n < 38 ? 343 + 37 * (n % 8) : 343 + 37 * ((n - 38) % 7);
            int y = i < 20 ? 211 + 21 * (n % 4) : n < 38 ? 1 + 21 * (n / 8) : 106 + 21 * ((n - 38) / 7);
            for (int row = 0; row < 20; row++) { pixels.AsSpan((y + row) * 640 + x, 36).Fill((byte)(20 + i)); }
            pixels[y * 640 + x] = 9;
        }
        var bmp = new ClassicAssetSheet(pixels, palette).EncodeBmp();
        var selected = MapArtSelection.Load(scenario: name => name == "ICONS.BMP" ? new MemoryStream(bmp) : null);
        for (int i = 0; i < 86; i++)
        {
            var image = selected.Image(RuleIconBindings.All[i].Key)!.Pixels;
            Equal((36, 20), (image.Width, image.Height)); Equal((byte)0, image.Pixels[3]);
            BytesEqual(new byte[] { 16, 0, (byte)(20 + i), 255 }, image.Pixels[^4..].ToArray());
        }
    }
    private static void AcceptedRuleIconArt()
    {
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Technology, SolidAssetSheet());
        for (int i = 0; i < 20; i++) { family.Replace(ClassicAssetKind.Technology, i, new(1, 1, 9, [(byte)(20 + i)])); }
        for (int i = 0; i < 66; i++) { family.Replace(ClassicAssetKind.Building, i, new(1, 1, 9, [(byte)(100 + i)])); }
        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x100000u + (uint)i).ToArray();
        var archive = new ClassicAssetArchive([new(family, palette)]); var art = MapArtSelection.ApplyAccepted(null, archive)!;
        for (int c = 0; c < 5; c++) for (int e = 0; e < 4; e++)
        { BytesEqual(new byte[] { 16, 0, (byte)(20 + 4 * c + e), 255 }, art.Image(RuleIconBindings.Technology(c, e)!)!.Pixels.Pixels.ToArray()); }
        for (int item = 1; item <= 66; item++)
        { BytesEqual(new byte[] { 16, 0, (byte)(99 + item), 255 }, art.Image(RuleIconBindings.Building(item)!)!.Pixels.Pixels.ToArray()); }
        family.Replace(ClassicAssetKind.Building, 65, new(4, 1, 9, [6, 7, 9, 254])); palette[100] = 0;
        Equal((byte)100, art.Image(RuleIconBindings.Building(1)!)!.Pixels.Pixels[2]);
        var changed = MapArtSelection.ApplyAccepted(null, new([new(family, palette)]))!;
        BytesEqual(new byte[] { 16, 0, 6, 255, 16, 0, 7, 255, 0, 0, 0, 0, 16, 0, 254, 255 }, changed.Image(RuleIconBindings.Building(66)!)!.Pixels.Pixels.ToArray());
        Equal((4, 1), (changed.Image(RuleIconBindings.Building(66)!)!.Pixels.Width, changed.Image(RuleIconBindings.Building(66)!)!.Pixels.Height));
        Equal(null, MapArtSelection.ApplyAccepted(null, ClassicAssetArchive.Empty));
    }
    private static void NativeRuleIconArt()
    {
        byte[] rows = new byte[20 * (36 * 4 + 1)];
        for (int y = 0; y < 20; y++) for (int x = 0; x < 36; x++)
        { new byte[] { 10, 20, 30, 255 }.CopyTo(rows, y * 145 + 1 + 4 * x); }
        byte[] png = TinyPng(rows, 36, 20);
        foreach (string key in new[] { RuleIconBindings.Technology(4, 3)!, RuleIconBindings.Building(66)! })
        {
            var metadata = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { format = "openciv2-map-art/1", images = new Dictionary<string, object> { [key] = new { path = "icon.png", sha256 = ContentIdentity.Sha256(png) } } }));
            var native = MapArtSelection.Load(path => new MemoryStream(path == "map-art.json" ? metadata : png));
            BytesEqual(new byte[] { 10, 20, 30, 255 }, native.Image(key)!.Pixels.Pixels[..4].ToArray());
            byte[] bmp = SolidAssetSheet(13).EncodeBmp();
            var classic = MapArtSelection.Load(path => new MemoryStream(path == "map-art.json" ? metadata : png), name => name == "ICONS.BMP" ? new MemoryStream(bmp) : null);
            Equal(false, classic.Image(key)!.Pixels.Pixels.SequenceEqual(native.Image(key)!.Pixels.Pixels));
        }
        byte[] invalidSize = TinyPng([0, 1, 2, 3, 255]);
        var wrong = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format = "openciv2-map-art/1",
            images = new Dictionary<string, object>
            { [RuleIconBindings.Building(1)!] = new { path = "small.png", sha256 = ContentIdentity.Sha256(invalidSize) } }
        }));
        Throws<InvalidDataException>(() => MapArtSelection.Load(path => new MemoryStream(path == "map-art.json" ? wrong : invalidSize)));
        foreach (int scale in new[] { 1, 2 })
        {
            int size = 34 * scale;
            byte[] government = TinyPng(new byte[size * (size * 4 + 1)], size, size);
            string key = RuleIconBindings.Government(5)!;
            byte[] Meta(byte[] image) => Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
            {
                format = "openciv2-map-art/1",
                images = new Dictionary<string, object>
                { [key] = new { path = "government.png", sha256 = ContentIdentity.Sha256(image) } }
            }));
            var metadata = Meta(government);
            var selected = MapArtSelection.Load(path => new MemoryStream(path == "map-art.json" ? metadata : government));
            Equal((size, size), (selected.Image(key)!.Pixels.Width, selected.Image(key)!.Pixels.Height));
            var wrongGovernment = Meta(png); // A 36×20 technology icon is not a government portrait.
            Throws<InvalidDataException>(() => MapArtSelection.Load(path => new MemoryStream(path == "map-art.json" ? wrongGovernment : png)));
        }
        Equal(false, RuleIconBindings.Contains("crop/file/icons/343,190,36,20"));
    }
}
