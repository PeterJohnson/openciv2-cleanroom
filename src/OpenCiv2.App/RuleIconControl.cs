using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>Owned RGBA icon with explicit replacement and detached bitmap disposal.</summary>
internal sealed class RuleIconControl : Control
{
    private RgbaImage? image;
    private WriteableBitmap? bitmap;
    internal RgbaImage? Pixels => image;
    internal RuleIconControl() { Width = 72; Height = 40; HorizontalAlignment = HorizontalAlignment.Left; }
    internal void Show(RgbaImage? value, string name)
    {
        AutomationProperties.SetName(this, name + " icon");
        IsVisible = value is not null;
        if (ReferenceEquals(image, value))
        { return; }
        image = value;
        bitmap?.Dispose();
        bitmap = null;
        InvalidateVisual();
    }
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (image is null)
        { return; }
        bitmap ??= BitmapFor(image);
        context.DrawImage(bitmap, new Rect(Bounds.Size));
    }
    internal static WriteableBitmap BitmapFor(RgbaImage image)
    {
        var bitmap = new WriteableBitmap(new(image.Width, image.Height), new(96, 96), PixelFormat.Rgba8888, AlphaFormat.Unpremul);
        using var buffer = bitmap.Lock();
        byte[] bytes = image.Pixels.ToArray();
        for (int row = 0; row < image.Height; row++)
        { Marshal.Copy(bytes, row * image.Width * 4, buffer.Address + row * buffer.RowBytes, image.Width * 4); }
        return bitmap;
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    { bitmap?.Dispose(); bitmap = null; base.OnDetachedFromVisualTree(e); }
    internal static RuleIconControl Picture(RgbaImage? image, string name, double width, double height)
    {
        var result = new RuleIconControl { Width = width, Height = height, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        result.Show(image, name);
        return result;
    }

    internal static Control WithSymbol(Control label, RgbaImage? image, string name, int size = 16)
    {
        if (image is null)
        { return label; }
        var symbol = Picture(image, name, size, size);
        symbol.Margin = new(0, 0, 4, 0);
        return new DockPanel { Children = { symbol, label } };
    }
    internal static Control Row(string text, RgbaImage? image, string id)
    {
        var icon = new RuleIconControl();
        icon.Show(image, text);
        AutomationProperties.SetAutomationId(icon, id);
        var label = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(label, 1);
        return new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 8, Children = { icon, label } };
    }
}
