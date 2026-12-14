using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Desktop vector resource initialization precedes V07 calculation. A missing drawing backend
/// or invalid path returns control to the existing text operation.</summary>
internal sealed class ShipArtwork
{
    internal string NozzlePath { get; init; } = "M 0,0 L 20,6 L 30,6 L 30,19 L 20,19 L 0,25 Z";
    internal Geometry? Nozzle { get; private set; }
    internal bool Initialize()
    {
        try
        {
            Nozzle ??= StreamGeometry.Parse(NozzlePath);
            return Nozzle.Bounds.Width > 0 && Nozzle.Bounds.Height > 0;
        }
        catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            Nozzle = null;
            return false;
        }
    }
}

internal sealed class SpaceshipView : Grid
{
    private static readonly string[] names = ["Structure", "Propulsion", "Fuel tanks", "Habitation", "Life support", "Solar energy"];
    private static readonly string[] colors = ["#a6bbce", "#e59455", "#c89b66", "#e3e8e9", "#53b59d", "#4c93db"];
    internal SpaceshipDisplay Display { get; }
    internal SpaceshipView(SpaceshipDisplay display, ShipArtwork art, RuleIconSource? icons = null)
    {
        Display = display;
        AutomationProperties.SetAutomationId(this, "spaceship.report");
        var ship = display.Ship;
        ColumnDefinitions = new("217,*");
        ColumnSpacing = 8;
        Margin = new(0, 0, 8, 0);
        var stats = new StackPanel { Spacing = 1 };
        Children.Add(stats);
        void Add(string label, string value, IBrush? color = null, bool bold = false)
        {
            var row = new DockPanel { Background = stats.Children.Count % 2 == 0 ? Brush.Parse("#eadfc9") : DesktopTheme.Cream };
            var figure = new TextBlock { Text = value, FontSize = 13, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, Margin = new(3, 0, 6, 0), Foreground = DesktopTheme.Ink };
            DockPanel.SetDock(figure, Dock.Right);
            row.Children.Add(figure);
            row.Children.Add(new Border { Width = 7, Background = color ?? DesktopTheme.Highlight });
            row.Children.Add(new TextBlock { Text = label, FontSize = 13, Margin = new(5, 0), Foreground = DesktopTheme.Ink });
            stats.Children.Add(row);
        }
        Add("Installed", "Count / limit", bold: true);
        for (int i = 0; i < 6; i++)
        {
            bool overflow = ship.Parts[i] > ship.Limits[i];
            string count = $"{ship.Parts[i]} / {ship.Limits[i]}";
            Add(names[i], i == 0 && ship.OverCapacity ? count + "*" : count, overflow ? Brushes.IndianRed : Brush.Parse(colors[i]), overflow);
        }
        Add("Population", $"{(long)ship.Population * 10000:N0}");
        Add("Life support", $"{ship.Support}%");
        Add("Energy", $"{ship.Energy}%");
        Add("Mass", $"{(long)ship.Mass * 100:N0} t");
        Add("Structure", $"{ship.Parts[0] * 100 / Math.Max(1, ship.Limits[0])}%");
        Add(ship.Fusion ? "Fuel (Fusion)" : "Fuel", $"{ship.Fuel}%");
        Add("Flight", $"{ship.FlightTime / 10m:0.0} years");
        stats.Children.Add(new TextBlock { Text = $"Success   {ship.Success}%", FontSize = 20, FontWeight = FontWeight.Bold, FontFamily = DesktopTheme.Display, TextAlignment = TextAlignment.Center, Foreground = DesktopTheme.Gold, Background = DesktopTheme.Ink, Padding = new(3) });
        string state = ship.Launched ? ship.Arrived ? "Arrived  ·  " + display.Arrival : "In flight  ·  Arrival " + display.Arrival :
            ship.CanLaunch ? "Ready for launch" : ship.Success != 0 && ship.Parts[3] != 0 ? "Ready  ·  Inspection only" : "Under construction";
        Control scene = Assembly(display, icons) ?? new ShipDiagram(display, art) { Width = 480, Height = 310 };
        var space = new DockPanel { Background = Brush.Parse("#071022") };
        Grid.SetColumn(space, 1);
        Children.Add(space);
        void Caption(string text, Dock dock, IBrush ink)
        {
            var line = new TextBlock { Text = text, Foreground = ink, FontWeight = FontWeight.Bold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new(6, 3) };
            DockPanel.SetDock(line, dock);
            space.Children.Add(line);
        }
        Caption(state, Dock.Top, DesktopTheme.Gold);
        var additions = Enumerable.Range(0, 6).Where(i => ship.Parts[i] > display.Previous[i])
            .Select(i => $"+{ship.Parts[i] - display.Previous[i]} {names[i]}").ToArray();
        if (additions.Length > 0)
        {
            Caption("Installed   " + string.Join("   ", additions), Dock.Bottom, DesktopTheme.Gold);
        }
        if (ship.OverCapacity)
        {
            Caption("* Red parts exceed capacity and are unsupported", Dock.Bottom, Brushes.LightSalmon);
        }

        space.Children.Add(new Viewbox { Child = scene, Stretch = Stretch.Uniform, MaxHeight = 305 });
    }

