using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Original cutaway of the private P09 room. Choice numbers are the owner's interaction values.</summary>
internal sealed class ThroneScene(ThronePresentation snapshot) : Control
{
    private static readonly string[] features = ["Arch", "Floor", "Runner", "Masonry", "Standard", "Columns", "Seat", "Canopy"];
    private static readonly string[] ornaments = ["Steps", "Sunburst", "Balustrade", "Crown", "Laurels", "Urns", "Lamps"];
    internal static string NameOf(int id) => id >= 100 ? ornaments[id - 100] : features[id];
    private int selected = -1;
    internal void Highlight(int id)
    {
        selected = id;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        using var clip = context.PushClip(new Rect(Bounds.Size));
        using var scale = context.PushTransform(Matrix.CreateScale(Bounds.Width / 640, Bounds.Height / 440));
        var level = snapshot.Room.Pieces;
        var complete = level.All(n => n >= 4);
        bool Has(int i) => complete && snapshot.Room.Overlays[i];
        const string bronze = "#98532c", gold = "#f5c776", light = "#fff0ae", shade = "#331d27";
        string[] stone = ["#50393b", "#825744", "#97745a", "#ba8760", "#dfbf8d"];
        string[] cloth = ["#6a4533", "#7f3032", "#ae3439", "#146475", "#183456"];
        void Box(IBrush fill, double x, double y, double w, double h) => context.DrawRectangle(fill, null, new(x, y, w, h));
        void Block(string color, double x, double y, double w, double h) => Box(Brush.Parse(color), x, y, w, h);
        void Line(string color, double x, double y, double u, double v, double width = 2) =>
            context.DrawLine(new Pen(Brush.Parse(color), width), new(x, y), new(u, v));
        void Disc(string color, double x, double y, double r) => context.DrawEllipse(Brush.Parse(color), null, new(x, y), r, r);
        void Shape(string color, params Point[] points)
        {
            var path = new StreamGeometry();
            using (var g = path.Open())
            {
                g.BeginFigure(points[0], true);
                foreach (var p in points.Skip(1))
                {
                    g.LineTo(p);
                }

                g.EndFigure(true);
            }
            context.DrawGeometry(Brush.Parse(color), null, path);
        }
        void Jewel(double x, double y, double r)
        {
            Shape(gold, new(x, y - r), new(x + r, y), new(x, y + r), new(x - r, y));
            Shape(bronze, new(x, y - r / 2), new(x + r / 2, y), new(x, y + r / 2), new(x - r / 2, y));
        }

        // Sunset visible through the central arch.
        Box(DesktopTheme.Gradient("#292649", "#ba6e61", "#ffcc73", "#51303a"), 0, 0, 640, 295);
        Disc("#ffe696", 245, 161, 41);
        Shape("#a9594b", new(100, 240), new(260, 174), new(344, 210), new(430, 126), new(520, 205), new(520, 300), new(100, 300));
        Shape("#54344a", new(100, 195), new(254, 237), new(376, 196), new(540, 224), new(540, 300), new(100, 300));
        for (int i = 0; i < 12; i++)
        {
            double y = 245 - i * 13 % 41;
            Block("#33293a", 173 + 26 * i, y, 24, 300 - y);
            Block(gold, 180 + 26 * i, y + 9, 3, 7);
        }
        int walls = level[3], arch = level[0], floor = level[1];
        foreach (int x in new[] { 0, 460 })
        {
            Block(shade, x, 0, 180, 296);
            for (int y = 0; y < 296; y += 37)
            {
                for (int i = 0; i < 3; i++)
                {
                    Block(stone[walls], x + i * 60, y, 58, 35);
                }
            }

            if (walls > 1)
            {
                for (int y = 50; y < 280; y += 68)
                {
                    Jewel(x + 90, y, 12);
                }
            }
        }
        for (int i = 0; i < 16; i++)
        {
            Point Arc(int k, double r) => new(320 + r * Math.Cos(k * Math.PI / 16), 154 - r * Math.Sin(k * Math.PI / 16));
            Shape(i % 2 == 0 ? stone[arch] : stone[walls], Arc(i, 139), Arc(i + 1, 139), Arc(i + 1, 225), Arc(i, 225));
            if (arch > 0)
            {
                Shape(i % 2 == 0 ? stone[arch] : bronze, Arc(i, 140), Arc(i + 1, 140), Arc(i + 1, 149 + arch * 4), Arc(i, 149 + arch * 4));
                Line(shade, Arc(i, 140).X, Arc(i, 140).Y, Arc(i, 149 + arch * 4).X, Arc(i, 149 + arch * 4).Y);
            }
            Line(arch > 1 ? gold : shade, Arc(i, 139).X, Arc(i, 139).Y, Arc(i + 1, 139).X, Arc(i + 1, 139).Y, 3 + arch);
        }
        if (arch > 0)
        {
            foreach (int x in new[] { 166, 460 })
            {
                Block(shade, x - 2, 154, 19, 141);
                Block(stone[arch], x, 154, 14, 141);
                Block(bronze, x - 5, 148, 24, 12);
                Block(gold, x - 5, 149, 24, 2);
            }
            Jewel(320, 29, 10 + arch * 3);
        }
        Box(DesktopTheme.Gradient(stone[floor], shade), 0, 295, 640, 145);
        if (floor > 0)
        {
            for (int i = -8; i <= 8; i++)
            {
                Line(shade, 320 + i * 52, 295, 320 + i * 103, 440);
            }

            foreach (int y in new[] { 302, 323, 352, 391, 438 })
            {
                Line(floor > 2 ? gold : shade, 0, y, 640, y);
            }
        }
        if (Has(2))
        {
            for (int x = 0; x < 640; x += 24)
            {
                Block(bronze, x, 246, 10, 52);
                Block(gold, x, 245, 24, 6);
            }
        }

        int banner = level[4];
        if (banner > 0)
        {
            int b = 28 + banner * 8;
            Shape(cloth[banner], new(320 - b, 37), new(320 + b, 37), new(320 + b, 133), new(320, 172), new(320 - b, 133));
            Line(gold, 240, 37, 400, 37, 6);
            Jewel(320, 92, 12 + 4 * banner);
        }
        if (Has(1))
        {
            for (int i = 0; i < 18; i++)
            {
                double a = i * Math.PI / 9;
                Line(light, 320 + 31 * Math.Cos(a), 92 + 31 * Math.Sin(a), 320 + 43 * Math.Cos(a), 92 + 43 * Math.Sin(a));
            }
        }

        foreach (int x in new[] { 0, 640 })
        {
            int d = x == 0 ? 1 : -1, columns = level[5], canopy = level[7];
            if (columns > 0)
            {
                foreach (int pos in new[] { 32, 152 })
                {
                    int c = x + d * pos;
                    Block(shade, c - 24, 0, 48, 310);
                    Block(stone[columns], c - 20, 0, 35, 297);
                    for (int k = -15; k <= 12; k += 9)
                    {
                        Block(columns > 2 ? light : stone[0], c + k, 0, 3, 291);
                    }

                    foreach (int y in new[] { 24, 282, 294 })
                    {
                        Block(columns == 4 ? gold : bronze, c - 29, y, 58, 10);
                    }
                }
            }

            if (canopy > 0)
            {
                Shape(cloth[canopy], new(x, 0), new(320, 0), new(x + d * 130, 90), new(x + d * 65, 197), new(x + d * 96, 366), new(x, 402));
                for (int k = 0; k < 3; k++)
                {
                    Line("#600f1324", x + d * (66 + k * 66), 0, x + d * (20 + k * 18), 193, 11);
                }

                Line(gold, x, 197, x + d * 65, 197, 8);
            }
            if (Has(5))
            {
                Disc(bronze, x + 111 * d, 277, 27);
                Block(gold, x + 111 * d - 20, 249, 40, 7);
            }
            if (Has(6))
            {
                Line(gold, x + d * 65, 325, x + d * 65, 170, 7);
                Disc("#55ffcb68", x + d * 65, 149, 42);
                Disc(light, x + d * 65, 149, 16);
            }
            if (Has(4))
            {
                for (int i = 0; i < 8; i++)
                {
                    Disc("#649447", x + d * (201 + 8 * Math.Sin(i)), 305 - i * 7, 9);
                }
            }
        }
        if (Has(0))
        {
            for (int i = 0; i < 3; i++)
            {
                Block(bronze, 160 - i * 30, 300 + 12 * i, 320 + 60 * i, 12);
                Block(gold, 160 - i * 30, 300 + 12 * i, 320 + 60 * i, 4);
            }
        }

        int rug = level[2];
        if (rug > 0)
        {
            Shape(cloth[rug], new(271, 303), new(369, 303), new(444, 440), new(196, 440));
            foreach (int d in new[] { -1, 1 })
            {
                Line(gold, 320 + d * 46, 305, 320 + d * 111, 440, 4);
            }

            if (rug > 1)
            {
                for (int i = 0; i < 4; i++)
                {
                    Jewel(320, 330 + 28 * i, 7 + i * 3);
                }
            }
        }
        int seat = level[6];
        context.DrawEllipse(Brush.Parse("#680f0b16"), null, new(320, 310), 101, 15);
        if (seat > 0)
        {
            int top = 250 - seat * 25;
            Block(bronze, 273, top, 94, 270 - top);
            Block(cloth[seat], 279, top + 6, 82, 264 - top);
            if (seat > 1)
            {
                Jewel(320, top + 27, 18);
            }

            if (Has(3))
            {
                Shape(gold, new(294, 150), new(287, 119), new(308, 136), new(320, 112), new(332, 136), new(353, 119), new(346, 150));
            }
        }
        foreach (int x in new[] { 260, 362 })
        {
            Block(seat > 2 ? gold : bronze, x, seat == 0 ? 269 : 234, 18, seat == 0 ? 46 : 81);
            if (seat > 0)
            {
                Disc(gold, x + 9, 232, 12);
            }
        }
        Block(shade, 256, 268, 128, 20);
        Block(seat > 0 ? gold : stone[1], 256, 266, 128, 9);
        if (selected >= 0)
        {
            Point[] centers = [new(207,78),new(138,382),new(320,386),new(94,121),new(320,91),new(487,173),new(320,249),new(585,55),
                new(467,326),new(320,92),new(420,261),new(320,130),new(205,280),new(529,279),new(575,149)];
            var p = centers[selected >= 100 ? selected - 92 : selected];
            context.DrawEllipse(Brush.Parse("#44ffdc61"), new Pen(Brush.Parse(shade), 7), p, 29, 29);
            context.DrawEllipse(null, new Pen(Brush.Parse(light), 4), p, 29, 29);
        }
    }
}
