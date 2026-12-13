using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private void ClearNotices()
    {
        newestNotice = null;
        noticeRevision = null;
        noticeRows.Children.Clear();
        noticeLog = "";
    }
    private void RefreshNotices(PlayerNotices? history)
    {
        if (history is null || boundPlayer is not { } player)
        {
            ClearNotices();
            return;
        }
        var newest = history.Items.LastOrDefault();
        if (ReferenceEquals(newestNotice, newest) && history.Observation.Revision == noticeRevision)
        {
            return;
        }

        ClearNotices();
        newestNotice = newest;
        noticeRevision = history.Observation.Revision;
        noticeLog = string.Join('\n', history.Items.Reverse().Select(n => n.Text));
        foreach (var item in history.Items.Reverse())
        {
            if (AdvanceDisplay.Read(item) is { } advance)
            {
                noticeRows.Children.Add(new AdvanceCard(icons, advance, item));
                continue;
            }
            var line = new DockPanel();
            if (CityNoticeLink.Read(item) is { } target &&
               panel.View.Cities?.Records.FirstOrDefault(c => c.Slot == target.Slot && c.Token == target.Token) is { } city)
            {
                var open = new Button { Content = "Zoom", VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 0, 0, 0) };
                DockPanel.SetDock(open, Dock.Right);
                AutomationProperties.SetName(open, "Zoom to " + city.Name);
                AutomationProperties.SetAutomationId(open, "notice.city." + item.Sequence);
                line.Children.Add(open);
                open.Click += (_, _) =>
                {
                    if (!tools.IsEffectivelyVisible || !open.IsEffectivelyEnabled || !ReferenceEquals(owner.Player, player)
                    || !ReferenceEquals(boundPlayer, player) || !noticeRows.Children.Contains(line) || owner.Busy
                    || player.ObserveNotices()?.Items.Any(n => ReferenceEquals(n, item)) != true
                    || player.ObserveSinglePlayer()?.CanAct != true
                    || player.OwnCities().Records.FirstOrDefault(c => c.Slot == target.Slot && c.Token == target.Token) is not { } live)
                    {
                        return;
                    }

                    CloseDesk();
                    presentation.Cursor = live.Position;
                    map.Select(new(live.Position, MapPickKind.City));
                    map.Recenter(live.Position);
                    presentation.SelectedCity = target;
                    OpenCity();
                    if (cityOpen)
                    {
                        returnToLog = panel.View.Identity;
                    }
                };
                var scene = new CityPanorama.Landscape(city.Size) { Width = 960, Height = 455, ClipToBounds = true };
                var preview = new Viewbox { Width = 70, Height = 34, Child = scene, Margin = new(0, 0, 7, 0) };
                DockPanel.SetDock(preview, Dock.Left);
                line.Children.Add(preview);
            }
            line.Children.Add(new TextBlock { Text = item.Text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            noticeRows.Children.Add(line);
        }
    }
}
