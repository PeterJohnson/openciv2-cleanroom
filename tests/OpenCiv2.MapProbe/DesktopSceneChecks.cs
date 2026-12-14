using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void SceneLayouts(RuleIconSource icons, CityManagementReport report, string root, List<string> checks)
    {
        void Require(bool condition, string message)
        {
            if (!condition) { throw new InvalidOperationException(message); }
            checks.Add(message);
        }

        static IEnumerable<RuleIconControl> Layers(IllustratedScene scene) =>
            scene.Children.OfType<RuleIconControl>().Where(icon => icon.IsVisible);
        RuleIconControl Layer(IllustratedScene scene, string key) =>
            Layers(scene).Single(icon => icon.Pixels == icons.Artwork(key));
        void Capture(IllustratedScene scene, string name)
        {
            Require(Layers(scene).All(icon => Canvas.GetLeft(icon) >= 0 && Canvas.GetTop(icon) >= 0
                && Canvas.GetLeft(icon) + icon.Width <= scene.Width && Canvas.GetTop(icon) + icon.Height <= scene.Height),
                name + " has no clipped artwork");
            var size = new Size(scene.Width, scene.Height);
            scene.Measure(size);
            scene.Arrange(new Rect(size));
            using var bitmap = new RenderTargetBitmap(new((int)scene.Width * 2, (int)scene.Height * 2), new(192, 192));
            bitmap.Render(scene);
            bitmap.Save(Path.Combine(root, name + ".png"), PngBitmapEncoderOptions.Default);
        }

        var observer = new ClientIdentity(new(1), new(1), new(1), new(1), new(1));
        var startingRoom = new ThroneRoomReport(1, 0, new([1, 1, 0, 1, 0, 0, 1, 0]), new(new bool[7]));
        var early = new ThroneArtwork(new(observer, startingRoom), icons);
        Require(Layers(early.Scene).Count() == 6 && Layer(early.Scene, "palace/arch-1").Height > 200
            && Layer(early.Scene, "palace/throne-1").Height > 130
            && Layers(early.Scene).Count(l => l.Pixels == icons.Artwork("palace/columns-1")) == 2,
            "P09 initial arch, rug, columns and seat follow their saved slots");
        Capture(early.Scene, "hall-initial");
        early.Highlight(5);
        Require(early.Scene.Children.OfType<Border>().Count() == 2
            && Layers(early.Scene).Count(l => l.Pixels == icons.Artwork("palace/brazier-1")) == 2,
            "P09 both braziers preview the offered first level");
        Capture(early.Scene, "hall-choice");
        early.Highlight(0);
        Require(!Layers(early.Scene).Any(l => l.Pixels == icons.Artwork("palace/brazier-1"))
            && Layer(early.Scene, "palace/arch-2").IsVisible && startingRoom.Pieces[0] == 1 && startingRoom.Pieces[5] == 0,
            "P09 moving focus removes the last preview without changing progress");
        var mixed = new ThroneArtwork(new(observer, startingRoom with
        {
            Pieces = new([3, 2, 4, 2, 1, 3, 2, 4]),
            Overlays = new(Enumerable.Repeat(true, 7))
        }), icons);
        Require(Layers(mixed.Scene).Count() == 11
            && Canvas.GetTop(Layer(mixed.Scene, "palace/ceiling-medallion-4")) < 30
            && Layer(mixed.Scene, "palace/dais-4").Width > Layer(mixed.Scene, "palace/throne-2").Width,
            "P09 mixed levels retain a centered seat and suppress ornaments until complete");
        Capture(mixed.Scene, "hall-mixed");
        var full = new ThroneArtwork(new(observer, startingRoom with
        {
            Pieces = new(Enumerable.Repeat((byte)4, 8)),
            Overlays = new(Enumerable.Repeat(true, 7))
        }), icons);
        Require(Layers(full.Scene).Count() == 18 && Enumerable.Range(0, 7).All(i =>
            Canvas.GetTop(Layer(full.Scene, $"palace/bonus-{i}")) > 380), "P09 seven ornaments stand below the raised seat");
        Capture(full.Scene, "hall-complete");

        var ship = new SpaceshipReport(1, new([39, 8, 8, 4, 4, 4]), new([39, 8, 8, 4, 4, 4]),
            false, 4, 100, 100, 200, 100, false, 150, 100, false, 0, false, true);
        var display = new SpaceshipDisplay("Flight", ship, ship.Parts, null);
        var craft = (IllustratedScene)SpaceshipView.Assembly(display, icons)!;
        string[] bay = ["propulsion", "propulsion", "fuel", "fuel", "solar", "habitation", "life-support"];
        var modules = bay.Select(key => icons.Artwork("ship/" + key)).ToArray();
        var decks = Layers(craft).Where(l => modules.Contains(l.Pixels)).GroupBy(Canvas.GetTop).ToArray();
        Require(Layers(craft).Count() == 68 && decks.Length == 4
            && decks.All(row => row.OrderBy(Canvas.GetLeft).Select(l => l.Pixels).SequenceEqual(modules)),
            "P07 all 39 trusses and four bays of seven parts are visible");
        Capture(craft, "ship-ready");
        var partial = display with
        {
            Ship = ship with { Parts = new([18, 3, 2, 1, 2, 1]), Limits = new([39, 4, 4, 2, 1, 1]), OverCapacity = true },
            Previous = new([18, 2, 2, 1, 1, 1])
        };
        var unfinished = (IllustratedScene)SpaceshipView.Assembly(partial, icons)!;
        Require(Layers(unfinished).Count(l => l.Pixels == icons.Artwork("ship/empty")) == 4
            && unfinished.Children.OfType<Border>().Count(b => b.BorderBrush == Brushes.IndianRed) == 1
            && unfinished.Children.OfType<Border>().Count(b => b.BorderBrush == DesktopTheme.Gold) == 1,
            "P07 available ports, new and unsupported parts remain distinct");
        Capture(unfinished, "ship-partial");
        var launched = display with { Ship = ship with { Launched = true, CanLaunch = false } };
        var flight = (IllustratedScene)SpaceshipView.Assembly(launched, icons)!;
        Require(Layers(flight).Count(l => l.Pixels == icons.Artwork("ship/engine-active")) == 8
            && SpaceshipView.Assembly(display, null) is null, "P07 engines use launch state and missing atlas retains diagram fallback");
        Capture(flight, "ship-flight");

        // Count surviving opaque pixels after painting the front wall, gate and nearer lots.
        // Rectangle counts alone would pass even if a tower completely hid another building.
        void CheckVisibility(IllustratedScene city, string name)
        {
            int width = (int)city.Width;
            var covered = new bool[width * (int)city.Height];
            double minimum = 1;
            foreach (var layer in Layers(city).Skip(2).Reverse())
            {
                var art = layer.Pixels!;
                int visible = 0, painted = 0;
                for (int y = 0; y < layer.Height; ++y)
                {
                    int sy = (int)(y * art.Height / layer.Height);
                    for (int x = 0; x < layer.Width; ++x)
                    {
                        int sx = (int)(x * art.Width / layer.Width);
                        if (art.Pixels[4 * (sy * art.Width + sx) + 3] < 128)
                        { continue; }
                        int at = ((int)Canvas.GetTop(layer) + y) * width + (int)Canvas.GetLeft(layer) + x;
                        if (!covered[at])
                        { ++visible; }
                        covered[at] = true;
                        ++painted;
                    }
                }
                minimum = Math.Min(minimum, (double)visible / Math.Max(1, painted));
            }
            Require(minimum >= .5, $"P06 {name} least visible silhouette retains {minimum:P1} of its paint");
        }

        var developed = report with
        {
            Size = 11,
            Facilities = new(new[] { 1, 3, 5, 6, 8, 11, 14, 15, 28, 30, 31, 34, 39, 42, 43, 58 }
                .Select(i => new CityFacilityInfo(i, "Facility " + i, 0, false)))
        };
        foreach (var site in Enum.GetValues<CitySite>())
        {
            var detail = new CityDisplayDetails(new([]), new([])) { Site = site };
            var city = CityArtwork.Compose(developed, icons, detail);
            var lighthouse = Layer(city, "city/wonders.lighthouse");
            var palace = Layer(city, "city/buildings.palace");
            var pyramid = Layer(city, "city/wonders.pyramids");
            Require((site != CitySite.Coast || Canvas.GetLeft(lighthouse) > 950)
                && pyramid.Width > palace.Width * 1.8
                && Layers(city).Skip(2).SkipLast(2).All(layer =>
                    Math.Abs(layer.Width / layer.Height - (double)layer.Pixels!.Width / layer.Pixels.Height) < .001),
                "P06 " + site + " landmarks use relative scale, waterfront and painted aspect ratios");
            Capture(city, "city-" + site);
            CheckVisibility(city, site.ToString());
        }
        var crowded = report with
        {
            Size = 40,
            Facilities = new(Enumerable.Range(1, 66).Where(i => i == 8 || CityArtwork.FacilityKey(i) is not null)
                .Select(i => new CityFacilityInfo(i, "Facility " + i, 0, false)))
        };
        var dense = CityArtwork.Compose(crowded, icons, null);
        Require(Layers(dense).Count() == 1 + 3 + 61 + 32, "P06 retains all facilities, housing, walls and gate under load");
        Capture(dense, "city-crowded");
        CheckVisibility(dense, "crowded");
    }
}
