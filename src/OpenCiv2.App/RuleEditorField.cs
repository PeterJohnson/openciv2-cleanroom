using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace OpenCiv2.App;

internal static class RuleEditorField
{
    internal static Grid Row(string caption, Control control)
    {
        var label = new TextBlock
        {
            Text = caption,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new(0, 3, 10, 3),
            TextWrapping = TextWrapping.Wrap,
            FontWeight = FontWeight.SemiBold
        };
        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(control, 1);
        return new Grid { ColumnDefinitions = new("2*,3*"), Children = { label, control } };
    }
}
