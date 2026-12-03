using System.Text;
using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;
using SkiaSharp;

internal static class DesktopEncyclopediaArtChecks
{
    // P03/P08: identity-preserving art, captured sources and read-only presentation.
    internal static int Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        var stock = new RuleIconSource(atlas);
        foreach (int unit in Enumerable.Range(0, RuleLimits.UnitTypes))
        { Require(stock.Unit(unit) is not null, "stock unit art is available"); }
        foreach (int terrainItem in Enumerable.Range(0, RuleLimits.Terrains).Where(i => i != 24))
        { Require(stock.Terrain(terrainItem).Count >= 1, "stock terrain/resource art is available"); }
        foreach (int government in Enumerable.Range(0, RuleLimits.Governments))
        { Require(stock.Government(government) is not null, "stock government portrait is available"); }
        Require(stock.Unit(-1) is null && stock.Unit(62) is null && stock.Terrain(24).Count == 0
            && stock.Terrain(33).Count == 0 && stock.Government(7) is null, "invalid illustration subjects are not clamped");

        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x204000u + (uint)i).ToArray();
        ClassicAssetSheet Sheet() => new(Enumerable.Repeat((byte)7, 640 * 480).ToArray(), palette);
        static ClassicIndexedSprite Solid(int width, int height, byte value) => new(width, height, 7, Enumerable.Repeat(value, width * height).ToArray());
        var icons = ClassicAssetFamily.Load(ClassicAssetKind.Technology, Sheet());
        for (int i = 0; i < 20; ++i) icons.Replace(ClassicAssetKind.Technology, i, Solid(36, 20, (byte)(20 + i)));
        for (int i = 0; i < 66; ++i) icons.Replace(ClassicAssetKind.Building, i, Solid(36, 20, (byte)(100 + i)));
        var units = ClassicAssetFamily.Load(ClassicAssetKind.Unit, Sheet());
        units.Replace(ClassicAssetKind.Unit, 0, new(2, 1, 7, [110, 7]));
        var terrain = ClassicAssetFamily.Load(ClassicAssetKind.Terrain, Sheet());
        terrain.Replace(ClassicAssetKind.Terrain, 0, Solid(64, 32, 120));
        terrain.Replace(ClassicAssetKind.Terrain, 22, Solid(64, 32, 121));
        terrain.Replace(ClassicAssetKind.TerrainMiscellaneous, 4, Solid(64, 32, 122));
        var forest = ClassicAssetFamily.Load(ClassicAssetKind.TerrainOverlay, Sheet());
        forest.Replace(ClassicAssetKind.TerrainOverlay, 16, Solid(64, 32, 123));
        ClassicAssetArchive Archive() => new([new(icons, palette), new(units, palette), new(terrain, palette), new(forest, palette)]);
        var initial = Archive();
        var images = new Dictionary<string, byte[]>
        {
            [RuleIconBindings.Technology(4, 3)!] = Png(36, 20, 31),
            [MapArtCatalog.Stock.Units[0].Body] = Png(64, 48, 32),
            [RuleIconBindings.Government(5)!] = Png(34, 34, 33)
        };
        var files = images.Select((pair, i) => (pair.Key, Path: $"image-{i}.png", Bytes: pair.Value)).ToArray();
        var metadata = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
        {
            format = "openciv2-map-art/1",
            images = files.ToDictionary(f => f.Key, f => new { path = f.Path, sha256 = ContentIdentity.Sha256(f.Bytes) })
        }));
        var baseline = MapArtSelection.Load(path => new MemoryStream(path == "map-art.json" ? metadata : files.Single(f => f.Path == path).Bytes));
        images.Clear(); // All pixels are owned before opening any page.
        FoundationSuite.WithNativeEncyclopediaOwner((game, runtime) =>
        {
            var rules = runtime.Process.Rules.Definitions;
            rules.Advances[0] = rules.Advances[0] with { Enabled = true, Category = AdvanceCategory.Applied, Epoch = AdvanceEpoch.Modern };
            rules.Units[0] = rules.Units[0] with { Prerequisite = AdvanceReference.None };
            foreach (int item in new[] { 1, 39 }) rules.Improvements[item] = rules.Improvements[item] with { Prerequisite = AdvanceReference.None };
            ClassicAssetArchive current = initial;
            var presentation = new SinglePlayerDesktopPresentation();
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            owner.ConfigureGraphics(() => current);
            int preparations = 0;
            owner.ConfigureEncyclopedia(context => { ++preparations; return NativeEncyclopediaPages.Create(context); });
            var view = new SinglePlayerView(owner, presentation, painter, false, baselineArt: baseline, iconAtlas: atlas) { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 850, Content = view };
            window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var gameplay = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            Click(view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.encyclopedia"));
            var book = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
            Select(EncyclopediaKind.Advance, 0);
            Require(Blue(Art().Single()) == 39, "advance art uses current category and epoch, with accepted ICONS precedence");
            var page = book.Page; var selection = ((ListBox)book.Controls["topics"]).SelectedItem;
            icons.Replace(ClassicAssetKind.Technology, 19, Solid(36, 20, 200)); current = Archive(); view.Activate();
            Require(Blue(Art().Single()) == 200 && ReferenceEquals(page, book.Page)
                && ReferenceEquals(selection, ((ListBox)book.Controls["topics"]).SelectedItem) && preparations == 1,
                "graphics refresh updates illustrations without reloading text, replacing the page or changing selection");
            Select(EncyclopediaKind.Improvement, 1); Require(Blue(Art().Single()) == 100, "building art uses its semantic slot");
            Select(EncyclopediaKind.Wonder, 39); Require(Blue(Art().Single()) == 138, "wonder art uses the full improvement slot");
            Select(EncyclopediaKind.Unit, 0);
            var unit = Art().Single();
            Require(unit.Pixels is { Width: 2, Height: 1 } && Blue(unit) == 110 && unit.Pixels.Pixels[7] == 0,
                "accepted unit keeps its exact pixels and transparency");
            Capture("encyclopedia-unit-art.png");
            Select(EncyclopediaKind.Terrain, 11); Require(Art().Select(Blue).SequenceEqual(new[] { 120, 121 }), "resource illustration layers base then its actual resource");
            Select(EncyclopediaKind.Terrain, 13); Require(Blue(Art().Last()) == 122, "shield grassland uses its dedicated detail sprite");
            Select(EncyclopediaKind.Terrain, 3); Require(Blue(Art().Last()) == 123, "forest illustration includes its isolated relief sprite");
            Select(EncyclopediaKind.Government, 5); Require(Blue(Art().Single()) == 33, "government portrait honors the selected native binding");
            Capture("encyclopedia-government-art.png");
            Select(EncyclopediaKind.Advance, 0); Click((Button)book.Controls["tree"]);
            Require(book.GetLogicalDescendants().OfType<EncyclopediaIllustrationView>().Count(v => v.IsVisible) > 1, "technology graph links carry their own rule art");
            current = ClassicAssetArchive.Empty; view.Activate();
            Require(Blue(Art().Single()) == 31 && book.TreeVisible && preparations == 1, "removing accepted art restores the native baseline without losing tree/history");
            current = ClassicAssetArchiveCodec.Decode(ClassicAssetArchiveCodec.Encode(initial)); view.Activate();
            Require(Blue(Art().Single()) == 39, "source-free decoded archives restore their original illustrations");
            Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                && gameplay == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(),
                "illustrations, refreshes and rendering leave world and both RNGs unchanged");
            window.Close();
            Require(!book.HasBook && book.Page is null && !book.GetLogicalDescendants().OfType<EncyclopediaIllustrationView>().Any(),
                "detaching the private book removes its illustrations and technology links");

            void Select(EncyclopediaKind kind, int slot)
            {
                ((ComboBox)book.Controls["category"]).SelectedIndex = 0;
                ((ListBox)book.Controls["topics"]).SelectedIndex = book.VisibleTopics.ToList().FindIndex(t => t.Kind == kind && t.RuleSlot == slot);
                Dispatcher.UIThread.RunJobs();
                Require(book.Page?.Topic.Kind == kind && book.Page.Topic.RuleSlot == slot, "selected illustration retains exact topic identity");
            }
            RuleIconControl[] Art() => book.GetLogicalDescendants().OfType<EncyclopediaIllustrationView>()
                .First(v => AutomationProperties.GetAutomationId(v) == "encyclopedia.art." + book.Page!.Topic.Id)
                .GetLogicalDescendants().OfType<RuleIconControl>().ToArray();
            void Capture(string name)
            {
                view.Measure(new(1100, 850)); view.Arrange(new(0, 0, 1100, 850)); Dispatcher.UIThread.RunJobs();
                using var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)); bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
            }
        });
        return checks;
        static int Blue(RuleIconControl icon) => icon.Pixels?.Pixels[2] ?? -1;
        static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
        static byte[] Png(int width, int height, byte blue)
        {
            using var surface = SKSurface.Create(new SKImageInfo(width, height)); surface.Canvas.Clear(new SKColor(10, 20, blue));
            using var image = surface.Snapshot(); using var data = image.Encode(SKEncodedImageFormat.Png, 100); return data.ToArray();
        }
    }
}
