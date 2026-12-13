using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class CityManagementView
{
    private CityTarget? guideRequest;
    private Border? guidance;
    internal bool Guiding => guidance is not null;
    internal void RequestGuide(CityTarget city) => guideRequest = city;

    internal void EndGuide()
    {
        if (guidance is null)
        { return; }
        shell.Children.Remove(guidance);
        guidance = null;
        Controls.Remove("guide-next");
        Controls.Remove("guide-close");
        shell.Children[0].IsEnabled = true;
        if (IsEffectivelyVisible)
        { Focus(); }
    }

    private void ExplainDisorder(CityManagementReport report, int step)
    {
        EndGuide();
        if (step > 2)
        { return; }
        var (heading, text) = step switch
        {
            0 => ("Civil disorder", "Unhappy citizens outnumber happy ones. Production and tax collection have stopped. Would you like help restoring order?"),
            1 => ("Read the happiness report", "Compare happy and unhappy faces after each stage. Military service away from home can add unrest under some governments."),
            _ => ("Restore order", "Select a worker to make an entertainer, or increase the luxury rate. Check food before removing a worker. Aim for at least as many happy citizens as unhappy ones.")
        };
        if (step > 0)
        { tabs.SelectedIndex = tabs.Items.IndexOf(Controls["happiness"]); }
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock
        {
            Text = heading + "  ·  " + report.Name,
            FontFamily = DesktopTheme.Display,
            FontSize = 17,
            FontWeight = FontWeight.Bold,
            Foreground = DesktopTheme.Gold,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = DesktopTheme.Cream });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        DesktopTheme.HighlightRows(buttons);
        panel.Children.Add(buttons);
        var card = DesktopTheme.Frame(panel, dark: true);
        card.Width = 440;
        card.HorizontalAlignment = HorizontalAlignment.Center;
        card.VerticalAlignment = VerticalAlignment.Center;
        KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle);
        var overlay = new Border { Background = Brush.Parse("#60102030"), Child = card };
        guidance = overlay;
        shell.Children[0].IsEnabled = false;
        shell.Children.Add(overlay);
        Button Choice(string id, string label, bool primary, Action action)
        {
            var button = new Button { Content = label, Background = primary ? DesktopTheme.Gold : DesktopTheme.Cream, Foreground = DesktopTheme.Ink };
            AutomationProperties.SetAutomationId(button, "city-management." + id);
            Controls[id] = button;
            button.Click += (_, _) =>
            {
                if (guidance == overlay && shown == report && overlay.IsEffectivelyVisible && overlay.IsEffectivelyEnabled)
                { action(); }
            };
            buttons.Children.Add(button);
            return button;
        }
        if (step < 2)
        { Choice("guide-close", "Skip", false, EndGuide); }
        var primary = Choice("guide-next", step switch { 0 => "Show me", 1 => "Next", _ => "Review city" }, true, () => ExplainDisorder(report, step + 1));
        Dispatcher.UIThread.Post(() => { if (guidance == overlay && overlay.IsEffectivelyVisible) { primary.Focus(); } }, DispatcherPriority.Loaded);
    }
}
