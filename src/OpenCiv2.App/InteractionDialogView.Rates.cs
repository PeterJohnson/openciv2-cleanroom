using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class InteractionDialogView
{
    private void ShowRates(RateDisplay rates, string message)
    {
        title.Text = rates.Draft.LimitWarning
            ? $"Rates adjusted to the {rates.Draft.Cap * 10}% limit   ·   {rates.Government}"
            : $"Tax rates   ·   {rates.Government}";
        prompt.IsVisible = false;
        card.MinWidth = card.MaxWidth = 676;
        var draft = rates.Draft;
        var forecast = rates.Report.Preview;
        var split = draft.Selected;
        var holds = draft.Holds;
        bool overview = rates.Menu == 0;
        static TextBlock Label(string text, IBrush color, int size = 15) => new()
        {
            Text = text,
            FontSize = size,
            FontWeight = FontWeight.Bold,
            Foreground = color,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };

        var ledger = new Grid { ColumnDefinitions = new("*,*,*,*"), Background = DesktopTheme.Ink };
        void Amount(int column, string name, string value)
        {
            var row = new StackPanel { Margin = new(12, 7), Spacing = 2 };
            row.Children.Add(Label(name, DesktopTheme.Cream, 13));
            row.Children.Add(Label(value, DesktopTheme.Gold, 18));
            CityOverview.Place(ledger, row, column, 0);
        }
        Amount(0, "Income", $"{forecast.Tax} gold");
        Amount(1, "Upkeep", $"{forecast.Upkeep} gold");
        Amount(2, "Treasury change", $"{forecast.Tax - forecast.Upkeep:+0;-0;0} gold");
        Amount(3, "Discovery", rates.Report.DiscoveryTurns == 1 ? "1 turn" : $"{rates.Report.DiscoveryTurns} turns");
        choices.Children.Add(ledger);

        var table = new Grid
        {
            ColumnDefinitions = new(overview ? "90,*,56,60,190" : "90,*,56,60"),
            RowDefinitions = new("Auto,Auto,Auto"),
            ColumnSpacing = 6,
            RowSpacing = 4
        };
        void Meter(int row, string name, int amount, int held, string color)
        {
            var tint = Brush.Parse(color);
            string resource = row switch { 0 => "gold", 1 => "science", _ => "luxury" };
            CityOverview.Place(table, RuleIconControl.WithSymbol(Label(name, tint, 16), icons?.Artwork("economy/" + resource), name, 18), 0, row);
            var blocks = new Grid { ColumnSpacing = 2, Height = 22, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < 10; ++i)
            {
                blocks.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                CityOverview.Place(blocks, new Border
                {
                    Background = i < amount ? tint : i >= draft.Cap ? Brush.Parse("#AFA99B") : Brush.Parse("#ECE1CC"),
                    BorderBrush = i == draft.Cap - 1 ? DesktopTheme.Ink : null,
                    BorderThickness = new(0, 0, 2, 0)
                }, i, 0);
            }
            CityOverview.Place(table, blocks, 1, row);
            CityOverview.Place(table, Label($"{amount * 10}%", DesktopTheme.Ink, 17), 2, row);
            if (held != 0)
            {
                CityOverview.Place(table, Label("Held", DesktopTheme.Highlight), 3, row);
            }

            if (overview)
            {
                CityOverview.Place(table, buttons[row + 2], 4, row);
            }
        }
        Meter(0, "Tax", split.Tax, holds.Tax, "#965910");
        Meter(1, "Science", split.Science, holds.Science, "#156879");
        Meter(2, "Luxury", split.Luxury, holds.Luxury, "#83466C");
        choices.Children.Add(table);
        choices.Children.Add(Label($"Maximum {draft.Cap * 10}% per rate    ·    Research forecast {forecast.Science} per turn", DesktopTheme.Ink));

        if (overview)
        {
            var actions = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = 6 };
            CityOverview.Place(actions, buttons[5], 0, 0);
            CityOverview.Place(actions, buttons[1], 1, 0);
            choices.Children.Add(actions);
            initialReply = buttons[1];
        }
        else
        {
            string subject = rates.Menu switch { 2 => "tax", 3 => "science", _ => "luxury" };
            choices.Children.Add(Label(rates.Menu == 5 ? "Hold one rate while changing the others" : $"Choose {subject} · Other rates balance to 100%", DesktopTheme.Highlight));
            var options = new Grid { ColumnDefinitions = new("*,*,*,*"), RowSpacing = 4, ColumnSpacing = 5 };
            foreach (var (id, button) in buttons)
            {
                if (id % 4 == 0)
                {
                    options.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                }

                CityOverview.Place(options, button, id % 4, id / 4);
            }
            choices.Children.Add(options);
            int current = rates.Menu switch
            {
                2 => split.Tax,
                3 => split.Science,
                4 => split.Luxury,
                _ => holds.Tax != 0 ? 1 : holds.Science != 0 ? 2 : holds.Luxury != 0 ? 3 : 0
            };
            initialReply = buttons.GetValueOrDefault(current);
        }
        choices.Children.Add(new Expander { Header = "Full report and forecast details", Content = new TextBlock { Text = message + "\nForecast uses stored trade and the full cost of an advance. Applying changed rates recalculates city output.", TextWrapping = TextWrapping.Wrap } });
    }
}
