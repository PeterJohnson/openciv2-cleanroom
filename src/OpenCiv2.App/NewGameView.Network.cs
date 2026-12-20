using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;

namespace OpenCiv2.App;

public delegate (Func<uint, string?> Pump, IDisposable Owner) OpenDesktopLobby(
    string address, string player, string game, string? host, uint now);

public sealed partial class SeamApp
{
    internal static OpenDesktopLobby? OpenLobby { get; private set; }
    public static void ConfigureNetwork(OpenDesktopLobby? open) => OpenLobby = open;
}

internal sealed partial class NewGameView
{
    private DispatcherTimer? lobbyTimer;
    private IDisposable? lobbyOwner;

    private void CloseLobby()
    {
        lobbyTimer?.Stop();
        lobbyTimer = null;
        lobbyOwner?.Dispose();
        lobbyOwner = null;
    }

    // N01 §§3–7. Direct IPv4 lobby. Only a native desktop host provides the factory.
    private void NetworkPage()
    {
        CloseLobby();
        Reset("TCP/IP Multiplayer", "Test a connection and player registration. Game start is still in development.");
        TextBox Input(string id, string label, string value)
        {
            var field = new TextBox { Text = value, MaxLength = 31 };
            AutomationProperties.SetAutomationId(field, "setup." + id);
            controls.Add(id, field);
            body.Children.Add(new TextBlock { Text = label, Foreground = DesktopTheme.Ink });
            body.Children.Add(field);
            return field;
        }
        var name = Input("player-name", "Player name", "Player");
        var address = Input("local-address", "Your IPv4 address", "127.0.0.1");
        var game = Input("game-name", "Game name for hosting", "OpenCiv2");
        var target = Input("host-address", "Host IPv4 address for joining", "127.0.0.1");
        var status = new TextBlock { Foreground = DesktopTheme.Ink, TextWrapping = Avalonia.Media.TextWrapping.Wrap };
        body.Children.Add(status);
        Button("network-host", "Host", () => Enter(true));
        Button("network-join", "Join", () => Enter(false));
        Button("home", "Back", Home);

        void Enter(bool host)
        {
            string player = name.Text?.Trim() ?? "";
            string title = game.Text?.Trim() ?? "";
            if (player.Length == 0 || (host && title.Length == 0) || player.Any(c => c > 255) || title.Any(c => c > 255))
            {
                status.Text = "Enter a player name and a game name for hosting using classic characters.";
                return;
            }
            try
            {
                var connection = SeamApp.OpenLobby!(address.Text?.Trim() ?? "", player, title,
                    host ? null : target.Text?.Trim() ?? "", unchecked((uint)Environment.TickCount));
                lobbyOwner = connection.Owner;
                body.Children.Remove(status);
                Reset(host ? title : "Joining game", "TCP/IP · Internet");
                status.Text = "Opening connection…";
                body.Children.Add(status);
                Button("back", "Leave lobby", NetworkPage);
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
                            status.Text = text;
                        }
                    }
                    catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception or ArgumentException)
                    {
                        CloseLobby();
                        status.Text = e.Message;
                    }
                };
                timer.Start();
            }
            catch (Exception e) when (e is FormatException or System.ComponentModel.Win32Exception or ArgumentException)
            {
                CloseLobby();
                status.Text = e.Message;
            }
        }
    }
}
