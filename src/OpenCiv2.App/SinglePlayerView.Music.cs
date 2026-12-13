using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private Action? refreshPlaylist;
    private void PickMusic()
    {
        if (boundPlayer is not { } player || Settings?.ReadOptions(player) is null)
        {
            return;
        }

        CloseDesk();
        var playback = owner.Music;
        var list = new ListBox { Height = 232, Focusable = true };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var source = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = DesktopTheme.Ink };
        AutomationProperties.SetAutomationId(list, "music.tracks");
        AutomationProperties.SetName(list, "Music tracks");
        AutomationProperties.SetAutomationId(status, "music.status");
        Button ActionButton(string name, string label, Action run)
        {
            var button = new Button { Content = label, Margin = new(0, 2, 5, 0) };
            AutomationProperties.SetAutomationId(button, "music." + name);
            button.Click += (_, _) => { if (Current()) { run(); refreshPlaylist?.Invoke(); } };
            return button;
        }
        bool Current() => ReferenceEquals(boundPlayer, player) && ReferenceEquals(owner.Player, player) && optionPanel.Children.Contains(list);
        int[] numbers = [];
        void Play()
        {
            int index = list.SelectedIndex;
            if (playback is not null && index >= 0 && index < numbers.Length && Current())
            {
                playback.SelectTrack(numbers[index]);
            }
        }
        var play = ActionButton("play", "Play", Play);
        var stop = ActionButton("stop", "Stop", () =>
        {
            playback?.SetEnabled(false);
            play.Focus();
        });
        var skip = ActionButton("skip", "Next track", () => playback?.Next());
        var close = ActionButton("close", "Done", CloseOptions);
        play.Background = DesktopTheme.Highlight;
        play.Foreground = DesktopTheme.Cream;
        int? previous = null, request = null;
        refreshPlaylist = () =>
        {
            if (!Current())
            {
                return;
            }

            if (playback is null)
            {
                status.Text = "Music unavailable for this game.";
                list.IsVisible = play.IsVisible = stop.IsVisible = skip.IsVisible = false;
                return;
            }
            var scenario = playback.ScenarioTrack;
            var tracks = playback.Tracks;
            if (previous is null || request != scenario)
            {
                request = scenario;
                var labels = tracks.Select(t => t.Number == scenario ? $"{t.Number}   {t.Title}   (scenario)" : $"{t.Number}   {t.Title}").ToList();
                var ids = tracks.Select(t => t.Number).ToList();
                if (scenario is int id && !ids.Contains(id))
                {
                    labels.Insert(0, $"{id}   Scenario request (unavailable)");
                    ids.Insert(0, id);
                }
                numbers = ids.ToArray();
                list.ItemsSource = labels;
                list.IsVisible = numbers.Length != 0;
                source.Text = tracks.Count == 0 ? "No music tracks installed. Check the game media folder." : "Choose a track, then press Play or Enter.";
                previous = null;
            }
            if (previous != playback.SelectedTrack)
            {
                previous = playback.SelectedTrack;
                list.SelectedIndex = Array.IndexOf(numbers, previous.Value);
                if (list.SelectedIndex >= 0)
                {
                    list.ScrollIntoView(list.SelectedIndex);
                }
            }
            play.IsEnabled = list.SelectedIndex >= 0;
            stop.IsEnabled = playback.Enabled;
            skip.IsEnabled = playback.Enabled && tracks.Count > 0;
            status.Text = playback.Status == "Music unavailable." && tracks.Count > 0
                ? "Music unavailable. Check your audio output and installed tracks."
                : playback.Status;
            // Closing a native popup may clear focus after the desk has already
            // been arranged. Restore keyboard ownership only if nothing has it.
            if (list.IsEffectivelyVisible && list.IsEffectivelyEnabled && !gameMenu.IsOpen &&
               TopLevel.GetTopLevel(list) is Window { IsActive: true } host && host.FocusManager?.GetFocusedElement() is null)
            {
                (list.ContainerFromIndex(list.SelectedIndex) ?? list).Focus();
            }
        };
        list.SelectionChanged += (_, _) => play.IsEnabled = list.SelectedIndex >= 0;
        list.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Handled || e.KeyModifiers != KeyModifiers.None)
            {
                return;
            }

            if (e.Key == Key.Enter)
            { Play(); e.Handled = true; }
            else if (e.Key is Key.Home or Key.End && list.ItemCount > 0)
            {
                list.SelectedIndex = e.Key == Key.Home ? 0 : list.ItemCount - 1;
                list.ScrollIntoView(list.SelectedIndex);
                e.Handled = true;
            }
        }, RoutingStrategies.Tunnel);
        optionPanel.Children.Add(source);
        optionPanel.Children.Add(list);
        optionPanel.Children.Add(status);
        optionPanel.Children.Add(new WrapPanel { Children = { play, stop, skip, close } });
        deskHeading.Text = "Pick music";
        optionPanel.IsVisible = true;
        refreshPlaylist();
        UpdateDesk();
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (!Current() || !optionPanel.IsEffectivelyVisible)
            {
                return;
            }

            if (list.IsVisible)
            {
                (list.ContainerFromIndex(list.SelectedIndex) ?? list).Focus();
            }
            else
            {
                close.Focus();
            }
        }, Avalonia.Threading.DispatcherPriority.Background);
    }
}
