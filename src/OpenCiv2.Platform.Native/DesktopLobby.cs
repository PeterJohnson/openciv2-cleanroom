using System.Net;
using OpenCiv2.Network;

namespace OpenCiv2.Platform.Native;

/// <summary>N01 §§3–7. Nonblocking IPv4 lobby for Internet or LAN games.</summary>
public sealed class DesktopLobby : IDisposable
{
    private readonly DesktopNetwork network;
    private readonly MessageInbox inbox;
    private readonly NetworkLobby lobby;
    private readonly bool host;
    private readonly string address;
    private readonly PollServices services;
    private string? error;
    private bool queryPending;
    private bool queried;
    private uint queryStart;

    public DesktopLobby(string localAddress, string player, string game, string? remote, uint now,
        int port = 4993, int discoveryPort = 4994, string? captureDirectory = null, bool lan = false, IPEndPoint? destination = null)
    {
        address = DesktopDiscovery.LocalAddress(localAddress);
        host = remote == null;
        network = new(host, port, discoveryPort, captureDirectory);
        try
        {
            var sequence = new MessageSendState();
            inbox = new(network.Peers, sequence);
            lobby = new(inbox, host, address, player)
            {
                Information = () => new(address, game, player)
                {
                    Open = (short)(Phase == 0 ? 1 : 0),
                    Phase = Phase,
                    Width = 80,
                    Height = 50,
                    Alive = 255,
                    Players = GameAdvertisement.Mask(lobby!.Count)
                }
            };
            if (host && lan)
            {
                destination ??= DesktopDiscovery.LocalBroadcast(address, discoveryPort);
                var discovery = new Discovery(address, sequence,
                    (bytes, _) => network.Broadcast(0, bytes.ToArray(), destination))
                {
                    Advertise = () => lobby.Handoff ? null : lobby.Information()
                };
                network.BroadcastReceived += (_, packet) => discovery.Receive(packet.Payload.ToArray(), 0);
            }
            inbox.Dispatch += lobby.Dispatch;
            network.Peers.Secure += inbox.Secure;
            network.Peers.Connected += id =>
            {
                if (id < 0)
                {
                    error = "The host did not assign a connection ID.";
                    return;
                }
                lobby.Connected(id);
                queryPending = true;
            };
            network.Peers.Lost += id => error = $"Connection {id} was lost.";
            services = new(() => false, () => false, () => false, () => { }, () => { }, () => { }, () => { }, () => { });
            if (remote != null)
            {
                network.Connect(IPAddress.Parse(remote), now, lan ? 15000u : 60000u, port);
            }
        }
        catch
        {
            network.Dispose();
            throw;
        }
    }

    public short Phase { get; set; }
    public int DiscoveryPort => network.DiscoveryPort;
    public int Port => network.Port;
    public int PlayerCount => lobby.Count;
    public MessageInbox Inbox => inbox;
    public NetworkLobby Lobby => lobby;
    public GameAdvertisement? Answer => lobby.Answer;
    public string? Error => error;

    public string? Pump(uint now)
    {
        if (error != null)
        {
            return error;
        }
        if (!network.Pump(now))
        {
            return null;
        }
        if (queryPending)
        {
            queryPending = false;
            queried = lobby.Query();
            queryStart = now;
            if (!queried)
            {
                error = "Unable to send the server query.";
            }
        }
        inbox.Poll(1, false, services);
        if (inbox.Received(5) != 0 || inbox.Received(11) != 0 || inbox.Received(17) != 0)
        {
            error = "The host declined the connection, closed the lobby or has no free slots.";
        }
        if (error != null)
        {
            return error;
        }
        if (host)
        {
            return $"Listening on {address} · {lobby.Count}/7 players\n" +
                string.Join("\n", lobby.Players.Where(p => p.Active != 0).Select(p => p.Name));
        }
        if (lobby.Answer is { } answer)
        {
            if (answer.Version != GameAdvertisement.ClassicVersion)
            {
                return error = $"Version mismatch. Received {answer.Version}, expected {GameAdvertisement.ClassicVersion}.";
            }
            return $"Connected to {answer.Game} · Host {answer.Host}\nWaiting for player list.";
        }
        if (queried && unchecked(now - queryStart) >= 60000)
        {
            return "Connection ID received. Still waiting for a server answer after 60 seconds.";
        }
        return queried ? "Waiting for the host to answer…" : "Connecting…";
    }

    public void Dispose() => network.Dispose();
}
