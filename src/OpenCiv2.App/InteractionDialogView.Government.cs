using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class InteractionDialogView
{
    private void ShowGovernment(GovernmentDisplay display, InteractionSpec spec)
    {
        card.MinWidth = card.MaxWidth = 540;
        title.Text = display.Keep is null ? "Form a government" :
            display.Proposed is null ? "Revolution" : "New government available";
        static TextBlock Text(string text, IBrush color, int size = 15) => new()
        {
            Text = text,
            Foreground = color,
            FontSize = size,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        var banner = new StackPanel { Spacing = 4 };
        banner.Children.Add(Text($"Current government   ·   {display.Current}", DesktopTheme.Gold, 18));
        if (display.Proposed is { } proposed)
        {
            banner.Children.Add(Text($"New option   ·   {proposed}", DesktopTheme.Gold, 18));
        }
        banner.Children.Add(Text(display.Keep is null ?
            "Choose a form of government, then review your tax rates. The limit applies to each rate." :
            $"A revolution begins {display.Anarchy} immediately. You choose a government later.",
            DesktopTheme.Cream));
        choices.Children.Add(new Border { Background = DesktopTheme.Ink, Padding = new(12, 8), Child = banner });
        if (display.Keep is { } keep)
        {
            initialReply = buttons[keep];
            choices.Children.Add(buttons[keep]);
            choices.Children.Add(buttons[1 - keep]);
            return;
        }

        foreach (var option in spec.Options)
        {
            int id = option.Value;
            var row = new Grid { ColumnDefinitions = new("*,90,72"), ColumnSpacing = 8 };
            CityOverview.Place(row, buttons[id], 0, 0);
            CityOverview.Place(row, Text($"{CivilizationRates.Maximum((Government)id) * 10}% limit", DesktopTheme.Ink), 1, 0);
            var help = new Button { Content = "Help", HorizontalAlignment = HorizontalAlignment.Stretch };
            Avalonia.Automation.AutomationProperties.SetName(help, $"Help for {option.Label}");
            CityOverview.Place(row, help, 2, 0);
            choices.Children.Add(row);
            var note = Text((Government)id switch
            {
                Government.Anarchy => "A transitional government. No tax review follows this choice.",
                Government.Despotism => "The army can impose martial law. Highly productive land yields less.",
                Government.Monarchy => $"Martial law helps keep order. Free unit support per city: {display.MonarchySupport}.",
                Government.Communism => "Corruption is uniform across cities. Military units enforce martial law.",
                Government.Fundamentalism => $"Unhappiness disappears. Research penalty: {display.ScienceLoss}%.",
                Government.Republic => "Trade increases. Military units away from home can cause unrest.",
                Government.Democracy => "No corruption. Military deployments can cause unrest and persistent disorder can bring down the government.",
                _ => option.Label
            }, DesktopTheme.Ink);
            note.IsVisible = false;
            note.Margin = new(10, 0, 12, 4);
            choices.Children.Add(note);
            help.Click += (_, _) =>
            {
                note.IsVisible = !note.IsVisible;
                help.Content = note.IsVisible ? "Hide" : "Help";
                if (note.IsVisible)
                {
                    note.BringIntoView();
                }
            };
        }
        initialReply = buttons.Values.FirstOrDefault();
    }
}
