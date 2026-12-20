using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using OpenCiv2.App.Map;
using OpenCiv2.Contracts;
using OpenCiv2.MapRendering;

namespace OpenCiv2.App;

/// <summary>City-relative buttons over a second camera on the player's filtered scene.
/// Each target keeps its C02 index, including across a cylindrical seam.</summary>
internal sealed class CityWorkMap : Panel
{
    private sealed class Terrain(CityWorkMap owner) : Control
    {
        public override void Render(DrawingContext context) => owner.Paint(context);
    }
    private readonly Terrain terrain;
    private WriteableBitmap? landscape;
    private (Size Size, double Scale, double WorldZoom) landscapeLayout;
    private readonly RuleIconSource? icons;
    private readonly Dictionary<string, WriteableBitmap> symbols = [];
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        foreach (var bitmap in symbols.Values)
        { bitmap.Dispose(); }
        symbols.Clear();
        landscape?.Dispose();
        landscape = null;
        base.OnDetachedFromVisualTree(e);
    }
    private readonly MapControl map;
    private readonly MapScene scene;
    private readonly CityManagementReport report;
    private readonly Dictionary<int, (Button Button, CityTileInfo Tile, int X, int Y)> cells = [];
    private readonly TextBlock detail;
    private MapCamera camera;
    private StreamGeometry? clip;
    private double half;
    internal int Current { get; private set; } = 20;

    internal CityWorkMap(MapControl map, MapScene scene, CityManagementReport report, TextBlock detail, RuleIconSource? icons,
        Func<CityTileInfo, Button> create, int initialTile)
    {
        this.icons = icons;
        terrain = new(this) { IsHitTestVisible = false };
        Children.Add(terrain);
        this.map = map;
        this.scene = scene;
        this.report = report;
        this.detail = detail;
        ClipToBounds = true;
        AutomationProperties.SetName(this, "City work area");
        foreach (var tile in report.Tiles)
        {
            if (!scene.Contains(tile.Position) || !scene.InRegion(tile.Position))
            {
                continue;
            }

            int dx = tile.Position.X - report.Position.X;
            if (!scene.Map.Flat)
            {
                int width = scene.Map.Width;
                dx = MapCamera.CanonicalX(dx + width / 2, width) - width / 2;
            }
            int dy = tile.Position.Y - report.Position.Y;
            var button = create(tile);
            button.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            button.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch;
            button.MinHeight = button.MinWidth = 0;
            button.Margin = button.Padding = button.BorderThickness = new(0);
            button.Background = Brushes.Transparent;
            button.Template = new Avalonia.Controls.Templates.FuncControlTemplate<Button>((_, _) =>
                new Border { Background = Brushes.Transparent });
            button.FocusAdorner = null;
            button.GotFocus += (_, _) => Select(tile.Index);
            button.PointerEntered += (_, _) => Select(tile.Index);
            button.KeyDown += (_, e) => Navigate(tile.Index, e);
            string text = Describe(tile);
            AutomationProperties.SetName(button, text);
            AutomationProperties.SetHelpText(button, text + "\n" + MapInspection.Describe(scene, new(tile.Position, MapPickKind.Tile)));
            cells.Add(tile.Index, (button, tile, dx, dy));
            Children.Add(button);
        }
        Select(cells.ContainsKey(initialTile) ? initialTile : 20);
    }

    private string Describe(CityTileInfo tile)
    {
        string action = tile.Index == 20 ? "Center · Auto-assign" : tile.Worked ? "Worked" : tile.Available ? "Available" : "Blocked";
        string terrain = MapInspection.Describe(scene, new(tile.Position, MapPickKind.Tile)).Split(" · ")[0];
        string yields = tile.Food is null ? "Unknown yields" :
            $"{(tile.Worked || tile.Index == 20 ? "Collected" : "Potential")} · {tile.Food} food  {tile.Shields} {(tile.Shields == 1 ? "shield" : "shields")}  {tile.Trade} trade";
        return $"{action} · {terrain}\n{yields}";
    }

    private void Select(int index)
    {
        if (!cells.TryGetValue(index, out var cell))
        {
            return;
        }

        Current = index;
        detail.Text = Describe(cell.Tile);
        terrain.InvalidateVisual();
    }

    private void Navigate(int from, KeyEventArgs e)
    {
        var (dx, dy) = e.Key switch
        {
            Key.Left => (-2, 0),
            Key.Right => (2, 0),
            Key.Up => (0, -2),
            Key.Down => (0, 2),
            Key.Home => (-1, -1),
            Key.PageUp => (1, -1),
            Key.End => (-1, 1),
            Key.PageDown => (1, 1),
            _ => (0, 0)
        };
        if ((dx, dy) == (0, 0))
        {
            return;
        }

        e.Handled = true;
        var origin = cells[from];
        foreach (var cell in cells.Values)
        {
            if (cell.X == origin.X + dx && cell.Y == origin.Y + dy)
            {
                cell.Button.Focus(NavigationMethod.Directional);
            }
        }
    }

    private static void Diamond(StreamGeometryContext path, double x, double y, double radius)
    {
        path.BeginFigure(new(x - radius, y), true);
        path.LineTo(new(x, y - radius / 2));
        path.LineTo(new(x + radius, y));
        path.LineTo(new(x, y + radius / 2));
        path.EndFigure(true);
    }

    protected override Size ArrangeOverride(Size size)
    {
        half = Math.Min(size.Width / 8, size.Height / 4);
        camera = new(size.Width / 2 - report.Position.X * half, size.Height / 2 - report.Position.Y * half / 2, half / MapCamera.HalfWidth);
        terrain.Arrange(new Rect(size));
        clip = new();
        using var path = clip.Open();
        var shape = new StreamGeometry();
        using (var diamond = shape.Open())
        {
            Diamond(diamond, half, half / 2, half);
        }

        foreach (var (button, tile, x, y) in cells.Values)
        {
            var point = new Point(size.Width / 2 + x * half, size.Height / 2 + y * half / 2);
            Diamond(path, point.X, point.Y, half);
            button.Clip = shape;
            button.Arrange(new Rect(point.X - half, point.Y - half / 2, 2 * half, half));
        }
        return size;
    }

    private void Paint(DrawingContext context)
    {
        if (clip is null || half < 1 || map.Scene?.Map.Identity != scene.Map.Identity)
        { return; }

        double scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        if ((landscape is null || landscapeLayout != (Bounds.Size, scale, map.Camera.Zoom)) && ReferenceEquals(map.Scene, scene))
        {
            landscape?.Dispose();
            landscape = map.CityTerrain(camera, Bounds.Size, scale);
            landscapeLayout = (Bounds.Size, scale, map.Camera.Zoom);
        }
        if (landscape is null)
        { return; }
        using (context.PushGeometryClip(clip))
        {
            context.DrawImage(landscape, new Rect(Bounds.Size));
        }
        foreach (var (button, tile, _, _) in cells.Values)
        {
            bool selected = tile.Index == Current;
            bool blocked = !tile.Available && !tile.Worked;
            bool worked = tile.Worked || tile.Index == 20;
            var color = selected ? Brushes.White : worked ? DesktopTheme.Gold : Brush.Parse("#88425054");
            using (context.PushTransform(Matrix.CreateTranslation(button.Bounds.X, button.Bounds.Y)))
            {
                context.DrawGeometry(blocked ? Brush.Parse("#77102030") : null, new Pen(color, selected ? 2.5 : 1), button.Clip!);
            }
        }
        // Draw the markers above every tile border, including adjacent tiles.
        foreach (var (button, tile, _, _) in cells.Values)
        {
            if (tile.Worked || tile.Index == 20)
            {
                DrawYields(context, tile, button.Bounds.Center, half);
            }
            else
            {
                // Leave the center of a resource or neighboring city visible.
                var center = button.Bounds.Center + new Vector(0, half * .22);
                bool blocked = !tile.Available;
                context.DrawEllipse(DesktopTheme.Ink, new Pen(DesktopTheme.Cream, 1), center, 5, 5);
                var pen = new Pen(blocked ? Brushes.Coral : Brushes.LightGreen, 1.5);
                context.DrawLine(pen, new(center.X - 3, center.Y), new(center.X + 3, center.Y));
                if (!blocked)
                {
                    context.DrawLine(pen, new(center.X, center.Y - 3), new(center.X, center.Y + 3));
                }
            }
        }
    }

    private void DrawYields(DrawingContext context, CityTileInfo tile, Point center, double half)
    {
        var food = Number(tile.Food);
        var production = Number(tile.Shields);
        var trade = Number(tile.Trade);
        const double icon = 13, gap = 2, padding = 2;
        double width = 2 * padding + 2 * gap + 3 * (icon + 1) + food.Width + production.Width + trade.Width;

        // Adjacent rows are half a tile high. Give every row the same offset
        // so even the center label clears the workers immediately below it.
        double scale = Math.Min(1.2, Math.Min(half / 40, half * 1.65 / width));
        using var offset = context.PushTransform(Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation(center.X, center.Y + half * .14));
        context.DrawRectangle(Brush.Parse("#E111202E"), null, new Rect(-width / 2, -9, width, 18), 4, 4);
        double x = -width / 2 + padding;
        Draw("food", food);
        Draw("production", production);
        Draw("trade", trade);

        static FormattedText Number(int? value) => new(value?.ToString() ?? "?", System.Globalization.CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, Typeface.Default, 12, Brushes.White);

        void Draw(string role, FormattedText number)
        {
            if (!symbols.TryGetValue(role, out var image) && icons?.Artwork("economy/" + role) is { } pixels)
            {
                symbols.Add(role, image = RuleIconControl.BitmapFor(pixels));
            }
            if (image is not null)
            {
                context.DrawImage(image, new Rect(x, -icon / 2, icon, icon));
            }
            else
            {
                using var position = context.PushTransform(Matrix.CreateTranslation(x + icon / 2, 0));
                switch (role)
                {
                    case "food":
                        context.DrawEllipse(Brushes.LightGreen, null, new(0, 1), 5, 5);
                        context.DrawLine(new Pen(Brushes.YellowGreen, 2), new(0, -2), new(3, -6));
                        break;
                    case "production":
                        context.DrawGeometry(Brushes.LightSkyBlue, null, Shield);
                        break;
                    case "trade":
                        context.DrawEllipse(DesktopTheme.Gold, new Pen(Brushes.Khaki, 1), default, 5, 5);
                        break;
                }
            }
            x += icon + 1;
            context.DrawText(number, new(x, -number.Height / 2));
            x += number.Width + gap;
        }
    }

    private static readonly Geometry Shield = Geometry.Parse("M-5,-5 H5 V0 Q5,4 0,6 Q-5,4 -5,0 Z");
}
