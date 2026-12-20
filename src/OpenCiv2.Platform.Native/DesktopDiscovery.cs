using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using OpenCiv2.Base;
using OpenCiv2.Network;

namespace OpenCiv2.Platform.Native;

/// <summary>N01 §5. The LAN search owns only a UDP endpoint. Release it before opening the selected game.</summary>
public sealed class DesktopDiscovery : IGameSearch
{
    private readonly DesktopNetwork network;
    private readonly Discovery list;
    private uint next;
    public int Port => network.DiscoveryPort;
    internal static IPAddress ParseAddress(string address, string role)
    {
        // The address is published to other machines for discovery and
        // handoff. Do not turn abbreviated or octal input into another host.
        if (!IPAddress.TryParse(address, out var ip) ||
            ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
            ip.ToString() != address || ip.GetAddressBytes()[0] is 0 or >= 224)
        { throw new FormatException($"Enter a {role} IPv4 address in dotted decimal form, such as 127.0.0.1."); }
        return ip;
    }

    // N01 §4. Offer current adapter addresses for verification. The advertised
    // address remains editable and is independent of the N05 wildcard bind.
    public static string[] LocalAddresses()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up)
                .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
                .Select(entry => entry.Address)
                .Where(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                .Select(ip => ip.ToString())
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .Prepend(IPAddress.Loopback.ToString()).ToArray();
        }
        catch (Exception error) when (error is NetworkInformationException or SocketException or PlatformNotSupportedException)
        {
            return [];
        }
    }

    internal static string LocalAddress(string address) => ParseAddress(address, "local").ToString();

    // A game advertising a loopback address is reachable only on this machine.
    internal static IPEndPoint? LocalBroadcast(string address, int port) =>
        IPAddress.IsLoopback(IPAddress.Parse(address)) ? new(IPAddress.Parse("127.255.255.255"), port) : null;

    public DesktopDiscovery(string address, uint now, int port = 4994, IPEndPoint? destination = null,
        string? captureDirectory = null)
    {
        address = LocalAddress(address);
        destination ??= LocalBroadcast(address, port);
        network = new(false, discoveryPort: port, captureDirectory: captureDirectory);
        list = new(address, new(), (bytes, _) => network.Broadcast(0, bytes.ToArray(), destination)) { Listing = true };
        network.BroadcastReceived += (_, packet) => list.Receive(packet.Payload.ToArray(), ticks);
        next = unchecked(now + 50);
    }

    private uint ticks;
    public IReadOnlyList<Discovery.Entry>? Poll(uint now)
    {
        ticks = Arithmetic.GameTicksFromMilliseconds(now);
        network.Pump(now);
        if (unchecked((int)(now - next)) >= 0)
        {
            next = unchecked(now + 250);
            list.Search();
            list.Expire(ticks, 15);
        }
        if (!list.Dirty)
        {
            return null;
        }
        list.Dirty = false;
        return list.Games.ToArray();
    }

    public void Dispose() => network.Dispose();
}
