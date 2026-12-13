using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace OpenCiv2.App;

/// <summary>Scalable scenery adapted from the project's original docs/m5a-title.svg.
/// Drawn independently of installed content, the world renderer and gameplay RNG.</summary>
internal sealed class TitleLandscape : Control
{
    private readonly Dictionary<string, Geometry> paths = [];

    public override void Render(DrawingContext dc)
    {
        if (Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        void Shape(string color, string path, double stroke = 0)
        {
            if (!paths.TryGetValue(path, out var geometry))
            {
                paths[path] = geometry = Geometry.Parse(path);
            }

            var brush = Brush.Parse(color);
            dc.DrawGeometry(stroke == 0 ? brush : null, stroke == 0 ? null : new Pen(brush, stroke), geometry);
        }

        // Keep the sun round and the buildings upright at every client aspect.
        double height = Bounds.Height;
        double width = Bounds.Width;
        double scale = Math.Min(width / 1080, height / 720);
        double horizon = height * .71;
        double left = width * .19;
        double right = width * .81;
        dc.DrawRectangle(DesktopTheme.Gradient("#0E1B38", "#354F73", "#BC6862", "#FFE79E"), null, new Rect(0, 0, width, horizon));
        dc.DrawRectangle(DesktopTheme.Gradient("#CF896C", "#685D76", "#293D55", "#0D1B2E"), null, new Rect(0, horizon, width, height - horizon));
        for (int i = 1; i <= 123; i++)
        {
            var point = new Point(width * (i * .61803399 % 1), height * (.02 + .29 * (i * .372871 % 1)));
            double r = (i % 7 == 0 ? 1.3 : .7) * scale;
            dc.DrawEllipse(Brush.Parse("#AFFFE7BD"), null, point, r, r);
        }
        Point sun = new(left, horizon - 128 * scale);
        dc.DrawEllipse(new RadialGradientBrush
        {
            GradientStops = [new(Color.Parse("#FFFFEAAA"), 0), new(Color.Parse("#00FFC369"), 1)]
        }, null, sun, 240 * scale, 240 * scale);
        dc.DrawEllipse(Brush.Parse("#FFF2BE"), null, sun, 61 * scale, 61 * scale);
        using (dc.PushTransform(Matrix.CreateScale(width / 1080, scale) * Matrix.CreateTranslation(0, horizon)))
        {
            Shape("#88FFDCAC", "M0 -161l59-4 22 3 90 1-129 3z M151 -111l160-5 87 8z M778 -189l103-6 31 2 95 6z M884 -162l150-10 46 2v10z");
            Shape("#945860", "M0 -51l125-27 60 12 64-37 31 7 57-26 250 61 146-21 102-52 37 13 35-11 86 39 87 8V0H0z");
            Shape("#57435A", "M0 -26l115-18 50-38 92 32 74-16 325 46 88-63 51-9 47 24 99-36 63 14 76-39V0H0z");
            Shape("#172336", "M0 42l65 11 36 21 25 29 94 17 89 35 98 16 141 9 160-16 190-55 22-28 74-13 86-50v320H0z");
        }
        var glint = new Pen(Brush.Parse("#AAFFCC88"), 1.8 * scale);
        for (int i = 0; i < 33; i++)
        {
            double y = horizon + scale * (6 + i * 3.4);
            double x = sun.X + Math.Sin(i * 41) * scale * (24 + i);
            double dx = scale * (47 - i) * (.8 + .35 * Math.Cos(i));
            dc.DrawLine(glint, new(x - dx, y), new(x + dx, y));
        }
        void Tree(int x, int y, double size)
        {
            using var tree = dc.PushTransform(Matrix.CreateScale(size, size) * Matrix.CreateTranslation(x, y));
            Shape("#0E1B29", "M0 0q-15-12 0-93Q15-12 0 0 M-1-8h2V7h-2z");
        }
        using (dc.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(left - 207 * scale, horizon - 510 * scale)))
        {
            Shape("#28283D", "M-2000 418H0l42-16 139 4 16 23 32 9 28 32 36 9 27 12 52 11v18l-183-9-30 12-102 7-57 17H-2000z");
            for (int i = 0; i < 6; i++)
            {
                using var column = dc.PushTransform(Matrix.CreateTranslation(43 + 25 * i, 316));
                Shape("#372C3A", "M0 0h16v6h-3l1 68h2v5H0v-5h2L3 6H0z");
                Shape("#C47E53", "M11 6h2l1 68h-3z M0 0h16v2H0z");
            }
            Shape("#3B2E3B", "M32 304l82-36 82 36V316H32z M35 394h158v7H35z M27 401h176v9H27z M18 410h191v6H18z M9 417h205v5H9z");
            Shape("#DF9D62", "M32 304l82-36 82 36H32 M35 394h158 M27 401h176 M18 410h191 M48 417h166", 2);
            Tree(18, 431, 1.48);
            Tree(231, 462, .83);
            Tree(216, 459, .58);
            Tree(50, 612, 1.86);
            Tree(84, 612, 1.2);
        }
        using (dc.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(right - 875 * scale, horizon - 510 * scale)))
        {
            Shape("#1A293D", "M762 504l39-21h23v-24l22-16 30 11 34-29 16 8v-36h30v-9h51v-16l37-7 36-46H3000V517H759z");
            void Tower(int x, int y, double size)
            {
                using var tower = dc.PushTransform(Matrix.CreateScale(size, size) * Matrix.CreateTranslation(x, y));
                Shape("#1A293D", "M-14 0v-92h-3l5-5 12-42 12 42 5 5h-3V0z");
                Shape("#A65F47", "M-17-92l5-5 12-42-8 46v91h-6v-90z");
                Shape("#FFCE78", "M-4-84v10m7-10v10M-4-54v5", 3);
            }
            Tower(1012, 414, 1.34);
            Tower(952, 466, 1.1);
            Tower(886, 483, .78);
            Shape("#101E2C", "M810 523v-23h13v-10l28-6 20 7 29-19 16 3 34-20 30 9 17-25 46 6 37-41H3000V546H1080l-107-14z");
            Shape("#F2B261", "M835 500v5m13-5v5m45-11v5m10-5v5m37-23v8m9-8v8m16 13v7m37-42v8m9-8v8m28-12v7m-25 18v7", 4);
            Tree(1000, 600, 1.12);
            Tree(1027, 601, 1.6);
        }
        var trim = new Pen(DesktopTheme.Gold, 1);
        dc.DrawRectangle(null, trim, new Rect(11, 11, Math.Max(0, width - 22), Math.Max(0, height - 22)));
        foreach (var x in new[] { 11d, width - 11 })
        {
            foreach (var y in new[] { 11d, height - 11 })
            {
                using var corner = dc.PushTransform(Matrix.CreateScale(x == 11 ? 1 : -1, y == 11 ? 1 : -1) * Matrix.CreateTranslation(x, y));
                Shape("#EFC981", "M0 10h21V0 M0 21h10V0", 1.5);
                Shape("#EFC981", "M-6 0L0-6 6 0 0 6z");
            }
        }
    }
}
