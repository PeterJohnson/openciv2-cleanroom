using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>Decorative view of the current city. Uses only the already prepared report and disclosed art.</summary>
internal sealed class CityPanorama : Grid
{
    private readonly ScrollViewer viewport;
    private readonly Button done = new() { Content = "Return to city", Background = DesktopTheme.Gold, Foreground = DesktopTheme.Ink, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Action dismiss;
    internal double Offset => viewport.Offset.X;
    internal Button ReturnButton => done;

    internal CityPanorama(CityManagementReport report, RuleIconSource? icons, MapCityAppearance? appearance, Action dismiss, CityDisplayDetails? details = null)
    {
        this.dismiss = dismiss;
        Background = DesktopTheme.Ink;
        RowDefinitions = new("Auto,*,Auto");
        RowSpacing = 10;
        var title = new TextBlock
        {
            Text = $"{report.Name}   ·   Size {report.Size}",
            FontFamily = DesktopTheme.Display,
            FontSize = 24,
            Foreground = DesktopTheme.Gold,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        Children.Add(title);
        var canvas = icons is not null && CityArtwork.Available(icons, details) ? CityArtwork.Compose(report, icons, details) : DrawFallback(report, icons, appearance);
        double width = canvas.Width;
        var scene = new LayoutTransformControl { Child = canvas, VerticalAlignment = VerticalAlignment.Center };
        viewport = new ScrollViewer
        {
            Content = scene,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
        };
        CityOverview.Place(this, viewport, 0, 1);
        CityOverview.Place(this, done, 0, 2);
        AutomationProperties.SetAutomationId(done, "city-management.dismiss-view");
        done.Click += (_, _) => dismiss();
        viewport.SizeChanged += (_, _) =>
        {
            // Leave room for the horizontal scrollbar. Keep the skyline and captions together.
            var scale = Math.Clamp((viewport.Bounds.Height - 20) / canvas.Height, 0.5, 1);
            scene.LayoutTransform = new ScaleTransform(scale, scale);
            viewport.Offset = new(Math.Max(0, (width * scale - viewport.Bounds.Width) / 2), 0);
        };
        Loaded += (_, _) => done.Focus();
    }

    private static Canvas DrawFallback(CityManagementReport report, RuleIconSource? icons, MapCityAppearance? appearance)
    {
        double width = Math.Max(1280, 155 * report.Facilities.Count + 80);
        var canvas = new Canvas { Width = width, Height = 455 };
        canvas.Children.Add(new Landscape(report.Size) { Width = width, Height = 455 });
        var center = new RuleIconControl { Width = 336, Height = 252 };
        if (appearance is { } style)
        {
            center.Show(icons?.City(style), report.Name);
        }

        Canvas.SetLeft(center, width / 2 - 168);
        Canvas.SetTop(center, 78);
        canvas.Children.Add(center);
        for (int i = 0; i < report.Facilities.Count; i++)
        {
            var facility = report.Facilities[i];
            var art = new RuleIconControl { Width = 108, Height = 72, HorizontalAlignment = HorizontalAlignment.Center };
            art.Show(icons?.Building(facility.Item), facility.Name);
            var caption = new TextBlock
            {
                Text = facility.Name,
                Foreground = DesktopTheme.Cream,
                Background = DesktopTheme.Ink,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Padding = new(4, 2)
            };
            var block = new StackPanel { Width = 148, Children = { art, caption } };
            Canvas.SetLeft(block, width / 2 + 155 * (i - report.Facilities.Count / 2.0) + 4);
            Canvas.SetTop(block, 309);
            canvas.Children.Add(block);
        }
        return canvas;
    }

    internal bool Handle(Key key)
    {
        if (key is Key.Enter or Key.Space or Key.Escape)
        {
            dismiss();
        }
        else if (key is Key.Left or Key.Right)
        {
            viewport.Offset += new Vector(key == Key.Left ? -100 : 100, 0);
        }
        else
        {
            return false;
        }

        return true;
    }

    internal sealed class Landscape(int population) : Control
    {
        public override void Render(DrawingContext dc)
        {
            double width = Bounds.Width;
            dc.DrawRectangle(DesktopTheme.Gradient("#4076A4", "#F9B977", "#FAE2AB"), null, new Rect(0, 0, width, 230));
            dc.DrawEllipse(Brush.Parse("#FFFCC7"), null, new(width / 2 + 220, 105), 49, 49);
            for (int row = 0; row < 3; row++)
            {
                var hills = Brush.Parse(new[] { "#AB8682", "#667383", "#475F58" }[row]);
                for (int x = 0; x <= width + 60; x += 80)
                {
                    dc.DrawEllipse(hills, null, new(x, 213 + row * 18), 120, 64 + 24 * Math.Cos(x * .017 + row * 2));
                }
            }
            dc.DrawRectangle(DesktopTheme.Gradient("#6F8551", "#B09B58", "#5C633B"), null, new Rect(0, 222, width, 233));
            // Decorative skyline only. Vary spacing, scale and density without consulting game state or RNG.
            var shadow = Brush.Parse("#55352B31");
            var leaves = Brush.Parse("#284737");
            var light = Brush.Parse("#667E3B");
            var roof = Brush.Parse("#9D4530");
            var shade = Brush.Parse("#8D5940");
            var stone = Brush.Parse("#EBC88E");
            var plaster = Brush.Parse("#FFF0BF");
            var cap = Geometry.Parse("M-2,0 L4,-7 H18 L25,0 Z");
            for (int row = 0; row < 4; ++row)
            {
                double scale = .52 + .22 * row;
                for (int n = 0; n * 31 < width; n++)
                {
                    int variant = (n * 37 + row * 71 + n * n) % 59;
                    double x = n * 31 + 9 * Math.Cos(n * 3.7 + row * 8);
                    double y = 227 + 22 * row + 9 * Math.Sin(x * .029 + row * 5);
                    using var shift = dc.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y));
                    dc.DrawEllipse(shadow, null, new(8, 1), 19, 4);
                    if (population == 0 || variant >= Math.Min(50, 8 + population * 3))
                    {
                        double height = 9 + variant % 14;
                        dc.DrawRectangle(shade, null, new Rect(4, -12, 3, 13));
                        dc.DrawEllipse(leaves, null, new(5, -height), 7, height - 3);
                        dc.DrawEllipse(light, null, new(3, -height - 4), 4, height - 7);
                        continue;
                    }

                    int floors = 1 + variant % (population < 4 ? 2 : 3);
                    double h = floors * 10 + 4;
                    dc.DrawRectangle(variant % 2 == 0 ? stone : plaster, null, new Rect(0, -h, 22, h));
                    dc.DrawRectangle(shade, null, new Rect(16, -h, 6, h));
                    dc.DrawRectangle(DesktopTheme.Ink, null, new Rect(6, -8, 4, 8));
                    for (int k = 1; k < floors; k++)
                    {
                        dc.DrawRectangle(shade, null, new Rect(3, -10 * k - 7, 3, 5));
                        dc.DrawRectangle(shade, null, new Rect(10, -10 * k - 7, 3, 5));
                    }
                    using var top = dc.PushTransform(Matrix.CreateTranslation(0, -h));
                    dc.DrawGeometry(variant % 3 == 0 ? shade : roof, null, cap);
                }
            }
            dc.DrawRectangle(DesktopTheme.Gradient("#9B834F", "#302B30"), null, new Rect(0, 316, width, 139));
        }
    }
}
