using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed class AdvanceCard : Border
{
    internal Button Help { get; }
    internal TextBlock Details { get; }
    internal AdvanceDisplay Info { get; }
    internal AdvanceCard(RuleIconSource? icons, AdvanceDisplay info, PlayerNotice notice, Action? returnToDecision = null)
    {
        Background = Brush.Parse("#F3E8CF");
        BorderBrush = Brush.Parse("#BAA27A");
        BorderThickness = new(1);
        Padding = new(8, 6);
        var contents = new StackPanel { Spacing = 5 };
        Child = contents;
        var top = new DockPanel();
        contents.Children.Add(top);
        Info = info;
        var help = Help = new Button { Content = "Help", VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(help, $"Help for {info.Name}");
        AutomationProperties.SetAutomationId(help, $"advance.help.{notice.Sequence}");
        DockPanel.SetDock(help, Dock.Right);
        top.Children.Add(help);
        if (icons is not null && info.Art is { } art)
        {
            var illustration = new RuleIllustrationView(icons, art, info.Name, info.Advance) { Margin = new(0, 0, 8, 0) };
            DockPanel.SetDock(illustration, Dock.Left);
            top.Children.Add(illustration);
        }
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        label.Children.Add(new TextBlock { Text = info.Subject, FontSize = 13, Foreground = DesktopTheme.Highlight, TextWrapping = TextWrapping.Wrap });
        label.Children.Add(new TextBlock { Text = info.Name, FontSize = 17, Foreground = DesktopTheme.Ink, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap });
        top.Children.Add(label);
        if (returnToDecision is null || info.Subject == "New ability")
        {
            contents.Children.Add(new TextBlock { Text = notice.Text, Foreground = DesktopTheme.Ink, TextWrapping = TextWrapping.Wrap });
        }
        var details = Details = new TextBlock { Text = info.Reference, IsVisible = false, Foreground = DesktopTheme.Ink, TextWrapping = TextWrapping.Wrap };
        contents.Children.Add(details);
        help.Click += (_, _) =>
        {
            details.IsVisible = !details.IsVisible;
            help.Content = details.IsVisible ? "Back" : "Help";
            if (details.IsVisible)
            {
                details.BringIntoView();
            }
            else
            {
                returnToDecision?.Invoke();
            }
        };
    }
}
