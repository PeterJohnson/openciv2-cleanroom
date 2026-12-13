using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed class ScoreView : StackPanel
{
    private static TextBlock Label(string text, IBrush ink, double size = 15, bool bold = false) => new()
    {
        Text = text,
        Foreground = ink,
        FontSize = size,
        FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center
    };

    internal ScoreView(ScoreDisplay display, RuleIconSource? icons)
    {
        Spacing = 3;
        void Row(string name, string value, bool highlight = false, bool negative = false)
        {
            var ink = highlight ? DesktopTheme.Gold : DesktopTheme.Ink;
            var grid = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 12, Margin = new(10, 3) };
            var figure = Label(value, negative ? Brushes.Maroon : ink, highlight ? 18 : 15, true);
            Grid.SetColumn(figure, 1);
            grid.Children.Add(Label(name, ink, highlight ? 18 : 15, highlight));
            grid.Children.Add(figure);
            Children.Add(new Border { Child = grid, Background = highlight ? DesktopTheme.Ink : Children.Count % 2 == 0 ? Brush.Parse("#eadfc9") : DesktopTheme.Cream });
        }
        switch (display)
        {
            case ScoreDisplay.Chronicle(var author, var subject, var entries):
                Row(author, subject, true);
                foreach (var entry in entries)
                {
                    Row($"{entry.Rank}.   {entry.Name}", entry.Local ? "Your civilization" : "", entry.Local);
                }

                if (entries.Count == 0)
                {
                    Children.Add(Label("No known civilizations ranked.", DesktopTheme.Ink));
                }

                break;
            case ScoreDisplay.Components(var r, var rating):
                if (r.Scenario || r.Cheated)
                {
                    Row(r.Scenario ? "Scenario game" : "Standard game", r.Cheated ? "Cheated" : "");
                }

                void Points(string name, int value) => Row(name, value.ToString("N0"), negative: value < 0);
                if (r.Objective)
                {
                    Points("Objectives held", r.CivObjectives);
                    Points("Total objectives", r.TotalObjectives);
                    Points("Objective civilization", r.ObjectiveCivValue);
                    Row("Victory thresholds", $"{r.Thresholds[0]} decisive   ·   {r.Thresholds[1]} marginal");
                    Row("Defeat thresholds", $"{r.Thresholds[2]} marginal   ·   {r.Thresholds[3]} decisive");
                    Row("Outcome", r.ObjectiveOutcome switch
                    {
                        OpenCiv2.Core.ObjectiveOutcome.DecisiveVictory => "Decisive victory",
                        OpenCiv2.Core.ObjectiveOutcome.MarginalVictory => "Marginal victory",
                        OpenCiv2.Core.ObjectiveOutcome.MarginalDefeat => "Marginal defeat",
                        OpenCiv2.Core.ObjectiveOutcome.DecisiveDefeat => "Decisive defeat",
                        _ => "Draw"
                    });
                }
                else
                {
                    Points("Citizens", r.Citizens);
                    Points("Wonders", r.Wonders);
                    if (icons is not null && r.VisibleWonders.Count > 0)
                    {
                        var art = new WrapPanel();
                        foreach (int w in r.VisibleWonders)
                        {
                            art.Children.Add(new RuleIllustrationView(icons, new(RuleIllustrationKind.Building, w + 39), $"Wonder {w + 1}"));
                        }

                        Children.Add(art);
                    }
                    Points("Spaceship arrival", r.SpaceshipArrived);
                    Row("In flight   ·   Excluded from total", $"{r.SpaceshipInFlight} pending");
                    Points("Pollution", r.Pollution);
                    if (r.PeaceEligible)
                    {
                        Points("Peace", r.Peace);
                    }

                    Points("Future technologies", r.FutureTechs);
                    Points("Barbarians", r.BarbarianBonus);
                }
                Row(r.UsesConquest ? "Conquest bonus" : "Total score", r.Score.ToString("N0"), true);
                if (rating)
                {
                    Row("Civilization rating", $"{r.Rating}%", true);
                }

                break;
            case ScoreDisplay.Ladder(var ruler, var percent, var titles):
                Row(ruler, $"{percent}%", true);
                int half = titles.Count <= 12 ? titles.Count : (titles.Count + 1) / 2;
                var ladder = new Grid { ColumnDefinitions = new(titles.Count <= 12 ? "*" : "*,*"), ColumnSpacing = 6 };
                for (int start = 0; start < titles.Count; start += half)
                {
                    var column = new StackPanel { Spacing = 2 };
                    Grid.SetColumn(column, start / half);
                    ladder.Children.Add(column);
                    for (int j = start; j < Math.Min(titles.Count, start + half); j++)
                    {
                        int i = titles.Count - 1 - j;
                        bool achieved = j == 0;
                        column.Children.Add(new Border
                        {
                            Background = achieved ? DesktopTheme.Highlight : j % 2 == 0 ? Brush.Parse("#eadfc9") : DesktopTheme.Cream,
                            Padding = new(6, 4),
                            Child = Label($"{i + 1}.  {titles[i]}", achieved ? Brushes.White : DesktopTheme.Ink, 14, achieved)
                        });
                    }
                }
                Children.Add(ladder);
                break;
            case ScoreDisplay.Records(var records, var titlesByRank, var highlight):
                if (records.Count == 0)
                {
                    Children.Add(Label("No recorded games.", DesktopTheme.Ink));
                }

                for (int i = 0; i < records.Count; i++)
                {
                    var entry = records[i];
                    var stored = entry.Record;
                    string date = entry.Month is int month ? $"Month {month + 1}, year {entry.DisplayYear}" : $"{entry.DisplayYear} {(entry.BeforeChrist ? "BC" : "AD")}";
                    string difficulty = entry.ValidDifficulty ? ((Difficulty)entry.Difficulty).ToString() : "Difficulty unavailable";
                    string achievement = entry.Objectives ? $"{stored.Objectives} objectives" : $"{(long)stored.Population * 10000:N0} people";
                    string flags = (stored.Scenario != 0 ? "   ·   Scenario" : "") + (entry.Cheated ? "   ·   Cheated" : "");
                    bool current = entry.Rank == highlight;
                    Row($"{entry.Rank + 1}. {titlesByRank[i]}   ·   {entry.Civilization}", $"{stored.Rating}%", current);
                    Children.Add(Label($"{(current ? "Current game   ·   " : "")}{difficulty}   ·   {date}   ·   {achievement}   ·   Score {stored.Score}{flags}", DesktopTheme.Ink, 14));
                }
                break;
        }
    }
}
