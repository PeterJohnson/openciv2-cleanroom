using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class AdvisorView
{
    private readonly Border columns = new() { Background = DesktopTheme.Ink, IsVisible = false, Padding = new(8, 4, 22, 4) };
    private Grid DomesticLine(Row? row)
    {
        bool header = row is null;
        var grid = new Grid
        {
            ColumnSpacing = 5,
            ColumnDefinitions = new(Kind switch
            {
                AdvisorKind.CityStatus => "1.1*,58,64,58,1.6*,106",
                AdvisorKind.Attitudes => "*,72,126,2.1*,106",
                _ => "1.8*,90,90,90,90,106"
            })
        };
        void Label(int column, string label, bool warning = false)
        {
            var value = Text(label);
            value.FontWeight = header || column == 0 || warning ? FontWeight.Bold : FontWeight.Normal;
            value.Foreground = header ? DesktopTheme.Cream : warning ? Brush.Parse("#962F1B") : DesktopTheme.Ink;
            value.TextAlignment = column == 0 ? TextAlignment.Left : TextAlignment.Center;
            value.VerticalAlignment = VerticalAlignment.Center;
            CityOverview.Place(grid, value, column, 0);
        }
        if (header)
        {
            string[] headings = Kind switch
            {
                AdvisorKind.CityStatus => ["City", "Food", "Shields", "Trade", "Production"],
                AdvisorKind.Attitudes => ["City", "Size", "Mood", "Citizens"],
                _ => ["City or building", "Tax", "Science", "Count", "Upkeep"]
            };
            for (int i = 0; i < headings.Length; ++i)
            {
                Label(i, headings[i]);
            }

            return grid;
        }

        var selected = row!;
        string name = selected.Name;
        if (selected.City is { } cityTarget && sameNames.Contains(selected.Name))
        {
            name += $"  ·  #{cityTarget.Slot.Value + 1}";
        }

        if (selected.TradeCity?.Disorder == true)
        {
            name += " · Disorder";
        }

        Label(0, name, selected.TradeCity?.Disorder == true);
        if (selected.Status is { } cityStatus)
        {
            Label(1, Number(cityStatus.Food), cityStatus.Food < 0);
            Label(2, Number(cityStatus.Shields), cityStatus.Shields < 0);
            Label(3, Number(cityStatus.Trade));
            var build = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 5 };
            if (selected.Art is { } icon)
            {
                CityOverview.Place(build, new Viewbox { Width = 46, Height = 34, Child = new RuleIllustrationView(icons, icon, cityStatus.ProductionName) }, 0, 0);
            }

            var detail = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            detail.Children.Add(Text($"{cityStatus.ProductionName}  {Number(cityStatus.ShieldStock)}/{Number(cityStatus.ShieldCost)}", 13));
            if (cityStatus.ShieldCost > 0)
            {
                detail.Children.Add(new ProgressBar { Maximum = cityStatus.ShieldCost, Value = Math.Clamp(cityStatus.ShieldStock, 0, cityStatus.ShieldCost), Height = 7, Foreground = DesktopTheme.Highlight });
            }

            CityOverview.Place(build, detail, 1, 0);
            CityOverview.Place(grid, build, 4, 0);
        }
        if (selected.Mood is { } attitude)
        {
            Label(1, Number(attitude.Size));
            Label(2, attitude.Attitude == CityAttitude.Unhappy ? "Unrest" : attitude.Attitude.ToString(), attitude.Attitude == CityAttitude.Unhappy);
            CityOverview.Place(grid, CitizenSymbols(attitude), 3, 0);
        }
        if (selected.TradeCity is { } tax)
        {
            Label(1, Optional(tax.Tax));
            Label(2, Optional(tax.Science));
        }
        if (selected.Building is { } building)
        {
            Label(3, Number(building.Count));
            Label(4, Number(building.Upkeep));
            if (selected.Art is { } icon)
            {
                CityOverview.Place(grid, new Viewbox { Width = 46, Height = 34, Child = new RuleIllustrationView(icons, icon, name) }, 5, 0);
            }
        }
        if (selected.City is { } target)
        {
            var report = Report;
            var open = new Button { Content = "Open city…", VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetAutomationId(open, "advisors.city." + selected.Key);
            AutomationProperties.SetName(open, "Open " + name);
            open.Click += (_, _) => { if (ReferenceEquals(Report, report)) { city(target); } };
            CityOverview.Place(grid, open, grid.ColumnDefinitions.Count - 1, 0);
        }
        AutomationProperties.SetName(grid, name + " " + selected.Detail);
        AutomationProperties.SetAutomationId(grid, "advisors.row." + selected.Key);
        return grid;
    }
    private readonly HashSet<string> sameNames = new(StringComparer.OrdinalIgnoreCase);
}
