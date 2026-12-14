using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class AdvisorView
{
    private static Border Band(string title)
    {
        var label = Text(title, 16);
        label.FontFamily = DesktopTheme.Display;
        label.Foreground = DesktopTheme.Gold;
        label.FontWeight = FontWeight.Bold;
        label.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border { Background = DesktopTheme.Ink, Padding = new(6, 3), Child = label };
    }

    private static Grid MetricLine(DemographicRow? metric)
    {
        var grid = new Grid { ColumnDefinitions = new("5*,5*,2*,7*"), ColumnSpacing = 6, Margin = new(6, 2) };
        string[] values = metric is null ? ["Measure", "Your civilization", "Rank", "Known leader"]
            : [Metric(metric.Metric), MetricValue(metric.Metric, metric.Value), metric.Rank.ToString(),
                metric.Leader is { } leader ? $"{leader.Name}  ·  {MetricValue(metric.Metric, leader.Value, true)}" : "—"];
        for (int i = 0; i < values.Length; i++)
        {
            var label = Text(values[i]);
            label.Foreground = metric is null ? DesktopTheme.Cream : DesktopTheme.Ink;
            if (metric is null || i == 2)
            {
                label.FontWeight = FontWeight.Bold;
            }

            if (i == 2)
            {
                label.HorizontalAlignment = HorizontalAlignment.Center;
            }

            Grid.SetColumn(label, i);
            grid.Children.Add(label);
        }
        return grid;
    }

    private Control CityPortrait(TopCityRow top, int rank, StackPanel details)
    {
        var city = top.City;
        var portrait = new StackPanel { Spacing = 1 };
        portrait.Children.Add(Band($"#{rank}  ·  {Number(top.Score)} pts"));
        portrait.Children.Add(new Viewbox
        {
            Width = 100,
            Height = 47,
            Child = new CityPanorama.Landscape(city.Size) { Width = 960, Height = 455, ClipToBounds = true }
        });
        details.Children.Add(CitizenSymbols(city));
        var wonders = new WrapPanel();
        for (int i = 0; i < top.Wonders.Count; i++)
        {
            int wonder = top.Wonders[i];
            string label = top.Names?.Wonders[i] ?? $"Wonder {wonder + 1}";
            var icon = new RuleIllustrationView(icons, new(RuleIllustrationKind.Building, wonder + 39), label);
            ToolTip.SetTip(icon, label);
            wonders.Children.Add(icon);
            wonders.Children.Add(new TextBlock { Text = label, Margin = new(2, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        }
        if (wonders.Children.Count > 0)
        {
            details.Children.Add(wonders);
        }

        return portrait;
    }
    private WrapPanel CitizenSymbols(CityAttitudeRow city)
    {
        var symbols = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        foreach (var (count, mood, name) in new[] { (city.Happy, 1, "happy"), (city.Ordinary, 0, "ordinary"), (city.Unhappy, -1, "unhappy") })
        {
            if (count <= 0)
            {
                continue;
            }

            var group = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 8, 0) };
            var face = CityOverview.Portrait(icons, mood, 0, 0, small: true);
            AutomationProperties.SetName(face, name);
            group.Children.Add(face);
            group.Children.Add(new TextBlock { Text = $"{count} {name}", VerticalAlignment = VerticalAlignment.Center });
            symbols.Children.Add(group);
        }
        foreach (var group in city.Specialists.GroupBy(x => x))
        {
            string role = group.Key switch { 1 => "entertainers", 2 => "tax collectors", 3 => "scientists", _ => "specialists" };
            if (group.Count() == 1)
            {
                role = role[..^1];
            }

            symbols.Children.Add(RuleIconControl.WithSymbol(Text($"{group.Count()} {role}  "), icons.Citizen(7 + group.Key, 0, small: true), role, 20));
        }
        return symbols;
    }
}
