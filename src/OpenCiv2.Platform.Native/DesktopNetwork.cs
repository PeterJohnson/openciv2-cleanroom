using System.Net;
using System.Net.Sockets;
using OpenCiv2.Network;
using Error = System.Net.Sockets.SocketError;
using SendError = OpenCiv2.Network.SocketError;

namespace OpenCiv2.Platform.Native;

/// <summary>N05 §§2–7. Single-dispatcher IPv4 provider. Pump during modal UI as well as ordinary play.</summary>
public sealed class DesktopNetwork : IDisposable
{
    private sealed class Writer(Socket socket) : ISocketTransport
    {
        public SocketResult Transmit(ReadOnlySpan<byte> bytes)
        {
            var sent = socket.Send(bytes, SocketFlags.None, out var error);
            return new(sent, error switch
            {
                Error.Success => SendError.None,
                Error.WouldBlock => SendError.WouldBlock,
                Error.InProgress => SendError.InProgress,
                Error.Interrupted => SendError.Interrupted,
                Error.NoBufferSpaceAvailable => SendError.NoBuffers,
                Error.IsConnected => SendError.IsConnected,
                _ => SendError.Fatal
            });
        }
    }

    private readonly Socket?[] sockets = new Socket[7];
    private readonly byte[] buffer = new byte[32768];
    private readonly Socket udp = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly Socket? listener;
    private bool connecting, disposed, pumping;
    private int next;
    public PeerTransport Peers { get; }
    public event Action<IPEndPoint, Datagram>? BroadcastReceived;
    public int Port => ((IPEndPoint)listener!.LocalEndPoint!).Port;
    public int DiscoveryPort => ((IPEndPoint)udp.LocalEndPoint!).Port;

    private static Socket Tcp() => new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
    {
        Blocking = false,
        NoDelay = true
    };

    public DesktopNetwork(bool host, int port = 4993, int discoveryPort = 4994)
    {
        Peers = new(host);
        Peers.Retired += Retire;
        try
        {
            udp.Blocking = false;
            udp.EnableBroadcast = true;
            udp.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            udp.Bind(new IPEndPoint(IPAddress.Any, discoveryPort));
            if (host)
            {
                listener = Tcp();
                listener.Bind(new IPEndPoint(IPAddress.Any, port));
                listener.Listen(6);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Connect(IPAddress address, uint now, uint timeout, int port = 4993)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (listener != null || sockets[0] != null)
        {
            throw new InvalidOperationException();
        }

        var socket = Tcp();
        try
        {
            try
            { socket.Connect(address, port); }
            catch (SocketException e) when (e.SocketErrorCode is Error.WouldBlock or Error.InProgress)
            {
                connecting = true;
            }
            Peers.Connect(new Writer(socket), now, timeout);
            sockets[0] = socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public int Broadcast(uint header, ReadOnlyMemory<byte> payload, IPEndPoint? destination = null)
    {
        var bytes = Wire.EncodeDatagram(header, (uint)payload.Length, payload, new byte[516]);
        try
        { return udp.SendTo(bytes, destination ?? new IPEndPoint(IPAddress.Broadcast, DiscoveryPort)); }
        catch (SocketException) { return -1; }
    }

    private void ReadBroadcast()
    {
        EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
        int count;
        try
        { count = udp.ReceiveFrom(buffer, ref sender); }
        catch (SocketException) { return; }
        if (count is >= 4 and <= 516)
        {
            BroadcastReceived?.Invoke((IPEndPoint)sender, Wire.DecodeDatagram(buffer.AsSpan(0, count)));
        }
    }

    private void Accept(uint now)
    {
        Socket socket;
        try
        { socket = listener!.Accept(); }
        catch (SocketException) { return; }
        try
        {
            socket.Blocking = false;
            socket.NoDelay = true;
            int id = Peers.BeginAccept(new Writer(socket), now);
            if (id < 0)
            {
                socket.Dispose();
            }
            else
            {
                sockets[id] = socket;
            }
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Returns false while the application must continue deferring events for an accept.</summary>
    public bool Pump(uint now)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (pumping)
        {
            throw new InvalidOperationException();
        }

        pumping = true;
        try
        {
            if (Peers.AcceptPending)
            {
                Peers.FinishAccept(now);
                return !Peers.AcceptPending;
            }
            Peers.CheckTimeout(now);
            if (disposed)
            {
                return true;
            }

            if (connecting && sockets[0] is { } client)
            {
                if (client.Poll(0, SelectMode.SelectError) || client.Poll(0, SelectMode.SelectWrite))
                {
                    connecting = false;
                    if ((int)client.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error)! != 0)
                    {
                        // Failed connect is reported by the ID timeout, not a lost notification.
                        Retire(0);
                    }
                }
            }
            for (int step = 0; step < 9 && !disposed; step++)
            {
                int id = next;
                next = (next + 1) % 9;
                if (id == 7)
                {
                    if (udp.Poll(0, SelectMode.SelectRead))
                    {
                        ReadBroadcast();
                    }
                }
                else if (id == 8)
                {
                    if (listener != null && listener.Poll(0, SelectMode.SelectRead))
                    {
                        Accept(now);
                    }

                    if (Peers.AcceptPending)
                    {
                        return false;
                    }
                }
                else if (!connecting && sockets[id] is { } socket)
                {
                    if (Peers.Pending(id) && socket.Poll(0, SelectMode.SelectWrite))
                    {
                        Peers.Writable(id);
                    }

                    if (sockets[id] != socket || !socket.Poll(0, SelectMode.SelectRead))
                    {
                        continue;
                    }

                    int count = socket.Receive(buffer, SocketFlags.None, out var error);
                    if (error == Error.WouldBlock)
                    {
                        continue;
                    }
                    // A successful zero-length read on a nonempty POSIX/.NET TCP buffer denotes EOF.
                    if (error != Error.Success || count == 0)
                    {
                        Peers.Disconnect(id);
                    }
                    else
                    {
                        Peers.Receive(id, buffer.AsSpan(0, count), now);
                    }
                }
            }
            return true;
        }
        finally { pumping = false; }
    }

    private void Retire(int id)
    {
        if (id == 0)
        {
            connecting = false;
        }

        sockets[id]?.Dispose();
        sockets[id] = null;
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        for (int id = 0; id < sockets.Length; id++)
        {
            Peers.Close(id);
        }

        listener?.Dispose();
        udp.Dispose();
    }
}
