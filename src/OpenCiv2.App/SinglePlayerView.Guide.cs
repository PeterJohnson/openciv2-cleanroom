using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    // A hint reports a completed event. It is not a pending command and never
    // owns the next turn. Keep it off the active unit at the center of the map.
    private readonly Border guidePanel = new()
    {
        IsVisible = false,
        Margin = new(10),
        MaxWidth = 424,
        VerticalAlignment = VerticalAlignment.Bottom,
        HorizontalAlignment = HorizontalAlignment.Left
    };
    private PlayerNotice? guideNotice;
    private Button? guideHelp, guideDismiss;
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<PlayerNotice, object> dismissedGuides = new();

    private void ClearGuide()
    {
        guideNotice = null;
        guideHelp = guideDismiss = null;
        guidePanel.Child = null;
        guidePanel.IsVisible = false;
    }

    private bool DismissGuide()
    {
        if (!guidePanel.IsEffectivelyVisible || !guidePanel.IsEffectivelyEnabled || guideNotice is not { } item)
        { return false; }
        dismissedGuides.GetOrCreateValue(item);
        ClearGuide();
        map.Focus();
        Refresh();
        return true;
    }

    private void UpdateGuide(PlayerNotices? history, bool available)
    {
        if (!available || boundPlayer is not { } player || history is null)
        { guidePanel.IsVisible = false; return; }

        var next = history.Items.FirstOrDefault(n => !dismissedGuides.TryGetValue(n, out _) && TutorialGuide.Read(n) is { ResearchChoice: false });
        if (next is null || TutorialGuide.Read(next) is not { } guide)
        { ClearGuide(); return; }

        guidePanel.IsVisible = true;
        if (ReferenceEquals(guideNotice, next))
        { return; }
        guideNotice = next;
        if (guide.Center is { } site && map.Scene is { } scene && scene.Map.Identity == player.Identity &&
            scene.Contains(site) && scene.InRegion(site) && scene.Tile(site).Terrain is not null)
        { map.Recenter(site); }

        bool Current() => ReferenceEquals(guideNotice, next) && guidePanel.IsEffectivelyVisible &&
            guidePanel.IsEffectivelyEnabled && ReferenceEquals(player, boundPlayer) && ReferenceEquals(owner.Player, player)
            && owner.Ready && !owner.Stopped && !owner.Busy && !pauseForControl &&
            player.ObserveSinglePlayer()?.CanAct == true && player.ObserveNotices()?.Items.Any(n => ReferenceEquals(n, next)) == true;

        var heading = new TextBlock
        {
            Text = guide.Heading,
            FontFamily = DesktopTheme.Display,
            FontWeight = FontWeight.Bold,
            Foreground = DesktopTheme.Gold,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 16
        };
        var message = new TextBlock { Text = next.Text, Foreground = DesktopTheme.Cream, TextWrapping = TextWrapping.Wrap };
        var row = new DockPanel();
        if (guide.Illustration is { } image)
        {
            var art = new RuleIllustrationView(icons, image, guide.Heading) { Margin = new(0, 0, 10, 0) };
            DockPanel.SetDock(art, Dock.Left);
            row.Children.Add(art);
        }
        row.Children.Add(new StackPanel { Spacing = 4, Children = { heading, new ScrollViewer { Content = message, MaxHeight = 88 } } });
        guideHelp = new Button { Content = "Civilopedia…", Background = DesktopTheme.Cream, Foreground = DesktopTheme.Ink };
        guideDismiss = new Button { Content = "Dismiss", Background = DesktopTheme.Gold, Foreground = DesktopTheme.Ink };
        AutomationProperties.SetAutomationId(guideHelp, "guide.help");
        AutomationProperties.SetAutomationId(guideDismiss, "guide.dismiss");
        guideHelp.Click += (_, _) => { if (Current()) { OpenEncyclopedia(null, guide.Subject, fallbackFacts: guide.Reference); } };
        guideDismiss.Click += (_, _) => { if (Current()) { DismissGuide(); } };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, Children = { guideHelp, guideDismiss } };
        DesktopTheme.HighlightRows(actions);
        guidePanel.Child = DesktopTheme.Frame(new StackPanel { Spacing = 6, Children = { row, actions } }, dark: true);
    }
}
