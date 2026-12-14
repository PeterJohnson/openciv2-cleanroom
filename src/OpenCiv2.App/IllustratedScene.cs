using Avalonia;
using Avalonia.Controls;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>Atlas layers in logical scene coordinates. Each layer owns its display bitmap.</summary>
internal sealed class IllustratedScene : Canvas
{
    internal RuleIconControl Place(RgbaImage image, string name, Rect bounds)
    {
        var icon = new RuleIconControl { Width = bounds.Width, Height = bounds.Height };
        icon.Show(image, name);
        SetLeft(icon, bounds.X);
        SetTop(icon, bounds.Y);
        Children.Add(icon);
        return icon;
    }
}
