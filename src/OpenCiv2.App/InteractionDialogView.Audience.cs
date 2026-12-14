using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

internal sealed partial class InteractionDialogView
{
    private void ShowAudience(DialogIdentity identity, AudienceDisplay audience, string question)
    {
        title.Text = audience.Heading + "   ·   " + audience.Actor + "   /   " + audience.Nation;
        card.MinWidth = card.MaxWidth = 686;
        prompt.IsVisible = false;
        choices.Children.Add(AudienceHeader(icons, audience));
        var words = new StackPanel { Spacing = 5 };
        if (audience.Statement.Length != 0)
        {
            // A long greeting must never push the actual terms below the fold.
            var history = Words(audience.Statement, 14, DesktopTheme.Ink);
            history.LineHeight = 18;
            words.Children.Add(new ScrollViewer { Content = history, MaxHeight = 3 * history.LineHeight });
        }

        var statement = Words(question, 16, DesktopTheme.Ink);
        statement.FontWeight = FontWeight.Bold;
        statement.LineHeight = 21;
        words.Children.Add(new ScrollViewer { Content = statement, MaxHeight = 4 * statement.LineHeight });
        choices.Children.Add(new Border { Padding = new(10, 6), Background = Brush.Parse("#F2E6CB"), Child = words });
        if (audience.Advances.Count > 0)
        {
            var subjects = new WrapPanel();
            foreach (var advance in audience.Advances)
            {
                var help = new Button { Content = "About " + advance.Label, Margin = new(2) };
                AutomationProperties.SetAutomationId(help, "dialog.about." + advance.Value);
                help.Click += (_, _) => ReferenceRequested?.Invoke(identity, new(EncyclopediaSubjectKind.Advance, advance.Value));
                subjects.Children.Add(help);
            }
            choices.Children.Add(subjects);
        }
        int width = buttons.Count <= 2 ? buttons.Count : 3;
        var replies = new Grid { ColumnDefinitions = new(string.Join(",", Enumerable.Repeat("*", width))), RowSpacing = 5, ColumnSpacing = 6 };
        int index = 0;
        foreach (var button in buttons.OrderBy(item => audience.Menu && item.Key == 0).Select(item => item.Value))
        {
            if (index % width == 0)
            {
                replies.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            CityOverview.Place(replies, button, index % width, index / width);
            index++;
        }
        choices.Children.Add(new ScrollViewer { Content = replies, MaxHeight = 212 });
        // Focus the noncommittal reply, even when the visual order puts End last.
        // Opening treaties can encode acceptance as zero. The explicit choice order puts refusal first.
        initialReply = buttons.Values.First();
    }

    internal static Grid AudienceHeader(RuleIconSource? icons, AudienceDisplay audience)
    {
        var panel = new Grid { ColumnDefinitions = new("78,*,145"), ColumnSpacing = 8, Background = DesktopTheme.Ink };
        Control seal = icons?.Leader(audience.Portrait) is { } portrait
            ? RuleIconControl.Picture(portrait, audience.Ruler, 64, 78)
            : new ConquestRoll.Cameo(audience.Portrait) { Width = 72, Height = 78 };
        AutomationProperties.SetName(seal, audience.Ruler);
        CityOverview.Place(panel, seal, 0, 0);
        var leader = Words(audience.Ruler + "   ·   " + audience.Nation, 17, DesktopTheme.Gold);
        leader.FontWeight = FontWeight.Bold;
        var detail = Words(audience.Attitude + "   ·   " + audience.Agreement, 15, DesktopTheme.Cream);
        CityOverview.Place(panel, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 6, Children = { leader, RuleIconControl.WithSymbol(detail, icons?.Agreement(audience.Agreement), audience.Agreement, 20) } }, 1, 0);
        var patience = Words($"Patience   {Math.Clamp(audience.Patience - audience.Requests, 0, audience.Patience)} / {audience.Patience}", 14, DesktopTheme.Gold);
        var meter = new ProgressBar { MinWidth = 0, Width = 116, Height = 12, HorizontalAlignment = HorizontalAlignment.Left, Maximum = audience.Patience, Value = Math.Clamp(audience.Patience - audience.Requests, 0, audience.Patience), Foreground = DesktopTheme.Gold, Background = DesktopTheme.Cream };
        AutomationProperties.SetName(meter, "Patience remaining");
        CityOverview.Place(panel, new StackPanel { Spacing = 4, Margin = new(4, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, Children = { patience, meter } }, 2, 0);
        return panel;
    }

    private static TextBlock Words(string text, int size, IBrush ink) => new() { Text = text, FontSize = size, Foreground = ink, TextWrapping = TextWrapping.Wrap };
}
