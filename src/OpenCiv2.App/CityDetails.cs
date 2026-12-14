using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.App.Map;
using OpenCiv2.Contracts;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal static class CityDetails
{
    internal static Control Happiness(CityManagementReport city, CityDisplayDetails? prepared, RuleIconSource? icons)
    {
        if (prepared is null)
        {
            return new TextBlock { Text = "Refresh the city to see the effects on citizen moods.", TextWrapping = TextWrapping.Wrap };
        }
        var content = new StackPanel { Spacing = 4 };
        string[] stages = ["Population", "Luxuries", "Buildings", "Military", "Wonders"];
        foreach (var stage in prepared.Mood.Where(s => s.Display))
        {
            var row = new Grid { ColumnDefinitions = new("95,*"), RowDefinitions = new("Auto,Auto"), Background = Brush.Parse("#FFF9EB") };
            var caption = new TextBlock { Text = stages[stage.Stage], FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center };
            CityOverview.Place(row, caption, 0, 0);
            var faces = new WrapPanel();
            int workers = Math.Max(0, city.Size - city.Citizens.Specialists.Count);
            for (int i = 0; i < workers; i++)
            {
                int mood = i < stage.Happy ? 1 : i < workers - stage.Unhappy ? 0 : i < workers - stage.Excess ? -1 : -2;
                faces.Children.Add(CityOverview.Portrait(icons, mood, i, prepared.CitizenStyle, small: true));
            }
            foreach (int role in city.Citizens.Specialists)
            {
                if (icons?.Citizen(7 + role, prepared.CitizenStyle, small: true) is not { } portrait)
                { continue; }
                var image = new RuleIconControl { Width = 15, Height = 26 };
                image.Show(portrait, role switch { 1 => "Entertainer", 2 => "Tax collector", _ => "Scientist" });
                faces.Children.Add(image);
            }
            CityOverview.Place(row, faces, 1, 0);
            CityOverview.Place(row, new TextBlock
            {
                Text = $"{stage.Happy} happy   {Math.Max(0, stage.Unhappy - stage.Excess)} unhappy   {stage.Excess} very unhappy",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12
            }, 1, 1);
            content.Children.Add(row);
        }
        return content;
    }

    internal static Control SupportMap(MapControl map, CityManagementReport city)
    {
        var key = new TextBlock
        {
            Text = "Gold ring   " + city.Name + "     •     White dots   Supported units",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13
        };
        var layer = new SupportLayer(map, city);
        AutomationProperties.SetName(layer, string.Join(", ", city.SupportedUnits.Select(u => $"{u.Name} at {u.Position.X}, {u.Position.Y}")));
        DockPanel.SetDock(key, Dock.Top);
        return new DockPanel { Children = { key, layer } };
    }

    private sealed class SupportLayer(MapControl map, CityManagementReport city) : Control
    {
        private readonly MapScene? scene = map.Scene;
        public override void Render(DrawingContext dc)
        {
            if (scene is null || !ReferenceEquals(map.Scene, scene))
            {
                return;
            }

            map.DrawSupport(dc, Bounds.Size);
            var box = MapOverviewGeometry.Inner(scene.Map, Bounds.Width, Bounds.Height);
            Point Position(MapPoint point)
            {
                var p = MapOverviewGeometry.CenterOf(scene.Map, box, point);
                return new(p.X, p.Y);
            }
            foreach (var unit in city.SupportedUnits)
            {
                if (scene.Contains(unit.Position) && scene.InRegion(unit.Position))
                {
                    dc.DrawEllipse(Brushes.White, new Pen(DesktopTheme.Ink, 1), Position(unit.Position), 3, 3);
                }
            }

            dc.DrawEllipse(null, new Pen(DesktopTheme.Gold, 2), Position(city.Position), 6, 6);
        }
    }
}
