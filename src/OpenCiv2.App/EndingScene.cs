using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>Original illustrations for the four V08 outcomes. No game or presentation RNG.</summary>
internal sealed class EndingScene(EndingKind kind) : Control
{
    public override void Render(DrawingContext c)
    {
        using var clip = c.PushClip(new Rect(Bounds.Size));
        bool space = kind is EndingKind.Arrival or EndingKind.CompetingArrival;
        bool rival = kind == EndingKind.CompetingArrival;
        bool ruins = kind == EndingKind.Defeat;
        var night = Brush.Parse("#102339");
        var rock = Brush.Parse(space ? "#29516a" : "#72423b");
        var shade = Brush.Parse("#1a3042");
        var copper = Brush.Parse("#c97840");
        var gold = DesktopTheme.Gold;
        var ivory = DesktopTheme.Cream;
        void Box(IBrush brush, double x, double y, double w, double h) => c.DrawRectangle(brush, null, new Rect(x, y, w, h));
        void Oval(IBrush b, double x, double y, double w, double h) => c.DrawEllipse(b, null, new(x, y), w, h);
        void Ray(IBrush b, double x, double y, double u, double v, double width = 1) => c.DrawLine(new Pen(b, width), new(x, y), new(u, v));
        void Shape(IBrush b, params Point[] points)
        {
            var g = new StreamGeometry();
            using (var path = g.Open())
            {
                path.BeginFigure(points[0], true);
                foreach (var p in points.Skip(1))
                {
                    path.LineTo(p);
                }

                path.EndFigure(true);
            }
            c.DrawGeometry(b, null, g);
        }
        void Banner(int x, int y)
        {
            Ray(ivory, x, y, x, y + 68, 2);
            Shape(ruins ? rock : rival ? copper : gold, new(x, y), new(x + 18, y + 4), new(x + 42, y + 1), new(x + 35, y + 9), new(x + 42, y + 19), new(x + 20, y + 22), new(x, y + 16));
            Oval(night, x + 13, y + 10, 5, 5);
            Oval(ivory, x + 13, y + 10, 2, 2);
        }

        Box(space ? DesktopTheme.Gradient("#07142c", "#284775", rival ? "#e59164" : "#84dada") :
            DesktopTheme.Gradient(ruins ? "#3b2439" : "#354869", "#da7546", "#f5dba2"), 0, 0, 640, 172);
        if (space)
        {
            for (int i = 1; i < 96; i++)
            {
                Oval(i % 4 == 0 ? gold : ivory, (i * 129 + i * i * 7) % 640, i * i * 3 % 98, i % 13 == 0 ? 1.5 : .7, .7);
            }

            Oval(Brush.Parse("#ffb269"), 465, 54, 31, 31);
            Oval(ivory, 460, 50, 28, 28);
            Oval(gold, 520, 69, 12, 12);
            Oval(ivory, 520, 69, 10, 10);
            Oval(Brush.Parse("#0a2038"), 48, -29, 108, 92);
            c.DrawEllipse(null, new Pen(Brush.Parse("#84b6d9"), 3), new(48, -29), 108, 92);
            Ray(ivory, 285, 21, 244, 56, 2);
            Ray(gold, 277, 25, 243, 56);
            Oval(ivory, 244, 56, 3, 3);
        }
        else
        {
            Oval(gold, 451, 83, 63, 63);
            Oval(ivory, 451, 83, 54, 54);
            for (int i = 0; i < 22; i++)
            {
                Ray(rock, i * 111 % 600, 18 + i * 23 % 72, i * 111 % 600 + 30 + i % 6 * 9, 18 + i * 23 % 72, 1 + i % 3);
            }
        }
        Shape(rock, new(0, 57), new(55, 80), new(127, 53), new(217, 110), new(277, 65), new(367, 111), new(581, 76), new(640, 33), new(640, 172), new(0, 172));
        Shape(shade, new(0, 80), new(99, 103), new(165, 79), new(238, 115), new(370, 103), new(453, 125), new(640, 80), new(640, 172), new(0, 172));
        if (space)
        {
            for (int i = 0; i < 4; i++)
            {
                double x = 350 + i * 72, y = 133 - i % 2 * 11, r = 27 + i * 2;
                Oval(night, x, y, r + 3, r + 3);
                Oval(Brush.Parse("#92c6cf"), x, y, r, r);
                for (int j = -2; j <= 2; j++)
                {
                    Ray(rock, x, y - r, x + j * 13, y, 2);
                }

                Box(night, x - r - 4, y - 5, 2 * r + 8, 16);
                for (int j = -2; j <= 2; j++)
                {
                    Box(gold, x + 10 * j - 2, y - 1, 5, 4);
                }
            }
            Banner(299, 66);
            foreach (int direction in new[] { -1, 1 })
            {
                Ray(ivory, 172 + direction * 24, 96, 172 + direction * 54, 145, 5);
                Box(night, 164 + direction * 54, 141, 17, 6);
                Ray(copper, 172, 100, 172 + direction * 46, 123, 4);
            }
            Shape(ivory, new(135, 96), new(142, 57), new(158, 39), new(188, 39), new(205, 58), new(210, 96));
            Shape(copper, new(188, 39), new(205, 58), new(210, 96), new(191, 96));
            Box(night, 130, 94, 85, 10);
            Box(gold, 136, 87, 72, 7);
            for (int j = 0; j < 4; j++)
            {
                Box(night, 148 + 13 * j, 58, 10, 14);
            }

            Box(rock, 154, 104, 35, 18);
            Ray(ivory, 161, 39, 161, 23, 2);
            Oval(gold, 161, 23, 3, 3);
        }
        else
        {
            for (int i = 0; i < 35; i++)
            {
                double x = i * 19, h = 10 + i * 31 % 41;
                Box(night, x, 147 - h, 18, h);
                for (int j = 0; j < 3; j++)
                {
                    Box(i % 3 == 0 ? copper : gold, x + 4 + j * 4, 151 - h, 2, 5);
                }

                if (ruins && i % 5 == 0)
                {
                    Shape(copper, new(x, 150 - h), new(x + 5, 114 - h), new(x + 9, 132 - h), new(x + 14, 120 - h), new(x + 15, 150 - h));
                    Oval(gold, x + 6, 143 - h, 4, 7);
                }
            }
            for (int i = 0; i < 6; i++)
            {
                int x = 138 + 42 * i, y = ruins ? 51 + i * 41 % 72 : 56;
                Box(rock, x, y, 23, 144 - y);
                Box(copper, x, y, 8, 144 - y);
                Box(gold, x, y, 3, 144 - y);
                Box(rock, x - 5, y - 6, 33, 8);
                Box(ivory, x - 5, y - 6, 33, 2);
            }
            if (!ruins)
            {
                Shape(copper, new(111, 44), new(255, 6), new(399, 44));
                Shape(rock, new(136, 42), new(255, 14), new(377, 42));
                Box(ivory, 111, 44, 288, 6);
                Oval(gold, 255, 32, 11, 11);
                Banner(485, 30);
                Banner(560, 48);
            }
            else
            {
                Shape(rock, new(99, 137), new(376, 65), new(379, 80), new(108, 154));
                Ray(gold, 99, 137, 376, 65, 3);
            }
            Box(rock, 116, 135, 279, 10);
            Box(copper, 105, 145, 298, 8);
        }
        Shape(night, new(0, 131), new(140, 147), new(298, 144), new(383, 153), new(542, 142), new(640, 121), new(640, 172), new(0, 172));
        for (int i = 0; i < 36; i++)
        {
            Box(rock, i * 73 % 640, 150 + i * 13 % 21, 2 + i % 13, 2);
        }

        Box(gold, 0, 170, 640, 2);
    }
}
