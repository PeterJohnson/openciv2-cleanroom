using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using SkiaSharp;

internal static partial class DesktopEditorChecks
{
    private static SKColor Marker(int index) => new(173, (byte)(40 + index / 200), (byte)(20 + index % 200));

    private static void WriteIllustrations(string root)
    {
        var entries = new Dictionary<string, string>();
        using var surface = SKSurface.Create(new SKImageInfo(34, 34));
        foreach (string id in MapArtSelection.PictureKeys.Keys.Order(StringComparer.Ordinal))
        {
            surface.Canvas.Clear(Marker(entries.Count));
            using var image = surface.Snapshot();
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(Path.Combine(root, id + ".png"), data.ToArray());
            entries.Add(id, id + ".png");
        }
        File.WriteAllText(Path.Combine(root, "desktop-art.json"), JsonSerializer.Serialize(entries));
    }

    private static void CheckIllustrations(MapArtSelection baseline, string path)
    {
        var source = new RuleIconSource();
        source.Select(baseline);
        var custom = new RuleIconSource { CustomRules = true };
        custom.Select(baseline);
        var ids = MapArtSelection.PictureKeys.Keys.Order(StringComparer.Ordinal).ToArray();
        var rules = ClassicRulesContent.Builtin.Rules.Definitions;
        static void Require(bool ok, string id)
        {
            if (!ok) throw new InvalidOperationException("Illustration mismatch for " + id);
        }
        SKColor Color(string id) => Marker(Array.IndexOf(ids, id));
        void Check(string id, RgbaImage? image)
        {
            var color = Color(id);
            Require(image is not null && image.Pixels[0] == color.Red && image.Pixels[1] == color.Green &&
                image.Pixels[2] == color.Blue && image.Pixels[3] == 255, id);
        }
        foreach (var (id, key) in MapArtSelection.PictureKeys)
        { Check(id, baseline.Image(key)?.Pixels); }
        var cards = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
        List<string> expected = [];
        Require(rules.Advances.Count == 100, "advance count");
        for (int i = 0; i < 100; i++)
        {
            var advance = rules.Advances[i];
            var name = advance.Identity.Name;
            int category = (int)advance.Category, epoch = (int)advance.Epoch;
            string id = "advance-" + i;
            Check(id, source.AdvanceArt(i, name, category, epoch));
            Require(source.AdvanceArt(i, name + "!", category, epoch) is null &&
                source.AdvanceArt(i, name, category, (epoch + 1) % 4) is null &&
                source.AdvanceArt(i, name, (category + 1) % 5, epoch) is null &&
                custom.AdvanceArt(i, name, category, epoch) is null, id);
            if (name is "Electronics" or "Flight" or "Nuclear Power")
            {
                cards.Children.Add(new EncyclopediaIllustrationView(source, new(id, EncyclopediaKind.Advance, i, name), (category, epoch)));
                expected.Add(id);
            }
        }
        for (int i = 0; i < 28; i++)
        {
            var name = rules.Improvements[39 + i].Identity.Name;
            Check("wonder-" + i, source.WonderArt(i, name));
            Require(source.WonderArt(i, name + "!") is null && custom.WonderArt(i, name) is null, name);
        }
        for (int i = 0; i < 7; i++)
        {
            string id = "government-" + i;
            Check(id, source.Government(i));
            if (i < 2)
            {
                cards.Children.Add(new EncyclopediaIllustrationView(source, new(id, EncyclopediaKind.Government, i, i == 0 ? "Anarchy" : "Despotism"), null));
                expected.Add(id);
            }
        }
        Require(expected.Count == 5 && RuleIconBindings.Government(0) == RuleIconBindings.Government(1), "fallback");
        uint[] palette = new uint[256];
        palette[11] = 0x28323c;
        var sheet = new ClassicAssetSheet(Enumerable.Repeat((byte)11, 640 * 480).ToArray(), palette);
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Building, sheet);
        family.Replace(ClassicAssetKind.Building, 38, new(36, 20, 7, new byte[36 * 20]));
        var edited = new RuleIconSource();
        edited.Select(MapArtSelection.ApplyAccepted(baseline, new([new(family, palette)])));
        Require(edited.WonderArt(0, "Pyramids") is null, "edited wonder uses changed icon");
        Check("wonder-1", edited.WonderArt(1, rules.Improvements[40].Identity.Name));
        Check("advance-0", edited.AdvanceArt(0, "Advanced Flight", 4, 3));
        var window = new Window { Content = cards, Width = 520, Height = 120 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        using var bitmap = new RenderTargetBitmap(new(520, 120));
        bitmap.Render(cards);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
        window.Close();
        using var result = SKBitmap.Decode(path);
        for (int i = 0; i < expected.Count; i++)
        {
            var bounds = cards.Children[i].Bounds;
            Require(result.GetPixel((int)bounds.Center.X, (int)bounds.Center.Y) == Color(expected[i]), "rendered " + expected[i]);
        }
        Console.WriteLine($"{ids.Length} unique picture bindings, 100 advances, 28 wonders, 7 governments and 5 rendered cards");
    }
}
