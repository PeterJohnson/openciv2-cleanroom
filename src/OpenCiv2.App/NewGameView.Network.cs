using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Network;
using OpenCiv2.Session;

namespace OpenCiv2.App;

public interface INetworkSetup : IDisposable
{
    IEnumerable<LobbyPlayer> Guests { get; }
    bool CanRetryAddress { get; }
    void RetryAddress(string remote);
    bool Rejecting { get; }
    void Reject(ushort id);
    bool Left { get; }
    bool GameClosed { get; }
    bool SeatReleased { get; }
    void Leave();
    LocalPasswordChange BeginPasswordChange();
    bool CanResynchronize { get; }
    bool ResynchronizationPending { get; }
    bool Resynchronize();
    bool CanTransfer { get; }
    bool ScheduleTransfer();
    bool CanPropose { get; }
    bool CanEditOptions { get; }
    string? Profile();
    bool Voting { get; }
    int TimerSeconds { get; }
    MultiplayerOptionChoices CurrentOptions { get; }
    NetworkQuestion? Question { get; }
    string? VoteNotice { get; }
    Action? DismissServerTimeout { get; }
    void AutoplayEscape();
    bool BeginTimerChange();
    bool SubmitTimer(string text);
    void CancelTimerChange();
    bool ProposeOptions(MultiplayerOptionChoices choices);
    void CancelVote();
    bool ReplyVote(NetworkQuestion question, bool accepted);
    NetworkParley? Parley { get; }
    NetworkTurns.DragWatchdog? Drag { get; }
    NetworkChat? Chat { get; }
    void NotifyExecutionBoundary(NetworkTurns.FoundingDraft draft);
    bool TimerClosedWindows(InteractionSpec? current, out bool acknowledge);
    bool TakeCasualtyReview();
    string TimerText { get; }
    string? ConnectionFailure { get; }
    string? NetworkStatus { get; }
    ILocalOptions? Options { get; }
    IDesktopGame Play(SinglePlayerDesktopPresentation presentation);
    NetworkStart Setup { get; }
    string? Pump(uint now);
}

public delegate INetworkSetup OpenDesktopLobby(
    string address, string player, string game, string? host, uint now, bool lan, string? save);

public sealed partial class SeamApp
{
    internal static bool ExplainedSimultaneous { get; set; }
    internal static OpenDesktopLobby? OpenLobby { get; private set; }
    internal static Func<string, uint, IGameSearch>? Search { get; private set; }
    internal static Func<string[]>? LocalAddresses { get; private set; }
    public static void ConfigureNetwork(OpenDesktopLobby? open, Func<string, uint, IGameSearch> search,
        Func<string[]>? localAddresses = null)
    {
        ExplainedSimultaneous = false;
        OpenLobby = open;
        Search = search;
        LocalAddresses = localAddresses;
    }
}

internal sealed partial class NewGameView
{
    private readonly NetworkGameDetails networkDetails = new();
    private string localNetworkAddress = "127.0.0.1";
    private DispatcherTimer? lobbyTimer;
    private IDisposable? lobbyOwner;
    private Action? leaveGuestLobby;
    private Action? closeAfterLeave;

    // Keep the dispatcher pumping until N01 cancellation and any unlock
    // have flushed. A second window close must not dispose the socket early.
    internal bool DeferGuestClose(Action close)
    {
        if (leaveGuestLobby is null)
        { return false; }
        closeAfterLeave ??= close;
        leaveGuestLobby();
        return true;
    }

    private void CloseLobby()
    {
        leaveGuestLobby = null;
        lobbyTimer?.Stop();
        lobbyTimer = null;
        lobbyOwner?.Dispose();
        lobbyOwner = null;
        if (closeAfterLeave is { } close)
        {
            closeAfterLeave = null;
            Dispatcher.UIThread.Post(close);
        }
    }

