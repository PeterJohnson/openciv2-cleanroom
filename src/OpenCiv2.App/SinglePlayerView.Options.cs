using Avalonia.Automation;
using Avalonia.Controls;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private readonly Dictionary<int, (bool Local, bool Foreign)> followPreferences = [];
    private (bool Local, bool Foreign) CameraFollow => boundPlayer is { } player
        ? followPreferences.GetValueOrDefault(player.Identity.Observer.Value, (true, true)) : default;
    private readonly StackPanel optionPanel = new() { IsVisible = false };
    private ILocalOptions? Settings => owner switch
    {
        SinglePlayerDesktopGame single => single.Game,
        HotseatDesktopGame local => local.Game,
        INetworkSetup network => network.Options,
        _ => null
    };

    private sealed class Playback(IDesktopMusic? music) : IMusicControl
    {
        public void Stop() => music?.SetEnabled(false);
        public void Reinitialize() => music?.SetEnabled(true);
        public void Synchronize() => music?.SetEnabled(true);
    }

    internal bool ExitConfirmed { get; private set; }
    internal Action? ConfirmApplicationExit { get; init; }
    private CommandCorrelation? quitCommand;

    // A city or report disables map input, but the current player can still quit.
    // A live decision owns the command channel. The desktop can offer its normal
    // exit confirmation without answering it or quitting on another seat's behalf.
    private bool CanLeaveLocally => owner is INetworkSetup { SeatReleased: true } &&
        panel.View.SinglePlayer is { CanAct: false };
    private bool CanSubmitQuit => !owner.Busy && !pauseForControl && editor?.IsVisible != true &&
        !wonderMovie.IsVisible && !presentation.HasWonderMovie && !wonderHelp &&
        panel.View.Command?.Interaction is null && (panel.View.SinglePlayer is { CanAct: true } || CanLeaveLocally);

    private bool CanQuit => owner.Ready && !owner.Stopped && boundPlayer is not null &&
        ReferenceEquals(boundPlayer, owner.Player) && hotseatGate?.IsVisible != true &&
        !saveLayer.IsVisible && !terrainLayer.IsVisible &&
        !(panel.View.Command is { } pending && pending.Correlation == quitCommand && !pending.Status.Terminal()) &&
        (CanSubmitQuit || owner is SinglePlayerDesktopGame && ConfirmApplicationExit is not null);

    private void QuitGame()
    {
        if (!CanQuit)
        { return; }
        if (!CanSubmitQuit)
        {
            ConfirmApplicationExit?.Invoke();
            return;
        }
        map.CancelGesture();
        // The host already removed this seat. Never submit a second civilization
        // removal or turn completion for a spectator returning to setup.
        if (CanLeaveLocally)
        {
            leftReleasedSeat = true;
            return;
        }
        Submit(SinglePlayerSession.Quit);
        quitCommand = panel.View.Command?.Correlation;
    }

    // N04 §7. A main-frame close belongs to the same local player as Game → Quit.
    // Never answer a pending interaction or issue a command behind a private screen.
    internal bool RequestLocalQuit()
    {
        if (!main.IsEffectivelyVisible || gameMenu.IsOpen || desk.IsVisible || dialog.IsVisible ||
            !CanQuit || !CanSubmitQuit)
        { return false; }
        QuitGame();
        return true;
    }

    private void ConfirmHotseat(HotseatDesktopGame local, bool exit)
    {
        if (boundPlayer is not { } player || !local.Game.CanSave)
        { return; }
        CloseOptions();
        var status = exit ? null : local.Game.ModeStatus(player);
        if (!exit && status is null)
        { return; }
        if (status is { Passwords: > 0 })
        {
            feedback = status.Passwords == 1 ? "One password blocks cheat mode." : $"{status.Passwords} passwords block cheat mode.";
            Refresh();
            return;
        }
        void Accept()
        {
            if (!ReferenceEquals(boundPlayer, player) || !local.Game.CanSave)
            { return; }
            CloseOptions();
            if (exit)
            {
                if (TopLevel.GetTopLevel(this) is Window window)
                { ExitConfirmed = true; window.Close(); }
                return;
            }
            if (local.Game.ToggleMode(player, status!, true))
            {
                feedback = status!.Enabled ? "Cheat mode disabled."
                    : status.Scenario && !status.EverCheated ? "Cheat mode enabled. Editing can disrupt this scenario."
                    : "Cheat mode enabled.";
            }
            Refresh();
        }
        if (status is { Enabled: true } or { EverCheated: true })
        { Accept(); return; }
        var confirm = new Button { Content = exit ? "Quit for everyone" : "Enable cheat mode" };
        var cancel = new Button { Content = "Cancel" };
        AutomationProperties.SetAutomationId(confirm, "hotseat.confirm");
        AutomationProperties.SetAutomationId(cancel, "hotseat.decline");
        var actions = new WrapPanel { Children = { confirm, cancel } };
        optionPanel.Children.Add(new TextBlock { Text = exit ? "Quit for all players? Unsaved changes will be lost." : "Mark this game as cheated and enable cheat mode?", TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        optionPanel.Children.Add(actions);
        confirm.Click += (_, _) => { if (optionPanel.Children.Contains(actions)) { Accept(); } };
        cancel.Click += (_, _) => { if (optionPanel.Children.Contains(actions)) { CloseOptions(); } };
        deskHeading.Text = exit ? "Leave hotseat" : "Cheat mode";
        optionPanel.IsVisible = true;
        UpdateDesk();
        optionPanel.BringIntoView();
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (cancel.IsEffectivelyVisible && optionPanel.Children.Contains(actions))
            { cancel.Focus(); }
        });
    }

    private void CloseOptions()
    {
        refreshPlaylist = null;
        optionPanel.Children.Clear();
        optionPanel.IsVisible = false;
        UpdateDesk();
    }

    private void ToggleGrid()
    {
        if (boundPlayer is { } player && Settings?.ReadOptions(player) is { } options)
        { ApplyOptions(player, OptionGroup.Grid, options, options with { Grid = !options.Grid }); }
    }

    private void ApplyOptions(IPlayerClient player, OptionGroup group, LocalOptions before, LocalOptions after, bool sessionChanged = false)
    {
        try
        {
            bool saved = Settings!.ApplyOptions(player, group, before, after, new Playback(owner.Music));
            if (before.Game.Sound != after.Game.Sound)
            {
                owner.SetEventSound?.Invoke(after.Game.Sound);
                if (!after.Game.Sound)
                { StopSound(); }
            }
            feedback = saved ? (sessionChanged ? "Options saved. Content changes apply to this session." : "Options saved.")
                : "Options applied. Could not save preferences. Check the storage directory.";
            CloseOptions();
        }
        catch (InvalidOperationException error) { feedback = error.Message; }
        Refresh();
    }

    private void EditOptions(OptionGroup group)
    {
        if (boundPlayer is not { } player || Settings?.ReadOptions(player) is not { } options)
        { return; }
        CloseOptions();
        var g = options.Game;
        var a = options.Graphics;
        var m = options.Messages;
        (string Label, bool Value)[] fields = group switch
        {
            OptionGroup.Game => [
                ("Sound", g.Sound), ("Music", g.Music), ("Always wait at turn end", g.Wait), ("Autosave", g.Autosave),
                ("Show enemy moves", g.EnemyMoves), ("Skip enemy move pauses", g.SkipEnemyPauses), ("Fast slide", g.FastSlide),
                ("Instant advice", g.Advice), ("Tutorial", g.Tutorial), ("Mouse go-to", g.MouseGoTo), ("Enter closes city", g.EnterClosesCity)],
            OptionGroup.Graphics => [
                ("Throne room", a.Throne), ("Diplomacy screens", a.Diplomacy),
                ("Show advances in Civilopedia", a.AdvanceCivilopedia), ("Animated council", a.Council), ("Wonder movies", a.WonderMovies)],
            OptionGroup.Multiplayer when options.Multiplayer is { } mp => [
                ("Clear chat on new game", mp.ClearChatOnNewGame), ("Clear chat at startup", mp.ClearChatOnBoot),
                ("Double production", mp.DoubleProduction), ("Double movement", mp.DoubleMovement)],
            OptionGroup.Messages => [
                ("Growth halted", m.GrowthHalted), ("Improvement built", m.ImprovementBuilt), ("Unit built", m.UnitBuilt),
                ("Invalid build", m.InvalidBuild), ("Disorder", m.Disorder), ("Order restored", m.OrderRestored),
                ("Celebration", m.Celebration), ("Food low", m.FoodLow), ("Pollution", m.Pollution),
                ("Production penalty", m.ProductionPenalty), ("Zoom to city", m.ZoomToCity)],
            _ => throw new ArgumentOutOfRangeException(nameof(group))
        };
        DesktopForm? form = null;
        if (group == OptionGroup.Graphics)
        {
            try
            {
                form = owner switch
                {
                    SinglePlayerDesktopGame single => single.Game.GraphicsForm(a with { Heralds = true }),
                    HotseatDesktopGame local => local.Game.GraphicsForm(a with { Heralds = true }),
                    _ => null
                };
                if (form is not null)
                {
                    // Legacy content still supplies all six bindings. Desktop always animates heralds.
                    fields = form.Fields.Where(field => field.Id != "heralds").Select(field => (field.Label, field.Checked)).ToArray();
                    if (!string.IsNullOrWhiteSpace(form.Body))
                    {
                        optionPanel.Children.Add(new TextBlock { Text = form.Body, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
                    }
                }
            }
            catch (Exception error) when (error is ContentException or OpenCiv2.Formats.Classic.TextException or InvalidDataException or IOException)
            { feedback = "Cannot open graphics options. " + error.Message; Refresh(); return; }
        }
        var checks = fields.Select(f => new CheckBox { Content = f.Label, IsChecked = f.Value }).ToArray();
        for (int i = 0; i < checks.Length; ++i)
        {
            int id = group == OptionGroup.Graphics && i >= 2 ? i + 1 : i;
            AutomationProperties.SetAutomationId(checks[i], "options.field." + id);
        }

        void Group(StackPanel container, string heading, params int[] indices)
        {
            var panel = new StackPanel { Margin = new(7, 2) };
            foreach (int index in indices)
            {
                panel.Children.Add(checks[index]);
            }

            container.Children.Add(CityOverview.Panel(heading, panel));
        }
        if (group is OptionGroup.Game or OptionGroup.Messages or OptionGroup.Graphics)
        {
            var left = new StackPanel { Spacing = 6 };
            var right = new StackPanel { Spacing = 6 };
            if (group == OptionGroup.Game)
            {
                Group(left, "Turns and orders", 2, 3, 9, 10);
                Group(left, "Audio", 0, 1);
                Group(right, "Movement", 4, 5, 6);
                Group(right, "Guidance", 7, 8);
            }
            else if (group == OptionGroup.Graphics)
            {
                Group(left, "Screens and reports", 0, 1, 2);
                Group(right, "Animation and movies", 3, 4);
            }
            else
            {
                Group(left, "Growth and welfare", 0, 7, 8);
                Group(left, "Public order", 4, 5, 6);
                Group(right, "Production", 1, 2, 3, 9);
                Group(right, "City view", 10);
            }
            var columns = new Grid { ColumnDefinitions = new("*,*"), ColumnSpacing = 6 };
            CityOverview.Place(columns, left, 0, 0);
            CityOverview.Place(columns, right, 1, 0);
            optionPanel.Children.Add(columns);
        }
        else if (group == OptionGroup.Multiplayer)
        {
            Group(optionPanel, "Chat history", 0, 1);
            Group(optionPanel, "Shared hotseat rules", 2, 3);
        }
        else
        {
            foreach (var field in checks)
            {
                optionPanel.Children.Add(field);
            }
        }

        SessionContentOptions? content = null;
        CheckBox? motion = null, radius = null, ownership = null, ownFollow = null, foreign = null;
        if (group == OptionGroup.Graphics)
        {
            motion = new CheckBox { Content = "Reduce map motion for this session", IsChecked = map.Display.ReducedMotion };
            AutomationProperties.SetAutomationId(motion, "options.motion");
            radius = new CheckBox { Content = "City radius", Margin = new(0, 0, 16, 0), IsChecked = map.Display.CityRadius };
            ownership = new CheckBox { Content = "Ownership", IsChecked = map.Display.Ownership };
            AutomationProperties.SetAutomationId(radius, "options.radius");
            AutomationProperties.SetAutomationId(ownership, "options.ownership");
            optionPanel.Children.Add(new WrapPanel { Children = { radius, ownership } });
            ownFollow = new CheckBox { Content = "Follow own units", Margin = new(0, 0, 16, 0), IsChecked = CameraFollow.Local };
            foreign = new CheckBox { Content = "Follow foreign units", IsChecked = CameraFollow.Foreign };
            AutomationProperties.SetAutomationId(ownFollow, "options.follow-local");
            AutomationProperties.SetAutomationId(foreign, "options.follow-foreign");
            optionPanel.Children.Add(new WrapPanel { Children = { ownFollow, foreign } });
            optionPanel.Children.Add(motion);
            if (owner.SessionContent is { } live)
            {
                content = new(live);
                var panel = new Expander
                {
                    Header = "Game content for this session",
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                    Content = content
                };
                AutomationProperties.SetAutomationId(panel, "options.content");
                optionPanel.Children.Add(panel);
            }
            var details = new TextBlock
            {
                Text = DesktopArtwork.Summary(selectedArt, icons.HasAtlas, details: true) + "\n" + owner.ContentSummary,
                TextWrapping = Avalonia.Media.TextWrapping.Wrap
            };
            AutomationProperties.SetAutomationId(details, "options.artwork");
            optionPanel.Children.Add(new Expander
            {
                Header = "Active artwork and content sources",
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                Content = details
            });
        }
        var apply = new Button { Content = form?.Accept ?? "Apply", IsDefault = form?.Default == "accept" };
        var cancel = new Button { Content = form?.Cancel ?? "Cancel", IsDefault = form?.Default == "cancel" };
        AutomationProperties.SetAutomationId(apply, "options.apply");
        AutomationProperties.SetAutomationId(cancel, "options.cancel");
        var actions = new WrapPanel { Children = { apply, cancel } };
        optionPanel.Children.Add(actions);
        deskHeading.Text = group switch
        {
            OptionGroup.Game => "Game options",
            OptionGroup.Graphics => form?.Title ?? "Graphics options",
            OptionGroup.Multiplayer => "Hotseat options",
            _ => "City report options"
        };
        apply.Background = DesktopTheme.Gold;
        apply.Foreground = DesktopTheme.Ink;
        actions.Margin = new(0, 8, 0, 0);
        optionPanel.IsVisible = true;
        UpdateDesk();
        optionPanel.BringIntoView();
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (optionPanel.IsEffectivelyVisible && Current())
            {
                checks[group == OptionGroup.Game ? 2 : 0].Focus();
            }
        }, Avalonia.Threading.DispatcherPriority.Input);
        bool Current() => ReferenceEquals(boundPlayer, player) && optionPanel.Children.Contains(actions);
        cancel.Click += (_, _) => { if (Current()) { CloseOptions(); } };
        apply.Click += async (_, _) =>
        {
            if (!Current())
            { return; }
            var v = checks.Select(c => c.IsChecked == true).ToArray();
            var changed = group switch
            {
                OptionGroup.Game => options with { Game = new(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10]) },
                OptionGroup.Graphics => options with { Graphics = new(v[0], v[1], true, v[2], v[3], v[4]) },
                OptionGroup.Multiplayer => options with { Multiplayer = new(v[0], v[1], v[2], v[3]) },
                _ => options with { Messages = new(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10]) }
            };
            bool reduce = motion?.IsChecked == true;
            bool showRadius = radius?.IsChecked == true, showOwnership = ownership?.IsChecked == true;
            Action? publish = null;
            if (content is not null)
            {
                apply.IsEnabled = false;
                try
                { publish = await content.Prepare(); }
                catch (InvalidOperationException)
                { return; } // The content panel displays the error. Keep the current game unchanged.
                finally { apply.IsEnabled = true; }
                if (!Current() || !ReferenceEquals(owner.Player, player) || !optionPanel.IsEffectivelyVisible)
                { return; }
            }
            ApplyOptions(player, group, options, changed, publish is not null);
            if (motion is not null && !optionPanel.IsVisible && ReferenceEquals(player, boundPlayer))
            {
                if (publish is not null)
                {
                    StopSound();
                    publish();
                    RefreshGraphics(force: true);
                }
                followPreferences[player.Identity.Observer.Value] = (ownFollow!.IsChecked == true, foreign!.IsChecked == true);
                map.Display = map.Display with { ReducedMotion = reduce, CityRadius = showRadius, Ownership = showOwnership };
            }
        };
    }
}
