using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class AdvisorView
{
    private Control UnitImage(Row row) => new Viewbox
    {
        Width = 60,
        Height = 44,
        Child = row.Art is { } art ? new RuleIllustrationView(icons, art, row.Name) : Text("?")
    };

    private Grid ForceLine(Row? row)
    {
        var losses = preparedRows[0].Comparison?.Losses;
        var grid = new Grid
        {
            ColumnSpacing = 5,
            ColumnDefinitions = new(losses is null ? "64,*,56,66,56,48,52,58,60,68" :
                "64,148," + string.Join(",", Enumerable.Repeat("*", losses.Count)))
        };
        void Label(int index, string name)
        {
            var label = Text(name, 13);
            label.FontWeight = row is null || index == 1 || index >= 8 ? FontWeight.Bold : FontWeight.Normal;
            label.Foreground = row is null ? DesktopTheme.Cream : DesktopTheme.Ink;
            label.TextAlignment = index == 1 ? TextAlignment.Left : TextAlignment.Center;
            label.VerticalAlignment = VerticalAlignment.Center;
            CityOverview.Place(grid, label, index, 0);
        }
        if (row is null)
        {
            Label(1, "Unit type");
            string[] headings = losses is null ? ["Attack", "Defense", "Move", "HP", "Fire", "Carry", "Active", "Planned"] : losses.Select(l => l.Name).ToArray();
            for (int i = 0; i < headings.Length; i++)
            { Label(i + 2, headings[i]); }
            return grid;
        }
        CityOverview.Place(grid, UnitImage(row), 0, 0);
        Label(1, row.Name);
        if (row.Unit is { } unit)
        {
            int[] stats = [unit.Attack, unit.Defense, unit.Movement, unit.HitPoints, unit.Firepower, unit.Capacity, unit.Owned, unit.InProduction];
            for (int i = 0; i < stats.Length; i++)
            {
                if (i < 5 || stats[i] != 0)
                {
                    Label(i + 2, Number(stats[i]));
                }
            }
            if (unit.Abilities.Count > 0)
            {
                grid.RowDefinitions = new("Auto,Auto");
                var detail = Text(string.Join("   ·   ", unit.Abilities.Select(Ability)), 13);
                Grid.SetColumnSpan(detail, 9);
                CityOverview.Place(grid, detail, 1, 1);
            }
        }
        else if (row.Comparison is { } comparison)
        {
            for (int i = 0; i < comparison.Losses.Count; i++)
            {
                int count = comparison.Losses[i].Count;
                if (count != 0)
                {
                    Label(i + 2, Number(count));
                }
            }
        }
        Identify(grid, row);
        return grid;
    }

    private Grid HistoryLine(CasualtyReport history, Row row, CasualtyRow casualty)
    {
        var line = new Grid { ColumnDefinitions = new("96,18,64,*,Auto"), ColumnSpacing = 8, MinHeight = 58 };
        var date = Text(casualty.DateText ?? Number(casualty.Year));
        date.VerticalAlignment = VerticalAlignment.Center;
        date.FontWeight = FontWeight.Bold;
        CityOverview.Place(line, date, 0, 0);
        CityOverview.Place(line, new Border { Width = 3, Background = DesktopTheme.Ink }, 1, 0);
        CityOverview.Place(line, new Border { Width = 14, Height = 14, CornerRadius = new(7), BorderThickness = new(2), BorderBrush = DesktopTheme.Ink, Background = DesktopTheme.Gold }, 1, 0);
        CityOverview.Place(line, UnitImage(row), 2, 0);
        var title = Text(row.Name, 16);
        title.FontWeight = FontWeight.Bold;
        CityOverview.Place(line, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title, Text($"{history.Heading.Civilization}   ·   Opponent   {casualty.OpponentName}") } }, 3, 0);
        if (locate is not null)
        {
            var position = casualty.Position;
            var button = new Button { Content = $"Locate   ({position.X}, {position.Y})", VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetAutomationId(button, "advisors.location." + row.Key);
            button.Click += (_, _) => { if (ReferenceEquals(Report, history)) { locate(position); } };
            CityOverview.Place(line, button, 4, 0);
        }
        Identify(line, row);
        return line;
    }

    private static void Identify(Grid grid, Row row)
    {
        AutomationProperties.SetName(grid, row.Name + " " + row.Detail);
        AutomationProperties.SetAutomationId(grid, "advisors.row." + row.Key);
    }
}