    // N01 §§3–7. Direct IPv4 lobby. Only a native desktop host provides the factory.
    private void NetworkPage()
    {
        CloseLobby();
        Reset("TCP/IP Multiplayer", "Host or join a new game over IPv4. Use 127.0.0.1 for two windows on this computer.");
        var identities = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        var addresses = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        body.Children.Add(identities);
        body.Children.Add(addresses);
        TextBox Input(StackPanel row, string id, string label, string value)
        {
            var field = new TextBox { Text = value, MaxLength = 31 };
            AutomationProperties.SetAutomationId(field, "setup." + id);
            controls.Add(id, field);
            row.Children.Add(new StackPanel
            {
                Width = row == addresses ? 185 : 265,
                Children = {
                new TextBlock { Text = label, Foreground = DesktopTheme.Ink }, field }
            });
            return field;
        }
        var name = Input(identities, "player-name", "Player name", "Player");
        name.MaxLength = 23;
        var address = Input(addresses, "local-address", "Your IPv4 address", localNetworkAddress);
        var game = Input(identities, "game-name", "Game name for hosting", "OpenCiv2");
        var target = Input(addresses, "host-address", "Host IPv4 address", "127.0.0.1");
        var status = new TextBlock { Foreground = DesktopTheme.Ink, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        body.Children.Add(status);
        string[] detected = SeamApp.LocalAddresses?.Invoke() ?? [];
        if (detected.Length == 0)
        { status.Text = "Could not list local addresses. Enter your IPv4 address manually."; }
        else
        {
            var adapter = new ComboBox { ItemsSource = detected, PlaceholderText = "Select address", Width = 175 };
            controls.Add("network-adapter", adapter);
            AutomationProperties.SetAutomationId(adapter, "setup.network-adapter");
            addresses.Children.Add(new StackPanel
            {
                Children = { new TextBlock { Text = "Detected addresses", Foreground = DesktopTheme.Ink }, adapter }
            });
            adapter.SelectionChanged += (_, _) =>
            {
                if (adapter.SelectedItem is string selected)
                { address.Text = selected; }
            };
            address.TextChanged += (_, _) =>
            {
                string value = address.Text?.Trim() ?? "";
                if (adapter.SelectedItem is string selected && value != selected)
                { adapter.SelectedIndex = -1; }
                status.Text = message.Text = !detected.Contains(value) && System.Net.IPAddress.TryParse(value, out var ip)
                    && ip.ToString() == value && ip.GetAddressBytes() is [> 0 and < 224, _, _, _]
                    ? "This address was not detected on this computer. Check that other players can reach it."
                    : "";
            };
        }
        var lan = new CheckBox { Content = "Advertise this host on the LAN", Foreground = DesktopTheme.Ink };
        controls.Add("network-lan", lan);
        var parameters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        body.Children.Add(parameters);
        ComboBox Option(string id, string label, string[] choices)
        {
            var field = new ComboBox { ItemsSource = choices, SelectedIndex = 0, MinWidth = 156 };
            controls.Add(id, field);
            parameters.Children.Add(new StackPanel
            {
                Children = {
                new TextBlock { Text = label, Foreground = DesktopTheme.Ink }, field }
            });
            return field;
        }
        var size = Option("network-size", "New world", ["Small 40 × 50", "Normal 50 × 80", "Large 75 × 120"]);
        var difficulty = Option("network-difficulty", "Difficulty", Enum.GetNames<Difficulty>());
        var barbarians = Option("network-barbarians", "Barbarian activity", ["Villages only", "Roving bands", "Restless tribes", "Raging hordes"]);
        var flat = new CheckBox { Content = "Flat world", Foreground = DesktopTheme.Ink };
        var terrain = new CheckBox { Content = "Random terrain", IsChecked = true, Foreground = DesktopTheme.Ink };
        controls.Add("network-flat", flat);
        controls.Add("network-terrain", terrain);
        body.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { lan, flat, terrain } });
        Button("network-host", "Host", () => Enter(true, lan.IsChecked == true));
        Button("network-load", "Host saved game or scenario…", async () =>
        {
            var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
            if (storage?.CanOpen != true)
            {
                status.Text = "File selection is unavailable.";
                return;
            }
            var selected = await storage.OpenFilePickerAsync(new()
            {
                Title = "Choose a network save or classic scenario",
                AllowMultiple = false,
                FileTypeFilter = [new("Multiplayer game") { Patterns = ["*.NET", "*.net", "*.SCN", "*.scn"] }]
            });
            if (selected.FirstOrDefault()?.TryGetLocalPath() is { } path && controls.ContainsKey("network-load"))
            {
                Enter(true, lan.IsChecked == true, path);
            }
        });
        Button("network-join", "Join", () => Enter(false));
        Button("network-find", "Find LAN games", Browse);
        Button("home", "Back", Home);

