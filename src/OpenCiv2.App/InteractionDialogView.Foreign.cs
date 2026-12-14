using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

internal sealed partial class InteractionDialogView
{
    private (DialogIdentity Owner, int Choice)? lastParty;
    private Button? initialReply;
    internal Button? ForeignHelp { get; private set; }
    internal ListBox? EmbassyCities { get; private set; }
    internal TextBlock? EmbassyDetail { get; private set; }

    private void ClearForeign()
    {
        initialReply = null;
        ForeignHelp = null;
        EmbassyCities = null;
        EmbassyDetail = null;
    }

    private void ShowForeign(DialogIdentity identity, ForeignDisplay report, string text)
    {
        card.MinWidth = card.MaxWidth = 710;
        title.Text = report.View switch
        {
            ForeignMinisterView.Contacts => "Foreign Minister",
            ForeignMinisterView.Advances => "Known advances",
            ForeignMinisterView.Advance => "Advance details",
            ForeignMinisterView.Attitude => "Set attitude",
            _ => report.Veto ? "Audience denied" : report.Cities is null ? "Intelligence unavailable" : "Embassy intelligence"
        };
        prompt.IsVisible = false;
        var facts = new ScrollViewer { MaxHeight = report.Cities is null ? 105 : 154, Content = Words(text) };
        AutomationProperties.SetName(facts, "Prepared report");
        choices.Children.Add(new Border { Background = Brush.Parse("#F2E6CB"), Padding = new(9, 5), Child = facts });
        var nav = new Grid { ColumnSpacing = 6 };
        void ActionButton(Button button)
        {
            Grid.SetColumn(button, nav.ColumnDefinitions.Count);
            nav.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            nav.Children.Add(button);
        }
        if (report.View is ForeignMinisterView.Attitude or ForeignMinisterView.Advances)
        {
            var grid = new Grid { ColumnDefinitions = new("*,*,*"), ColumnSpacing = 5, RowSpacing = 4 };
            int i = 0;
            foreach (var (id, action) in buttons)
            {
                if (id < 0 || id == 0 && report.View == ForeignMinisterView.Advances)
                {
                    ActionButton(action);
                    continue;
                }
                if (i % 3 == 0)
                {
                    grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                }

                CityOverview.Place(grid, action, i % 3, i / 3);
                i++;
            }
            choices.Children.Add(new ScrollViewer { MaxHeight = 238, Content = grid });
        }
        else if (report.View != ForeignMinisterView.Contacts)
        {
            if (report.Cities is { } cities)
            {
                if (cities.Count > 0)
                {
                    var list = EmbassyCities = new ListBox { ItemsSource = cities.Select(c => c.Name).ToArray(), MaxHeight = 110 };
                    AutomationProperties.SetAutomationId(list, "dialog.embassy.cities");
                    AutomationProperties.SetName(list, "Reported cities");
                    var detail = EmbassyDetail = Words("");
                    list.SelectionChanged += (_, _) =>
                    {
                        int index = list.SelectedIndex;
                        if (index < 0 || index >= cities.Count)
                        {
                            return;
                        }

                        var city = cities[index];
                        detail.Text = city.Name + (city.Capital ? "   ·   Capital" : "") + "\n" + report.Parties[0].Nation +
                            (city.Wonder is null ? "" : "\nBuilding   " + city.Wonder);
                    };
                    list.SelectedIndex = 0;
                    var split = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = 12 };
                    CityOverview.Place(split, list, 0, 0);
                    CityOverview.Place(split, detail, 1, 0);
                    choices.Children.Add(split);
                }
            }
            foreach (var action in buttons.Values)
            { ActionButton(action); }
        }
        else
        {
            var roster = new StackPanel { Spacing = 6 };
            foreach (var party in report.Parties)
            {
                var row = new Grid { ColumnDefinitions = new("1.2*,*,*,*"), ColumnSpacing = 5 };
                var name = Words(party.Nation);
                name.FontWeight = FontWeight.Bold;
                name.Foreground = DesktopTheme.Gold;
                var leader = Words(party.Ruler + "\n" + party.Attitude + "   ·   " + party.Treaty);
                leader.Foreground = DesktopTheme.Cream;
                var identityPanel = new StackPanel { Children = { RuleIconControl.WithSymbol(name, icons?.Agreement(party.Treaty), party.Treaty, 19), leader } };
                if (party.MilitaryCount is int count && icons?.Artwork("military/0") is { } military)
                {
                    var strength = Words($"{count} military units");
                    strength.Foreground = DesktopTheme.Cream;
                    identityPanel.Children.Add(RuleIconControl.WithSymbol(strength, military, "Military", 18));
                }
                CityOverview.Place(row, new Border { Background = DesktopTheme.Ink, Padding = new(8, 4), Child = identityPanel }, 0, 0);
                int column = 1;
                foreach (int choice in new[] { party.Slot, party.Slot + 16, party.Slot + 8 })
                {
                    var action = buttons[choice];
                    if (lastParty is { } prior && prior.Owner.Client == identity.Client && prior.Owner.Command == identity.Command && prior.Choice == choice)
                    {
                        initialReply = action;
                    }

                    CityOverview.Place(row, action, column++, 0);
                }
                roster.Children.Add(row);
            }
            choices.Children.Add(new ScrollViewer { MaxHeight = 194, Content = roster });
            var help = Words("Intelligence shows what your embassy or wonders can reveal. Contact requests an audience. Set attitude changes your own stance. Refresh asks for a new appraisal.");
            help.IsVisible = false;
            choices.Children.Add(help);
            ForeignHelp = new Button { Content = "Help", HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetAutomationId(ForeignHelp, "dialog.foreign.help");
            ForeignHelp.Click += (_, _) => help.IsVisible = !help.IsVisible;
            ActionButton(ForeignHelp);
            ActionButton(buttons[0]);
            ActionButton(buttons[-1]);
        }
        choices.Children.Add(nav);
        initialReply ??= buttons.Values.First();
        static TextBlock Words(string value) => new() { Text = value, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = DesktopTheme.Ink };
    }
}
