using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace OpenCiv2.App;

internal static class DesktopTheme
{
    public static readonly IBrush Gold = Brush.Parse("#DDB878");
    public static readonly IBrush Cream = Brush.Parse("#FFF3D7");
    public static readonly IBrush Ink = Brush.Parse("#142237");
    public static readonly IBrush Highlight = Brush.Parse("#225F70");
    public static readonly FontFamily Display = new("DejaVu Serif, Georgia, serif");

    public static LinearGradientBrush Gradient(params string[] colors)
    {
        var brush = new LinearGradientBrush { StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative) };
        for (int i = 0; i < colors.Length; ++i)
        {
            brush.GradientStops.Add(new(Color.Parse(colors[i]), (double)i / (colors.Length - 1)));
        }

        return brush;
    }

    public static Border Frame(Control child, bool dark = false) => new()
    {
        BorderBrush = Brush.Parse("#352022"),
        BorderThickness = new(3),
        BoxShadow = BoxShadows.Parse("4 7 15 1 #770B101C"),
        Child = new Border
        {
            BorderBrush = Gradient("#FFF1B5", "#C88842", "#F1CA7F"),
            BorderThickness = new(3),
            Background = Gradient("#30475B", "#172838", "#0F1929"),
            Padding = new(5),
            Child = new Border
            {
                BorderBrush = Brush.Parse("#B5935F"),
                BorderThickness = new(1),
                Background = dark ? Brushes.Transparent : Brush.Parse("#F8EFD7"),
                Padding = new(16, 12),
                Child = child
            }
        }
    };

    public static void HighlightRows(Control element)
    {
        foreach (var state in new[] { ":pointerover", ":focus" })
        {
            element.Styles.Add(new Style(s => s.OfType<Button>().Class(state).Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>().Name("PART_ContentPresenter"))
            {
                Setters =
                {
                    new Setter(Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, Highlight),
                    new Setter(Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, Cream),
                    new Setter(Avalonia.Controls.Presenters.ContentPresenter.BorderBrushProperty, Gold)
                }
            });
        }
    }
}
