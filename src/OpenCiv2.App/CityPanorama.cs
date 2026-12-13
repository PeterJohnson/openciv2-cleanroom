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

    internal CityPanorama(CityManagementReport report, RuleIconSource? icons, MapCityAppearance? appearance, Action dismiss)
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
            for (int row = 0; row < 3; row++)
            {
                double y = 238 + row * 34;
                for (int x = 0; x < width; x += 46)
                {
                    int variant = (x * 37 + row * 71) % 19;
                    if (population == 0 || variant > population + 5)
                    {
                        dc.DrawEllipse(Brush.Parse("#274839"), null, new(x, y - 9), 8, 18);
                        continue;
                    }
                    double h = 17 + variant * 1.7;
                    dc.DrawRectangle(Brush.Parse("#E6BC81"), null, new Rect(x, y - h, 34, h));
                    dc.DrawRectangle(Brush.Parse("#A27655"), null, new Rect(x + 24, y - h, 10, h));
                    dc.DrawRectangle(Brush.Parse("#873F31"), null, new Rect(x - 2, y - h - 6, 38, 8));
                    for (int k = 0; k < 3; k++)
                    {
                        dc.DrawRectangle(DesktopTheme.Ink, null, new Rect(x + 3 + 7 * k, y - h + 6, 4, 8));
                    }
                }
            }
            dc.DrawRectangle(DesktopTheme.Gradient("#9B834F", "#302B30"), null, new Rect(0, 316, width, 139));
        }
    }
}
