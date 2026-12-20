using System.Net;
using OpenCiv2.Base;
using OpenCiv2.Network;

namespace OpenCiv2.Platform.Native;

/// <summary>N01 §§3–7. Nonblocking IPv4 lobby for Internet or LAN games.</summary>
public sealed class DesktopLobby : IDisposable
{
    private readonly DesktopNetwork network;
    private readonly MessageInbox inbox;
    private readonly NetworkLobby lobby;
    private bool host;
    private readonly string address;
    private readonly PollServices services;
    private string? error;
    private bool queryPending;
    private bool queried;
    private uint queryStart;
    private readonly int serverPort;
    private uint idStart;
    private bool waitingId;
    private int addressAttempts;
    public bool CanRetryAddress { get; private set; }

    public DesktopLobby(string localAddress, string player, string game, string? remote, uint now,
        int port = 4993, int discoveryPort = 4994, string? captureDirectory = null, bool lan = false, IPEndPoint? destination = null)
    {
        address = DesktopDiscovery.LocalAddress(localAddress);
        serverPort = port;
        host = remote == null;
        network = new(host, port, discoveryPort, captureDirectory);
        try
        {
            var sequence = new MessageSendState();
            inbox = new(network.Peers, sequence);
            services = new(() => false, () => network.Peers.InFlush, () => false, () => { }, () => { }, () => { }, () => { }, () => { });
            lobby = new(inbox, host, address, player)
            {
                PollMessages = count => inbox.Poll(count, false, services),
                StopListening = network.StopListening,
                TimeoutSeconds = lan ? 15 : 60,
                Reopen = (server, tick) =>
                {
                    try
                    {
                        network.Reopen(server == null ? null : IPAddress.Parse(server), tick, lan ? 15000u : 60000u, port);
                        host = server == null;
                        error = null;
                        queried = queryPending = false;
                        return true;
                    }
                    catch (Exception e) when (e is System.Net.Sockets.SocketException or FormatException)
                    {
                        error = e.Message;
                        return false;
                    }
                },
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
            if (lan)
            {
                destination ??= DesktopDiscovery.LocalBroadcast(address, discoveryPort);
                var discovery = new Discovery(address, sequence,
                    (bytes, _) => network.Broadcast(0, bytes.ToArray(), destination))
                {
                    Advertise = () => !host || lobby.Handoff ? null : lobby.Describe()
                };
                network.BroadcastReceived += (_, packet) => discovery.Receive(packet.Payload.ToArray(), 0);
            }
            inbox.Dispatch += lobby.Dispatch;
            network.Peers.Secure += inbox.Secure;
            network.Peers.Connected += id =>
            {
                if (id < 0)
                {
                    if (waitingId)
                    { MissingId(); }
                    else
                    { error = "The host did not assign a connection ID."; }
                    return;
                }
                waitingId = false;
                lobby.Connected(id);
                queryPending = !lobby.Handoff;
            };
            network.Peers.Lost += id =>
            {
                if (!host && lobby.Handoff)
                {
                    return;
                }
                if (lobby.PlayingLoss is { } loss)
                {
                    loss(id);
                }
                else if (waitingId)
                {
                    MissingId();
                }
                else if (host && Phase == 0)
                {
                    lobby.Remove(id);
                }
                else
                {
                    error = $"Connection {id} was lost.";
                }
            };
            if (remote != null)
            {
                if (lan)
                { network.Connect(ParseHost(remote), now, 15000, port); }
                else
                { OpenInternet(remote, now); }
            }
        }
        catch
        {
            network.Dispose();
            throw;
        }
    }

    private static IPAddress ParseHost(string value) =>
        IPAddress.TryParse(value, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
            && !ip.Equals(IPAddress.Any) && !ip.Equals(IPAddress.Broadcast)
            ? ip : throw new FormatException("Enter a host IPv4 address.");

    private void OpenInternet(string remote, uint now)
    {
        var ip = ParseHost(remote);
        addressAttempts++;
        try
        {
            network.Connect(ip, now, 60000, serverPort);
            waitingId = true;
            idStart = Arithmetic.GameTicksFromMilliseconds(now);
            error = null;
            CanRetryAddress = false;
        }
        catch (System.Net.Sockets.SocketException e)
        {
            // N01 §6. Open failures allow a new address even after four attempts.
            error = e.Message;
            CanRetryAddress = true;
        }
    }

    public void RetryAddress(string remote, uint now)
    {
        if (CanRetryAddress)
        { OpenInternet(remote, now); }
    }

    private void MissingId()
    {
        waitingId = false;
        error = "The host did not assign a connection ID.";
        CanRetryAddress = addressAttempts <= 3;
    }

    private PeerTransport.Flush? reject;
    private ushort rejected;
    public bool Rejecting => reject != null;

    public void Reject(ushort connection, uint now)
    {
        if (!host || Phase != 0 || Rejecting || network.Peers.AcceptPending || connection is < 1 or > 6 ||
            !lobby.Players.Any(p => p.Connection == connection && p.Active == 1))
        {
            return;
        }
        rejected = connection;
        inbox.Header(connection, 5);
        reject = inbox.BeginFlush(now, 180000);
    }

    public void Leave()
    {
        if (!network.Peers.AcceptPending && error == null)
        {
            if (host)
            {
                inbox.Header(255, 11);
            }
            else if (network.Peers.LocalId > 0)
            {
                inbox.Header(0, 50);
            }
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
        // N01 samples the signed game clock before polling and checks the ID afterwards.
        int elapsed = unchecked((int)(Arithmetic.GameTicksFromMilliseconds(now) - idStart));
        if (!network.Pump(now))
        {
            return null;
        }
        if (waitingId && elapsed > 1240)
        {
            network.Peers.Close(0);
            MissingId();
        }
        if (error != null)
        { return error; }
        if (reject != null)
        {
            if (reject.Poll(now) == null)
            {
                return "Waiting for the rejection message to be sent…";
            }
            network.Peers.Close(rejected);
            lobby.Remove(rejected);
            reject = null;
        }
        if (queryPending)
        {
            queryPending = false;
            inbox.ResetCounts();
            queried = lobby.Query();
            queryStart = now;
            if (!queried)
            {
                error = "Unable to send the server query.";
            }
        }
        inbox.Poll(1, false, services);
        if (!host)
        {
            if (inbox.Received(12) != 0)
            {
                error = "Unable to join the running game.";
            }
            else if (inbox.Received(5) != 0)
            {
                error = "The host declined your connection.";
            }
            else if (inbox.Received(11) != 0)
            {
                error = "The host closed the lobby.";
            }
            else if (inbox.Received(17) != 0)
            {
                error = "The game has no free slots.";
            }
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

    public void Dispose()
    {
        reject?.Dispose();
        network.Dispose();
    }
}