    // Four repeats of the publisher's space-layout.json bay. Its stats column lives
    // outside this scene, so translate and scale the entire bay as one unit.
    private static readonly (int Kind, int First, string Art, int X, int Width, int Height)[] ports = [
        (1, 0, "propulsion", 197, 41, 36), (1, 1, "propulsion", 238, 41, 36),
        (2, 0, "fuel", 284, 48, 36), (2, 1, "fuel", 333, 48, 36),
        (5, 0, "solar", 386, 59, 45), (3, 0, "habitation", 450, 63, 40),
        (4, 0, "life-support", 521, 65, 40)
    ];

    internal static Control? Assembly(SpaceshipDisplay display, RuleIconSource? icons)
    {
        var ship = display.Ship;
        if (ship.Arrived && icons?.Artwork("resource/ss.dll/gifs/498") is { } arrival)
        { return RuleIconControl.Picture(arrival, "Arrival", 640, 240); }
        if (icons?.Artwork("resource/ss.dll/gifs/20000") is not { } sky)
        { return null; }

        var scene = new IllustratedScene { Width = 640, Height = 480, ClipToBounds = true };
        scene.Background = Brush.Parse("#071022");
        scene.Place(sky, "Orbit", new(0, 0, 640, 480)).Opacity = .6;
        const double scale = 1.5;
        static Rect Bay(int deck, double x, double y, double width, double height) =>
            new(28 + (x - 197) * scale, 20 + (72 * deck + y) * scale, width * scale, height * scale);

        bool Install(int kind, int index, string key, Rect box, double rotation = 0)
        {
            bool installed = index < ship.Parts[kind];
            if (!installed && (index >= ship.Limits[kind] || kind == 0))
            { return true; }
            var art = icons.Artwork(installed ? "ship/" + key : "ship/empty");
            if (art is null)
            { return !installed; }
            var layer = scene.Place(art, (installed ? "" : "Available ") + names[kind], box);
            if (rotation != 0)
            { layer.RenderTransform = new RotateTransform(rotation); }
            if (!installed)
            {
                layer.Opacity = .46;
                return true;
            }
            ToolTip.SetTip(layer, names[kind] + " " + (index + 1));
            var ink = index >= ship.Limits[kind] ? Brushes.IndianRed : index >= display.Previous[kind] ? DesktopTheme.Gold : null;
            if (ink is not null)
            {
                // The same spine sprite spans horizontal bays and upright connectors.
                if (rotation > 45)
                { box = new Rect(box.Center.X - box.Height / 2, box.Center.Y - box.Width / 2, box.Height, box.Width); }
                var outline = new Border
                {
                    Width = box.Width,
                    Height = box.Height,
                    BorderBrush = ink,
                    BorderThickness = new(kind == 0 ? 2 : 3),
                    CornerRadius = new(6),
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(outline, box.X);
                Canvas.SetTop(outline, box.Y);
                scene.Children.Add(outline);
            }
            return true;
        }

        // Nine truss sections per bay and three connecting struts account for
        // all 39 structural parts. A faint guide keeps empty ports aligned.
        var steel = Brush.Parse("#6698b7c0");
        void Guide(Rect rail)
        {
            var guide = new Border { Width = rail.Width, Height = rail.Height, Background = steel, IsHitTestVisible = false };
            Canvas.SetLeft(guide, rail.X);
            Canvas.SetTop(guide, rail.Y);
            scene.Children.Add(guide);
        }
        Guide(Bay(0, 414, 40, 3, 216));
        for (int deck = 0; deck < 4; ++deck)
        {
            Guide(Bay(deck, 206, 39, 368, 3));
            for (int span = 0; span < 9; ++span)
            {
                string part = span switch { 0 => "dock", 5 => "cross", 8 => "elbow", _ => "spine" };
                if (!Install(0, deck * 10 + span, "structural-" + part, Bay(deck, 190 + span * 43, 25, 63, 32), part == "spine" ? -14 : 0))
                { return null; }
            }
            if (deck < 3 && !Install(0, deck * 10 + 9, "structural-spine", Bay(deck, 365.5, 60, 100, 33), 80))
            { return null; }
        }

        for (int deck = 0; deck < 4; ++deck)
        {
            foreach (var (kind, first, art, x, width, height) in ports)
            {
                int index = deck * (kind is 1 or 2 ? 2 : 1) + first;
                string key = kind == 1 && ship.Launched ? "engine-active" : art;
                if (!Install(kind, index, key, Bay(deck, x, 18, width, height)))
                { return null; }
            }
        }
        return scene;
    }

    internal static Control PartRow(SpaceshipPartMeter meter, Button button)
    {
        bool full = meter.Count >= meter.Maximum;
        string count = $"{meter.Count} / {meter.Maximum}" + (full ? "   Full" : "");
        AutomationProperties.SetHelpText(button, count);
        var row = new Grid { ColumnDefinitions = new("*,158"), Background = DesktopTheme.Ink };
        var track = new Grid { Height = 12, Background = Brush.Parse("#3c495d") };
        double filled = Math.Clamp((double)meter.Count / Math.Max(1, meter.Maximum), 0, 1);
        track.Children.Add(new Border
        {
            Background = full ? Brushes.IndianRed : Brush.Parse(colors[meter.Part]),
            Width = 130 * filled,
            HorizontalAlignment = HorizontalAlignment.Left
        });
        var info = new StackPanel { Margin = new(14, 0), VerticalAlignment = VerticalAlignment.Center, Spacing = 6 };
        info.Children.Add(new TextBlock { Text = count, Foreground = DesktopTheme.Cream, FontWeight = FontWeight.Bold });
        info.Children.Add(track);
        Grid.SetColumn(info, 1);
        row.Children.Add(button);
        row.Children.Add(info);
        return row;
    }

    private sealed class ShipDiagram(SpaceshipDisplay display, ShipArtwork art) : Control
    {
        public override void Render(DrawingContext c)
        {
            var ship = display.Ship;
            var count = ship.Parts;
            using var clip = c.PushClip(new Rect(Bounds.Size));
            void Box(IBrush b, double x, double y, double w, double h, int radius = 0) => c.DrawRectangle(b, null, new(x, y, w, h), radius, radius);
            void Line(IBrush b, double x, double y, double u, double v, double w = 1) => c.DrawLine(new Pen(b, w), new(x, y), new(u, v));
            var shadow = Brush.Parse("#1d3249");
            var steel = Brush.Parse("#829cb6");
            var light = Brush.Parse("#eaf4ff");
            Box(DesktopTheme.Gradient("#071022", "#152442", "#081024"), 0, 0, 480, 310);
            for (int i = 1; i < 148; i++)
            {
                double r = i % 9 == 0 ? 1.4 : .6;
                c.DrawEllipse(i % 4 == 0 ? steel : light, null, new((i * 227 + i * i * 7) % 480, (i * i * 41 + 11 * i) % 310), r, r);
            }
            c.DrawEllipse(DesktopTheme.Gradient("#55bbd3", "#23508c", "#102442"), new Pen(Brush.Parse("#81b7ff"), 4), new(36, 539), 335, 275);
            var normal = colors.Select(Brush.Parse).ToArray();
            IBrush Paint(int part, int index) => index >= ship.Limits[part] ? Brushes.IndianRed : index >= display.Previous[part] ? DesktopTheme.Gold : normal[part];
            using var tilt = c.PushTransform(Matrix.CreateRotation(-.16, new Point(240, 155)));
            // Three longitudinal trusses. Each installed structural section contributes one cross-braced bay.
            for (int i = 0; i < Math.Min(39, (int)count[0]); i++)
            {
                int station = i / 3, lane = i % 3;
                double x = 64 + station * 27, y = 145 + (lane == 0 ? 0 : lane == 1 ? -23 : 23);
                var b = Paint(0, i);
                Box(shadow, x, y, 27, 20);
                Line(b, x, y, x + 27, y, 3);
                Line(b, x, y + 20, x + 27, y + 20, 3);
                Line(b, x, y, x + 27, y + 20, 2);
                Line(b, x, y + 20, x + 27, y, 2);
                Box(light, x, y, 3, 21);
            }
            for (int i = 0; i < Math.Min(8, (int)count[1]); i++)
            {
                double y = 155 + (i % 2 == 0 ? -1 : 1) * (16 + i / 2 * 30);
                var b = Paint(1, i);
                Line(steel, 58, y, 88, 155, 5);
                using var at = c.PushTransform(Matrix.CreateTranslation(29, y - 12));
                c.DrawGeometry(b, new Pen(shadow, 2), art.Nozzle!);
                Line(light, 3, 5, 25, 9, 2);
                c.DrawEllipse(shadow, new Pen(b, 2), new(0, 12), 5, 12);
                if (ship.Launched)
                {
                    c.DrawEllipse(Brushes.LightCyan, null, new(-13, 12), 16, 5);
                }
            }
            for (int i = 0; i < Math.Min(8, (int)count[2]); i++)
            {
                double x = 99 + i / 2 * 26, y = i % 2 == 0 ? 94 : 216;
                var b = Paint(2, i);
                Line(steel, x, y, x, 155, 6);
                Box(shadow, x - 12, y - 32, 25, 65, 11);
                Box(b, x - 11, y - 31, 21, 60, 10);
                Line(light, x - 6, y - 23, x - 6, y + 20, 3);
                foreach (int band in new[] { -14, 14 })
                {
                    Box(shadow, x - 11, y + band, 22, 4);
                }
            }
            for (int i = 0; i < Math.Min(4, (int)count[5]); i++)
            {
                double x = 220 + i / 2 * 64, y = i % 2 == 0 ? 19 : 216;
                Line(steel, x + 29, y + 36, x + 29, 155, 6);
                Box(steel, x, y, 58, 74);
                Box(Paint(5, i), x + 2, y + 2, 54, 70);
                for (int j = 1; j < 4; j++)
                {
                    Line(shadow, x + j * 14, y + 2, x + j * 14, y + 72, 2);
                }

                for (int j = 1; j < 7; j++)
                {
                    Line(shadow, x + 2, y + j * 10, x + 56, y + j * 10);
                }
            }
            for (int part = 3; part <= 4; part++)
            {
                for (int i = 0; i < Math.Min(4, (int)count[part]); i++)
                {
                    double x = part == 3 ? 424 : 371, y = 155 + (i % 2 == 0 ? -1 : 1) * (25 + i / 2 * 52);
                    var b = Paint(part, i);
                    Line(steel, x, y, 396, 155, 7);
                    if (part == 3)
                    {
                        Box(shadow, x - 27, y - 23, 54, 46, 14);
                        Box(b, x - 24, y - 21, 49, 38, 13);
                        Box(steel, x - 23, y + 8, 47, 7, 3);
                        for (int k = -1; k <= 1; k++)
                        {
                            Box(shadow, x + k * 12 - 4, y - 7, 8, 10, 2);
                        }
                    }
                    else
                    {
                        c.DrawEllipse(b, new Pen(shadow, 4), new(x, y), 20, 20);
                        c.DrawEllipse(shadow, new Pen(light, 2), new(x, y), 11, 11);
                        Line(b, x - 8, y, x + 8, y, 3);
                        Line(b, x, y - 8, x, y + 8, 3);
                    }
                }
            }
        }
    }
}