        void Browse()
        {
            if (string.IsNullOrWhiteSpace(name.Text) || name.Text.Length > 23 || name.Text.Any(c => c > 255))
            {
                status.Text = "Enter a player name up to 23 characters.";
                return;
            }
            IGameSearch search;
            try
            {
                string local = address.Text?.Trim() ?? "";
                search = SeamApp.Search!(local, unchecked((uint)Environment.TickCount));
                localNetworkAddress = local;
            }
            catch (Exception e) when (e is FormatException or System.ComponentModel.Win32Exception or ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                status.Text = message.Text = e.Message;
                return;
            }
            lobbyOwner = search;
            body.Children.Remove(status);
            Reset("LAN games", "Choose a game on your local network.");
            var list = new ListBox { Height = 220 };
            controls.Add("network-games", list);
            body.Children.Add(list);
            status.Text = "Searching…";
            body.Children.Add(status);
            GameAdvertisement[] games = [];
            GameAdvertisement? Selected() => list.SelectedIndex is int i && i >= 0 && i < games.Length ? games[i] : null;
            Button("network-connect", "Join game", () =>
            {
                if (Selected() is { } gameInfo && gameInfo.Selectable() && gameInfo.Version == GameAdvertisement.ClassicVersion)
                {
                    target.Text = gameInfo.Address;
                    CloseLobby();
                    Enter(false, true);
                }
            });
            Button("back", "Back", NetworkPage);
            void Update()
            {
                var selected = Selected();
                controls["network-connect"].IsEnabled = selected?.Selectable() == true && selected.Version == GameAdvertisement.ClassicVersion;
                status.Text = selected == null ? "Searching…" : networkDetails.Display(selected) + "\n" +
                    (selected.Version == GameAdvertisement.ClassicVersion ? selected.Version : $"Incompatible version · {selected.Version}");
            }
            list.SelectionChanged += (_, _) => Update();
            Update();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            lobbyTimer = timer;
            timer.Tick += (_, _) =>
            {
                try
                {
                    if (timer != lobbyTimer || search.Poll(unchecked((uint)Environment.TickCount)) is not { } entries)
                    {
                        return;
                    }
                    var selected = Selected();
                    var updated = entries.Select(entry => entry.Info).ToArray();
                    if (games.SequenceEqual(updated))
                    {
                        return;
                    }
                    games = updated;
                    list.ItemsSource = games.Select(g => $"{g.Game} · {g.Host}").ToArray();
                    int old = Array.FindIndex(games, g => g.Game == selected?.Game && g.Host == selected.Host);
                    list.SelectedIndex = games.Length == 0 ? -1 : Math.Max(0, old);
                    Update();
                }
                catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception or ArgumentException)
                {
                    CloseLobby();
                    status.Text = e.Message;
                }
            };
            timer.Start();
        }

        void Enter(bool host, bool localNetwork = false, string? save = null)
        {
            string player = name.Text?.Trim() ?? "";
            string title = game.Text?.Trim() ?? "";
            if (player.Length is 0 or > 23 || (host && title.Length == 0) || player.Any(c => c > 255) || (host && title.Any(c => c > 255)))
            {
                status.Text = "Enter a player name up to 23 characters and a game name for hosting.";
                return;
            }
            try
            {
                string local = address.Text?.Trim() ?? "";
                var connection = SeamApp.OpenLobby!(local, player, title,
                    host ? null : target.Text?.Trim() ?? "", unchecked((uint)Environment.TickCount), localNetwork, save);
                localNetworkAddress = local;
                lobbyOwner = connection;
                if (host && save == null)
                {
                    connection.Setup.ConfigureWorld((WorldSize)size.SelectedIndex, (Difficulty)difficulty.SelectedIndex,
                        barbarians.SelectedIndex, terrain.IsChecked == true, flat.IsChecked == true);
                }
                body.Children.Remove(status);
                Reset(host ? title : "Joining game", localNetwork ? "TCP/IP · LAN" : "TCP/IP · Internet");
                status.Text = "Opening connection…";
                body.Children.Add(status);
                var setup = connection.Setup;
                setup.OfferSimultaneousTutorial = !SeamApp.ExplainedSimultaneous;
                LobbyPlayer[] guests = [];
                var roster = new ComboBox();
                if (host)
                {
                    if (setup.Briefing is { } briefing)
                    {
                        body.Children.Add(new ScrollViewer
                        {
                            MaxHeight = 110,
                            Content = new TextBlock { Text = briefing, Foreground = DesktopTheme.Ink, TextWrapping = Avalonia.Media.TextWrapping.Wrap }
                        });
                    }
                    var level = new ComboBox { ItemsSource = Enum.GetNames<Difficulty>(), SelectedIndex = difficulty.SelectedIndex, IsVisible = false };
                    controls.Add("network-scenario-level", level);
                    body.Children.Add(level);
                    controls.Add("network-guests", roster);
                    body.Children.Add(roster);
                    Button("network-reject", "Reject player", () =>
                    {
                        if (roster.SelectedIndex is int i && i >= 0 && i < guests.Length)
                        {
                            connection.Reject(checked((ushort)guests[i].Connection));
                            controls["network-start"].IsEnabled = false;
                        }
                    });
                    var simultaneous = new CheckBox { Content = "Simultaneous movement", Foreground = DesktopTheme.Ink };
                    controls.Add("network-simultaneous", simultaneous);
                    body.Children.Add(simultaneous);
                    var time = new ComboBox { ItemsSource = new[] { "No time limit", "30 seconds", "1 minute", "2 minutes", "3 minutes", "5 minutes", "Custom" }, SelectedIndex = 0 };
                    controls.Add("network-time", time);
                    var custom = new TextBox { PlaceholderText = "10–3600 seconds", MaxLength = 11, IsVisible = false, Width = 160 };
                    controls.Add("network-custom-time", custom);
                    var timing = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
                    timing.Children.Add(time);
                    timing.Children.Add(custom);
                    body.Children.Add(timing);
                    time.SelectionChanged += (_, _) =>
                    {
                        custom.IsVisible = time.SelectedIndex == 6;
                        if (custom.IsVisible)
                        { custom.Focus(); }
                    };
                    var chat = new CheckBox { Content = "Chat before contact", Foreground = DesktopTheme.Ink };
                    controls.Add("network-chat", chat);
                    var starts = new CheckBox { Content = "Show human starting locations", Foreground = DesktopTheme.Ink };
                    controls.Add("network-starts", starts);
                    var sharing = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
                    sharing.Children.Add(chat);
                    sharing.Children.Add(starts);
                    controls.Add("network-sharing", sharing);
                    body.Children.Add(sharing);
                    var movement = new CheckBox { Content = "Double land movement", Foreground = DesktopTheme.Ink };
                    var production = new CheckBox { Content = "Double production", Foreground = DesktopTheme.Ink };
                    var bonuses = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
                    bonuses.Children.Add(movement);
                    bonuses.Children.Add(production);
                    controls.Add("network-bonuses", bonuses);
                    controls.Add("network-movement", movement);
                    controls.Add("network-production", production);
                    body.Children.Add(bonuses);
                    var opponents = new ComboBox();
                    controls.Add("network-opponents", opponents);
                    body.Children.Add(opponents);
                    Button("network-start", "Choose civilizations", () =>
                    {
                        int? seconds = time.SelectedIndex == 6 ? setup.CustomTimer(custom.Text ?? "") :
                            new[] { 0, 30, 60, 120, 180, 300 }[time.SelectedIndex];
                        if (seconds == null)
                        {
                            custom.Text = "";
                            custom.Focus();
                            return;
                        }
                        custom.IsVisible = false;
                        try
                        {
                            setup.Start(simultaneous.IsChecked == true, seconds.Value,
                                Math.Clamp(opponents.SelectedIndex, 0, setup.MaximumOpponents), chat.IsChecked == true,
                                movement.IsChecked == true, production.IsChecked == true, (Difficulty)level.SelectedIndex, starts.IsChecked == true);
                        }
                        catch (IOException error)
                        {
                            NetworkPage();
                            message.Text = error.Message;
                            body.Children.Add(message);
                        }
                    });
                    controls["network-start"].IsEnabled = false;
                }
                if (!host && !localNetwork)
                {
                    target = new TextBox { Text = target.Text, IsVisible = false, MaxLength = 31 };
                    AutomationProperties.SetAutomationId(target, "setup.host-address");
                    controls.Add("host-address", target);
                    body.Children.Add(target);
                    Button("network-retry", "Retry host address", () =>
                    {
                        try
                        { connection.RetryAddress(target.Text?.Trim() ?? ""); }
                        catch (FormatException failure)
                        {
                            target.Text = "";
                            target.PlaceholderText = failure.Message;
                            target.Focus();
                        }
                    });
                    controls["network-retry"].IsVisible = false;
                }
                bool reviewed = host;
                var profile = new TextBlock { IsVisible = false, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
                var profileScroll = new ScrollViewer { Content = profile, MaxHeight = 300, IsVisible = false };
                body.Children.Add(profileScroll);
                Button("network-profile", "Continue to civilization selection", () => reviewed = true);
                controls["network-profile"].IsVisible = false;
                var selection = new ListBox { Height = 195 };
                controls.Add("network-tribes", selection);
                AutomationProperties.SetAutomationId(selection, "setup.network-tribes");
                body.Children.Add(selection);
                selection.IsVisible = false;
                var ruler = new NetworkRuler(this, setup);
                var password = new TextBox { IsUndoEnabled = false, MaxLength = 31, PasswordChar = '●', PlaceholderText = "Civilization password, if set", IsVisible = false };
                controls.Add("network-password", password);
                AutomationProperties.SetAutomationId(password, "setup.network-password");
                body.Children.Add(password);
                (int Leader, string Name)[] choices = [];
                Button("network-confirm", "Confirm civilization", () =>
                {
                    if (setup.CheckingPassword)
                    {
                        setup.ReplyPassword(password.Text ?? "");
                        password.Text = "";
                        if (setup.WrongPassword)
                        { password.Focus(); }
                    }
                    else if (selection.SelectedIndex is int index && index >= 0 && index < choices.Length)
                    {
                        ruler.Confirm(choices[index].Leader);
                    }
                });
                Button("network-cancel-password", "Choose another civilization", () =>
                {
                    password.Text = "";
                    setup.ReplyPassword(null);
                });
                controls["network-cancel-password"].IsVisible = controls["network-confirm"].IsVisible = false;
                var instructions = new TextBlock
                {
                    Text = "Simultaneous turns\nAfter production and computer moves, all human players can move at once. End your turn when you finish moving. The next turn begins when everyone has finished.",
                    Foreground = DesktopTheme.Ink,
                    TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                    IsVisible = false
                };
                body.Children.Add(instructions);
                Button("network-continue", "Continue", () =>
                {
                    SeamApp.ExplainedSimultaneous = true;
                    setup.AcknowledgeTutorial();
                    instructions.IsVisible = controls["network-continue"].IsVisible = false;
                });
                controls["network-continue"].IsVisible = false;
                bool leaving = false;
                void LeaveLobby()
                {
                    if (leaving)
                    { return; }
                    leaving = true;
                    foreach (var control in controls.Values)
                    { control.IsEnabled = false; }
                    connection.Leave();
                }
                Button("back", "Leave lobby", () =>
                {
                    if (lobbyOwner == null || setup.ChoiceFailure != null)
                    { NetworkPage(); return; }
                    LeaveLobby();
                });
                if (!host)
                { leaveGuestLobby = LeaveLobby; }
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
                lobbyTimer = timer;
                timer.Tick += (_, _) =>
                {
                    if (timer != lobbyTimer)
                    {
                        return;
                    }
                    try
                    {
                        if (connection.Pump(unchecked((uint)Environment.TickCount)) is { } text)
                        {
                            status.Text = message.Text = text;
                            if (leaving)
                            {
                                if (connection.Left)
                                { NetworkPage(); }
                                return;
                            }
                            if (controls.TryGetValue("network-retry", out var retry))
                            {
                                bool focus = connection.CanRetryAddress && !target.IsVisible;
                                target.IsVisible = retry.IsVisible = connection.CanRetryAddress;
                                if (focus)
                                {
                                    target.Focus();
                                    target.SelectAll();
                                }
                            }
                            if (!connection.CanRetryAddress && connection.NetworkStatus is { } failure)
                            {
                                // A lost setup connection can no longer accept claims, passwords
                                // or a tutorial reply. Keep the reason visible until Leave.
                                password.Text = "";
                                instructions.IsVisible = false;
                                foreach (var (id, control) in controls)
                                { control.IsVisible = id == "back"; }
                                controls["back"].IsEnabled = true;
                                status.Text = message.Text = failure;
                                CloseLobby();
                                return;
                            }
                            instructions.IsVisible = controls["network-continue"].IsVisible = setup.TutorialPending;
                            if (setup.Ready)
                            {
                                leaveGuestLobby = null;
                                var presentation = new SinglePlayerDesktopPresentation();
                                timer.Stop();
                                lobbyTimer = null;
                                try
                                {
                                    var gameOwner = connection.Play(presentation);
                                    lobbyOwner = null;
                                    install(gameOwner, presentation);
                                }
                                catch (Exception error)
                                {
                                    connection.Dispose();
                                    lobbyOwner = null;
                                    status.Text = message.Text = error.Message;
                                }
                                return;
                            }
                            if (host)
                            {
                                var opponents = (ComboBox)controls["network-opponents"];
                                if (setup.Phase == 0 && opponents.ItemCount != setup.MaximumOpponents + 1)
                                {
                                    int selected = Math.Clamp(opponents.SelectedIndex, 0, setup.MaximumOpponents);
                                    opponents.ItemsSource = Enumerable.Range(0, setup.MaximumOpponents + 1)
                                        .Select(n => n == 1 ? "1 computer player" : $"{n} computer players").ToArray();
                                    opponents.SelectedIndex = selected;
                                }
                                opponents.IsVisible = setup.Phase == 0 && !setup.Restored;
                                controls["network-scenario-level"].IsVisible = setup.Phase == 0 && setup.ScenarioSetup;
                                controls["network-bonuses"].IsVisible = controls["network-sharing"].IsVisible =
                                    controls["network-time"].IsVisible = controls["network-simultaneous"].IsVisible =
                                        setup.Phase == 0 && (!setup.Restored || setup.ScenarioSetup);
                                controls["network-start"].IsVisible = setup.Phase == 0;
                                var current = connection.Guests.ToArray();
                                if (!guests.SequenceEqual(current))
                                {
                                    var previous = guests.ElementAtOrDefault(roster.SelectedIndex);
                                    guests = current;
                                    roster.ItemsSource = guests.Select(p => $"{p.Name} · {p.Address}").ToArray();
                                    roster.SelectedIndex = guests.Length == 0 ? -1 : Math.Max(0, Array.IndexOf(guests, previous));
                                }
                                roster.IsVisible = controls["network-reject"].IsVisible = setup.Phase == 0 && guests.Length > 0;
                                controls["network-reject"].IsEnabled = !connection.Rejecting;
                                controls["network-start"].IsEnabled = setup.CanStart && !connection.Rejecting;
                            }
                            if (!reviewed && setup.ChoiceFailure == null)
                            {
                                if (setup.JoiningProfile() is not { } summary)
                                { return; }
                                status.Text = message.Text = "Game profile";
                                profile.Text = summary;
                                controls["network-profile"].IsVisible = profileScroll.IsVisible = profile.IsVisible = true;
                                return;
                            }
                            controls["network-profile"].IsVisible = profileScroll.IsVisible = profile.IsVisible = false;
                            if (setup.Choosing)
                            { setup.CheckAvailability(); }
                            if (setup.ChoiceFailure is { } reason)
                            {
                                status.Text = message.Text = reason;
                                ruler.Select(-1);
                                selection.IsVisible = controls["network-confirm"].IsVisible = false;
                                controls["back"].IsEnabled = !setup.Canceling;
                                if (!setup.Canceling)
                                { CloseLobby(); }
                                return;
                            }
                            selection.IsVisible = setup.Choosing;
                            controls["network-confirm"].IsVisible = setup.Choosing || setup.CheckingPassword;
                            bool focusPassword = setup.CheckingPassword && !password.IsVisible;
                            password.IsVisible = controls["network-cancel-password"].IsVisible = setup.CheckingPassword;
                            if (focusPassword)
                            { password.Focus(); }
                            if (setup.Choosing)
                            {
                                var available = setup.Choices().ToArray();
                                if (!choices.SequenceEqual(available))
                                {
                                    int old = selection.SelectedIndex;
                                    int previous = old >= 0 && old < choices.Length ? choices[old].Leader : -1;
                                    bool initial = choices.Length == 0;
                                    choices = available;
                                    selection.ItemsSource = choices.Select(c => c.Name).ToArray();
                                    // A claim can arrive between pressing Confirm and releasing it.
                                    // Never replace the player's choice with an unrelated leader.
                                    selection.SelectedIndex = initial ? 0 : Array.FindIndex(choices, c => c.Leader == previous);
                                }
                                bool selected = selection.SelectedIndex >= 0 && selection.SelectedIndex < choices.Length;
                                controls["network-confirm"].IsEnabled = selected;
                                if (!selected)
                                { status.Text = message.Text = "That civilization was already chosen. Select another."; }
                            }
                            ruler.Select(setup.Choosing && selection.SelectedIndex is int row && row >= 0 && row < choices.Length ? choices[row].Leader : -1);
                        }
                    }
                    catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception or ArgumentException or InvalidDataException)
                    {
                        CloseLobby();
                        status.Text = message.Text = e.Message;
                    }
                };
                timer.Start();
            }
            catch (Exception e) when (e is FormatException or System.ComponentModel.Win32Exception or ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                CloseLobby();
                status.Text = message.Text = e.Message;
            }
        }
    }
}
