using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal static class CityOverview
{
    public static Border Panel(string heading, Control content)
    {
        var caption = new TextBlock
        {
            Text = heading,
            FontWeight = FontWeight.Bold,
            FontFamily = DesktopTheme.Display,
            FontSize = 15,
            Foreground = DesktopTheme.Cream,
            Background = DesktopTheme.Highlight,
            Padding = new(7, 3),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        DockPanel.SetDock(caption, Dock.Top);
        return new Border
        {
            BorderThickness = new(1),
            BorderBrush = DesktopTheme.Gold,
            Background = Brush.Parse("#FFF6DF"),
            Child = new DockPanel { Children = { caption, content } }
        };
    }

    public static void Place(Grid grid, Control control, int col, int row, int span = 1)
    {
        Grid.SetColumn(control, col);
        Grid.SetRow(control, row);
        Grid.SetColumnSpan(control, span);
        grid.Children.Add(control);
    }

    public static Control Balance(CityManagementReport report, RuleIconSource? icons = null)
    {
        var values = report.Resources;
        var grid = new Grid { RowDefinitions = new("*,*,*,*,*,*,*,*,*,*"), ColumnDefinitions = new("*,Auto"), Margin = new(7, 3) };
        void Row(int row, string label, string value, bool bold = false)
        {
            var style = bold ? FontWeight.Bold : FontWeight.Normal;
            Control caption = new TextBlock { Text = label, FontWeight = style, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
            var role = row switch { 0 => "food", 3 => "production", 6 => "trade", 8 => "gold", 9 => "science", _ => null };
            if (row == 8)
            { caption = RuleIconControl.WithSymbol(caption, icons?.Artwork("economy/luxury"), "Luxury", 14); }
            Place(grid, role is null ? caption : RuleIconControl.WithSymbol(caption, icons?.Artwork("economy/" + role), role, 14), 0, row);
            Place(grid, new TextBlock
            {
                Text = value,
                FontWeight = style,
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            }, 1, row);
        }
        Row(0, "Food", $"{values.Food}", true);
        Row(1, "Eaten", $"{values.FoodRequired}");
        Row(2, "Surplus", Signed(values.Food - values.FoodRequired), true);
        Row(3, "Shields", $"{values.Shields}", true);
        Row(4, "Support / waste", $"{values.ShieldSupport} / {values.ShieldWaste}");
        Row(5, "Net shields", Signed(values.Shields - values.ShieldSupport), true);
        Row(6, "Trade", $"{values.Trade}", true);
        Row(7, "Corruption", $"{values.Corruption}");
        Row(8, "Tax / luxury", $"{values.Tax} / {values.Luxury}");
        Row(9, "Science", $"{values.Science}", true);
        return Panel("City output", grid);
    }

    private static string Signed(int amount) => amount.ToString("+0;-0;0");

    public static Control Stocks(CityManagementReport report, RuleIconSource? icons, Control actions)
    {
        var r = report.Resources;
        var p = report.Production;
        int surplus = r.Food - r.FoodRequired;
        var food = new StackPanel { Margin = new(7, 4), Spacing = 3 };
        var build = new StackPanel { Margin = new(7, 3), Spacing = 3 };
        void Stock(StackPanel panel, int value, int capacity, string color, string text)
        {
            panel.Children.Add(new ProgressBar
            {
                Value = Math.Max(0, value),
                Maximum = Math.Max(1, capacity),
                Height = 10,
                Foreground = Brush.Parse(color),
                Background = Brush.Parse("#D4CAAC")
            });
            string resource = panel == food ? "food" : "production";
            panel.Children.Add(RuleIconControl.WithSymbol(new TextBlock { Text = $"{value}/{capacity}   {text}", FontSize = 13, FontWeight = FontWeight.Bold }, icons?.Artwork("economy/" + resource), resource, 15));
        }
        Stock(food, report.FoodStock, r.FoodCapacity, "#53843F", surplus switch
        {
            < 0 => $"Shortage {surplus}",
            > 0 => $"Growth +{surplus}",
            _ => "Stable"
        });
        var art = new RuleIconControl { Height = 42, Width = 60 };
        art.Show(p.Item >= 0 ? icons?.Unit(p.Item) : icons?.Building(-p.Item), p.Name);
        DockPanel.SetDock(art, Dock.Left);
        var name = new TextBlock
        {
            Text = p.Name,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 15,
            FontWeight = FontWeight.Bold,
            MaxLines = 2,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        ToolTip.SetTip(name, p.Name);
        build.Children.Add(new DockPanel { Children = { art, name } });
        Stock(build, p.Stock, p.Cost, "#376CA2", ProductionDisplay.Turns(p.Turns));
        build.Children.Add(actions);
        var grid = new Grid { RowDefinitions = new("Auto,*"), RowSpacing = 4 };
        Place(grid, Panel("Food storage", food), 0, 0);
        Place(grid, Panel(p.Automated ? "Production · Auto" : "Production", build), 0, 1);
        return grid;
    }

    internal static Control Portrait(RuleIconSource? icons, int mood, int index, int style, bool small = false)
    {
        int kind = 2 * (1 - mood) + (index & 1);
        if (icons?.Citizen(kind, style, small) is not { } art)
        { return new Face(mood) { Width = 26, Height = 28 }; }
        var image = new RuleIconControl { Width = small ? 15 : 26, Height = small ? 26 : 28 };
        image.Show(art, mood switch { 1 => "Happy", 0 => "Content", -1 => "Unhappy", _ => "Very unhappy" });
        return image;
    }

    internal sealed class Face(int mood) : Control
    {
        public override void Render(DrawingContext dc)
        {
            var brush = Brush.Parse(mood switch { 1 => "#FFCD63", 0 => "#DBC598", -1 => "#F39762", _ => "#D77366" });
            var pen = new Pen(DesktopTheme.Ink, 1.5);
            dc.DrawEllipse(brush, pen, new(13, 14), 11, 11);
            foreach (int eye in new[] { 9, 17 })
            {
                dc.DrawEllipse(DesktopTheme.Ink, null, new(eye, 12), 1.5, 1.8);
            }

            dc.DrawGeometry(null, pen, Geometry.Parse(mood switch
            {
                1 => "M7 16Q13 24 19 16",
                0 => "M8 18H18",
                -1 => "M8 20Q13 13 18 20",
                _ => "M7 20Q13 12 19 20 M6 7L11 10 M20 7L15 10"
            }));
        }
    }
}
