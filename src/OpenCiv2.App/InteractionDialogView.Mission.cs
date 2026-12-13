using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class InteractionDialogView
{
    private void ShowMission(MissionDisplay mission, string question)
    {
        title.Text = mission.Heading;
        prompt.IsVisible = false;
        card.MinWidth = card.MaxWidth = 590;
        var banner = new DockPanel { Background = DesktopTheme.Ink, LastChildFill = true };
        if (mission.Agent is int type)
        {
            var icon = new RuleIconControl { Width = 64, Height = 44, Margin = new(8, 4) };
            icon.Show(icons?.Unit(type), mission.Context);
            DockPanel.SetDock(icon, Dock.Left);
            banner.Children.Add(icon);
        }
        banner.Children.Add(new StackPanel
        {
            Margin = new(12, 7),
            Children ={
            new TextBlock{Text=mission.Location,FontSize=19,FontWeight=FontWeight.Bold,Foreground=DesktopTheme.Gold,TextWrapping=TextWrapping.Wrap},
            new TextBlock{Text=mission.Context,FontSize=15,Foreground=DesktopTheme.Cream,TextWrapping=TextWrapping.Wrap}
        }
        });
        choices.Children.Add(banner);
        if (mission.Agent is null)
        {
            choices.Children.Add(new TextBlock { Text = question, FontSize = 16, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap, Margin = new(3, 6) });
        }
        var list = new Grid { ColumnDefinitions = new(buttons.Count > 1 ? "*,*" : "*"), ColumnSpacing = 6, RowSpacing = 5 };
        int index = 0;
        foreach (var button in buttons.Values)
        {
            if (index % 2 == 0)
            {
                list.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            CityOverview.Place(list, button, index % 2, index / 2);
            index++;
        }
        choices.Children.Add(new ScrollViewer { Content = list, MaxHeight = 250 });
        initialReply = buttons.Values.FirstOrDefault();
    }
}
