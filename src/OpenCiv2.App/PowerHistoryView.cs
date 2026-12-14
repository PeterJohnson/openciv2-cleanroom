using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>Read-only plot and accessible exact values from a prepared session report.</summary>
internal sealed class PowerHistoryView : StackPanel
{
    private static readonly string[] Colors = ["#555555", "#775b34", "#275aa0", "#26734b", "#a13337", "#724c99", "#8a650e", "#15747c"];
    private PowerHistoryReport? shown;
    public PowerHistoryView() { Spacing = 8; IsVisible = false; }
    public void Show(PowerHistoryReport? report, Func<int, string?>? calendar = null)
    {
        if (ReferenceEquals(report, shown))
        { return; }
        shown = report;
        Children.Clear();
        IsVisible = report is not null;
        if (report is null)
        { return; }
        if (report.Dates.Count == 0)
        {
            return;
        }
        var dates = report.Dates.Select(d => calendar?.Invoke(d.Year) ?? Date(report, d.Year)).ToArray();
        Children.Add(new Plot(report, dates) { Height = 235, MinWidth = 250 });
        var legend = new WrapPanel();
        Children.Add(legend);
        foreach (var series in report.Series)
        {
            legend.Children.Add(new TextBlock { Margin = new(6, 2), FontWeight = FontWeight.Bold, Text = $"● {series.Name} ({series.Civilization})", Foreground = Brush.Parse(Colors[series.Civilization]) });
        }
        var lines = new List<string> { "Turn · Date · " + string.Join(" · ", report.Series.Select(s => s.Name)) };
        for (int i = 0; i < report.Dates.Count; ++i)
        {
            var date = report.Dates[i];
            lines.Add($"{date.Turn} · {dates[i]} · " + string.Join(" · ", report.Series.Select(s => s.Values[i])));
        }
        Children.Add(new Expander { Header = "History values", Content = new TextBlock { Text = string.Join("\n", lines), TextWrapping = TextWrapping.Wrap } });
        AutomationProperties.SetName(this, "Power history chart with exact values");
    }
    private static string Date(PowerHistoryReport report, int value) => report.Monthly
        ? $"{(value > 0 ? value % 12 + 1 : 12 + value % 12)}/{Math.Abs(value / 12)}" : $"{Math.Abs(value)} {(value < 0 ? "BC" : "AD")}";
    private sealed class Plot(PowerHistoryReport report, string[] dates) : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            Rect plot = new(32, 8, Math.Max(1, Bounds.Width - 42), Math.Max(1, Bounds.Height - 40));
            context.DrawRectangle(Brush.Parse("#fffdf5"), new Pen(Brush.Parse("#b9ad92")), plot);
            void Label(string value, double x, double y) => context.DrawText(new FormattedText(value,
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(FontFamily.Default), 11, Brushes.Black), new(x, y));
            var grid = new Pen(Brush.Parse("#d5ccb8"));
            for (int i = 1; i < 4; i++)
            {
                double y = plot.Bottom - plot.Height * i / 4;
                context.DrawLine(grid, new(plot.Left, y), new(plot.Right, y));
                Label((report.Maximum * i / 4d).ToString("0", CultureInfo.InvariantCulture), 0, y - 6);
            }
            if (report.Dates.Count >= 6)
            {
                for (int i = 1; i < 4; i++)
                {
                    int index = (report.Dates.Count - 1) * i / 4;
                    double x = plot.Left + plot.Width * index / (report.Dates.Count - 1);
                    context.DrawLine(grid, new(x, plot.Top), new(x, plot.Bottom));
                    Label(dates[index], x - 23, plot.Bottom + 5);
                }
            }
            Label(report.Maximum.ToString(CultureInfo.InvariantCulture), 0, plot.Top);
            Label("0", 10, plot.Bottom - 12);
            if (report.Dates.Count == 0)
            { return; }
            Label(dates[0], plot.Left, plot.Bottom + 5);
            if (report.Dates.Count > 1)
            { Label(dates[^1], plot.Right - 70, plot.Bottom + 5); }
            foreach (var series in report.Series)
            {
                var pen = new Pen(Brush.Parse(Colors[series.Civilization]), 2);
                Point? previous = null;
                for (int i = 0; i < series.Values.Count; ++i)
                {
                    Point point = new(plot.Left + plot.Width * i / Math.Max(1, report.Dates.Count - 1), plot.Bottom - plot.Height * series.Values[i] / report.Maximum);
                    if (previous is { } old)
                    { context.DrawLine(pen, old, point); }
                    if (i == 0 || i == series.Values.Count - 1 || report.Dates.Count <= 24)
                    { context.DrawEllipse(pen.Brush, null, point, 2, 2); }
                    previous = point;
                }
            }
        }
    }
}
