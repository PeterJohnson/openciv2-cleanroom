using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;
using Incident = OpenCiv2.App.SinglePlayerDesktopPresentation.Incident;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    // Local view history only. Neither report buttons nor animation frames are commands.
    private readonly List<Incident> reports = [];
    private static string Summary(Incident item)
    {
        if (item.Battle is not { } battle)
        {
            return $"Nuclear attack at {item.Target.X}, {item.Target.Y}";
        }

        string winner = battle.AttackerWon ? battle.Attacker.Label : battle.Defender.Label;
        string loser = battle.AttackerWon ? battle.Defender.Label : battle.Attacker.Label;
        if (loser.StartsWith("Your ", StringComparison.Ordinal))
        {
            loser = "your " + loser[5..];
        }

        if (loser == "Unidentified unit")
        {
            loser = "an unidentified unit";
        }

        return $"{winner} defeated {loser} at {battle.Target.X}, {battle.Target.Y}";
    }

    private void ShowBattles(bool rebound)
    {
        while (presentation.NextRemote(out var draw))
        {
            if (rebound || draw == null || boundPlayer == null || map.Scene is not { } view ||
                view.Map.Identity != boundPlayer.Identity)
            { continue; }
            if (draw.Kind == 163)
            { map.CancelPresentation(); continue; }
            if (draw.Sound is { } sound)
            { presentation.Sound = (boundPlayer.Identity.Observer.Value, sound); }
            if (!view.Contains(draw.Point) || !view.InRegion(draw.Point) || view.Tile(draw.Point).Terrain == null)
            { continue; }
            switch (draw.Kind)
            {
                case 113:
                    map.Reveal(draw.Point);
                    break;
                case 112 when !map.Display.ReducedMotion && view.PermitsSegment(draw.Point, draw.Destination, out _):
                    map.Reveal(draw.Point);
                    map.Queue(new MapEffect(++slideSequence, MapEffectKind.Move, draw.Point, draw.Destination, 200, draw.Unit));
                    break;
                case 124 or 125 when !map.Display.ReducedMotion:
                    map.Queue(new MapEffect(++slideSequence, draw.Kind == 124 ? MapEffectKind.Explosion : MapEffectKind.Nuclear,
                        draw.Point, draw.Point, draw.Kind == 124 ? 350 : 1100));
                    break;
            }
        }
        Incident? latest = null;
        while (presentation.NextBattle() is { } battle)
        {
            if (rebound || boundPlayer?.Identity.Observer.Value != battle.Observer ||
                map.Scene is not { } scene || scene.Map.Identity != boundPlayer.Identity ||
                !scene.Contains(battle.Target) || !scene.InRegion(battle.Target) || scene.Tile(battle.Target).Terrain is null)
            {
                continue;
            }

            latest = battle;
            reports.Insert(0, battle);
            if (reports.Count > 8)
            {
                reports.RemoveAt(8);
            }
        }
        if (latest is null)
        {
            return;
        }

        noticeRevision = null;
        map.CancelPresentation();
        map.Reveal(latest.Target);
        map.Queue(++slideSequence, Summary(latest), latest.Battle is { Fast: true } ? 1250 : 2600);
        if (map.Display.ReducedMotion)
        {
            return;
        }

        if (latest.Battle is not { } result)
        {
            map.Queue(new MapEffect(++slideSequence, MapEffectKind.Nuclear, latest.Target, latest.Target, 1100));
            return;
        }
        int duration = result.Fast ? 250 : 950;
        void Highlight(MapPoint point, BattleParticipant side)
        {
            if (side.Type is not { } type || side.Owner is not { } civ)
            {
                return;
            }

            var unit = new ObservedMapUnit(point, new UnitType((byte)type), civ, null, MapUnitDetails.Withheld);
            map.Queue(new MapEffect(++slideSequence, MapEffectKind.CombatParticipant, point, point, duration, unit));
        }
        Highlight(result.Origin, result.Attacker);
        Highlight(result.Target, result.Defender);
        var impact = result.AttackerWon ? result.Target : result.Origin;
        if ((result.AttackerWon ? result.Defender : result.Attacker).Type is not null)
        {
            map.Queue(new MapEffect(++slideSequence, MapEffectKind.Explosion, impact, impact, duration));
        }
    }

    private void AddBattle(IPlayerClient player, Incident battle, int index)
    {
        var row = new DockPanel { Margin = new Thickness(0, 3) };
        var locate = new Button { Content = "Locate", VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(locate, Dock.Right);
        AutomationProperties.SetName(locate, "Locate battle at " + battle.Target.X + ", " + battle.Target.Y);
        AutomationProperties.SetAutomationId(locate, "notice.battle." + index);
        locate.Click += (_, _) =>
        {
            if (!tools.IsEffectivelyVisible || !ReferenceEquals(owner.Player, player) ||
                !ReferenceEquals(boundPlayer, player) || !noticeRows.Children.Contains(row) || owner.Busy ||
                player.ObserveSinglePlayer()?.CanAct != true || map.Scene is not { } scene ||
                scene.Map.Identity != player.Identity || !scene.Contains(battle.Target) || !scene.InRegion(battle.Target) ||
                scene.Tile(battle.Target).Terrain is null)
            {
                return;
            }

            CloseDesk();
            presentation.Cursor = battle.Target;
            map.Recenter(battle.Target);
            map.Select(new(battle.Target, MapPickKind.Tile));
            map.Focus();
        };
        row.Children.Add(locate);
        void Portrait(BattleParticipant participant)
        {
            if (participant.Type is not { } type)
            {
                return;
            }

            var icon = new RuleIconControl { Width = 42, Height = 34 };
            icon.Show(icons.Unit(type), participant.Label);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
        }
        var detail = new List<string>();
        if (battle.Battle is { } combat)
        {
            Portrait(combat.Attacker);
            Portrait(combat.Defender);
            if (combat.Attacker.Strength is { } attack)
            {
                detail.Add($"Effective attack {attack / 8.0:0.###}");
            }

            if (combat.Defender.Strength is { } defense)
            {
                detail.Add($"Effective defense {defense / 8.0:0.###}");
            }

            if (combat.Modifier.Length > 0)
            {
                detail.Add(combat.Modifier);
            }
        }
        row.Children.Add(new TextBlock
        {
            Text = Summary(battle) + (detail.Count > 0 ? "\n" + string.Join(" · ", detail) : ""),
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        });
        noticeRows.Children.Add(row);
    }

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
        for (int i = 0; i < reports.Count; ++i)
        {
            AddBattle(player, reports[i], i);
        }

        foreach (var item in history.Items.Reverse())
        {
            if (AdvanceDisplay.Read(item) is { } advance)
            {
                noticeRows.Children.Add(new AdvanceCard(icons, advance, item));
                continue;
            }
            var line = new DockPanel();
            if (SiteNoticeLink.Read(item) is { } site && KnownSite(site))
            {
                var locate = new Button { Content = $"Locate {site.X}, {site.Y}", VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 0, 0, 0) };
                DockPanel.SetDock(locate, Dock.Right);
                AutomationProperties.SetAutomationId(locate, "notice.site." + item.Sequence);
                line.Children.Add(locate);
                locate.Click += (_, _) =>
                {
                    if (!tools.IsEffectivelyVisible || !locate.IsEffectivelyEnabled || owner.Busy ||
                        !ReferenceEquals(owner.Player, player) || !ReferenceEquals(boundPlayer, player) ||
                        !noticeRows.Children.Contains(line) || player.ObserveSinglePlayer()?.CanAct != true ||
                        player.ObserveNotices()?.Items.Any(n => ReferenceEquals(n, item)) != true || !KnownSite(site))
                    { return; }

                    CloseDesk();
                    presentation.Cursor = site;
                    map.Recenter(site);
                    map.Select(new(site, MapPickKind.Tile));
                    map.Focus();
                };
            }
            bool KnownSite(MapPoint point) => map.Scene is { } scene && scene.Map.Identity == player.Identity &&
                scene.Contains(point) && scene.InRegion(point) && scene.Tile(point).Terrain is not null;

            var news = CityTurnDisplay.Read(item);
            if (CityNoticeLink.Read(item) is { } target &&
               panel.View.Cities?.Records.FirstOrDefault(c => c.Slot == target.Slot && c.Token == target.Token) is { } city)
            {
                var open = new Button { Content = news?.ReviewProduction == true ? "Review build" : "Zoom", VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 0, 0, 0) };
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
                    if (news?.ExplainDisorder == true)
                    { cityManagement.RequestGuide(target); }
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
            if (news?.Item is { } product)
            {
                var portrait = new RuleIconControl { Width = 52, Height = 36, Margin = new(0, 0, 6, 0) };
                portrait.Show(product >= 0 ? icons.Unit(product) : icons.Building(-product), item.Text);
                DockPanel.SetDock(portrait, Dock.Left);
                line.Children.Add(portrait);
            }
            var description = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            description.Children.Add(new TextBlock { Text = item.Text, TextWrapping = TextWrapping.Wrap });
            if (news is { Caption.Length: > 0 })
            {
                description.Children.Add(new TextBlock { Text = news.Caption, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            }
            line.Children.Add(description);
            noticeRows.Children.Add(line);
        }
    }
}
