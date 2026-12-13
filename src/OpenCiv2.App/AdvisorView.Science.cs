using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class AdvisorView
{
    private readonly Border researchMeter = new() { IsVisible = false };

    private void ShowScience(ScienceAdvisorReport report)
    {
        var label = Text(report.ResearchName is { } name ? $"{name}   ·   {Number(report.Progress)} / {Number(report.Cost)} beakers" : $"No current research   ·   {Number(report.Progress)} / {Number(report.Cost)} beakers", 16);
        label.FontWeight = FontWeight.Bold;
        label.Foreground = DesktopTheme.Gold;
        var display = new StackPanel { Spacing = 3, Children = { label } };
        if (report.Research.HasValue && report.Cost > 0)
        {
            var progress = new ProgressBar { Height = 10, Maximum = report.Cost, Value = Math.Clamp(report.Progress, 0, report.Cost), Background = DesktopTheme.Cream, Foreground = DesktopTheme.Gold };
            AutomationProperties.SetName(progress, label.Text);
            display.Children.Add(progress);
        }
        var summaryText = Text($"Per turn   {Number(report.Science)} beakers\nEstimated turns   {Optional(report.ResearchTurns)}");
        summaryText.Foreground = DesktopTheme.Cream;
        var header = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12 };
        CityOverview.Place(header, display, 0, 0);
        CityOverview.Place(header, summaryText, 1, 0);
        researchMeter.Background = DesktopTheme.Ink;
        researchMeter.Padding = new(12, 6);
        researchMeter.Child = header;
        researchMeter.IsVisible = true;
        summary.Text = "Choose an advance for Civilopedia help. Gold marks your first discoveries.";
    }

    private void KnownAdvances(ScienceAdvisorReport science)
    {
        foreach (var group in VisibleRows.Chunk(3))
        {
            var strip = new Grid { ColumnDefinitions = new("*,*,*"), ColumnSpacing = 5, Margin = new(0, 0, 14, 3) };
            int column = 0;
            foreach (var row in group)
            {
                var subject = row.Reference!;
                var entry = science.Advances.First(a => a.Advance == subject.Slot);
                var name = Text(row.Name);
                name.FontWeight = FontWeight.Bold;

                string area = entry.Category switch { 0 => "Military", 1 => "Economic", 2 => "Social", 3 => "Academic", 4 => "Applied", _ => $"Category {entry.Category}" };
                string era = entry.Epoch switch { 0 => "Ancient", 1 => "Renaissance", 2 => "Industrial", 3 => "Modern", _ => $"Era {entry.Epoch}" };
                string detail = area + " · " + era;
                var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, Text(detail, 12) } };
                var panel = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 6 };
                if (row.Art is { } icon)
                {
                    CityOverview.Place(panel, new Viewbox { Width = 52, Height = 32, Child = new RuleIllustrationView(icons, icon, row.Name) }, 0, 0);
                }

                CityOverview.Place(panel, words, 1, 0);
                var open = new Button
                {
                    Content = panel,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new(6, 3),
                    MinHeight = 54,
                    Background = entry.FirstDiscoverer ? DesktopTheme.Gold : Brush.Parse("#FFFAED")
                };
                AutomationProperties.SetName(open, $"{row.Name}. {row.Detail} {detail}. Open in Civilopedia.");
                AutomationProperties.SetAutomationId(open, "advisors.reference." + row.Key);
                open.Click += (_, _) => { if (ReferenceEquals(Report, science)) { reference(subject); } };
                CityOverview.Place(strip, open, column++, 0);
            }
            rows.Children.Add(strip);
        }
    }
}
