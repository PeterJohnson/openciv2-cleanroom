using System.Net;
using System.Net.Sockets;
using OpenCiv2.Network;
using Error = System.Net.Sockets.SocketError;
using SendError = OpenCiv2.Network.SocketError;

namespace OpenCiv2.Platform.Native;

/// <summary>N05 §§2–7. Single-dispatcher IPv4 provider. Pump during modal UI as well as ordinary play.</summary>
public sealed class DesktopNetwork : IDisposable
{
    private sealed class Writer(Socket socket, string? prefix, DesktopNetwork owner) : ISocketTransport
    {
        public SocketResult Transmit(ReadOnlySpan<byte> bytes)
        {
            var sent = socket.Send(bytes, SocketFlags.None, out var error);
            if (sent > 0 && prefix != null)
            {
                owner.Record(prefix + "-tx.bin", bytes[..sent]);
            }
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

    private readonly string? captureDirectory;
    private readonly string? timeline;
    private readonly Dictionary<Socket, string> captures = new();

    private void Record(string path, ReadOnlySpan<byte> bytes)
    {
        long tick = Environment.TickCount64;
        File.AppendAllBytes(path, bytes);
        File.AppendAllText(timeline!, FormattableString.Invariant($"{tick}\t{Path.GetFileName(path)}\t{bytes.Length}\n"));
    }

    private Writer CreateWriter(Socket socket)
    {
        if (captureDirectory == null)
        {
            return new(socket, null, this);
        }
        string prefix = Path.Combine(captureDirectory, $"tcp-{Guid.NewGuid():N}");
        captures.Add(socket, prefix);
        return new(socket, prefix, this);
    }

    private void RecordDatagram(string direction, ReadOnlySpan<byte> bytes)
    {
        if (captureDirectory != null)
        {
            Record(Path.Combine(captureDirectory, $"udp-{Guid.NewGuid():N}-{direction}.bin"), bytes);
        }
    }

    private readonly Socket?[] sockets = new Socket[7];
    private readonly byte[] buffer = new byte[32768];
    private readonly Socket udp = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private Socket? listener;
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

    public DesktopNetwork(bool host, int port = 4993, int discoveryPort = 4994, string? captureDirectory = null)
    {
        this.captureDirectory = captureDirectory;
        if (captureDirectory != null)
        {
            timeline = Path.Combine(captureDirectory, $"timeline-{Guid.NewGuid():N}.tsv");
        }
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
                Listen(port);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Listen(int port)
    {
        var socket = Tcp();
        try
        {
            socket.Bind(new IPEndPoint(IPAddress.Any, port));
            socket.Listen(6);
            listener = socket;
        }
        catch (SocketException error) when (error.SocketErrorCode == Error.AddressAlreadyInUse)
        {
            socket.Dispose();
            throw new IOException($"TCP port {port} is already in use. Close the other host or application using this port and try again.", error);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public void StopListening()
    {
        listener?.Dispose();
        listener = null;
    }

    public void Reopen(IPAddress? remote, uint now, uint timeout, int port)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        StopListening();
        Peers.Initialize(remote == null);
        if (remote == null)
        {
            Listen(port);
        }
        else
        {
            Connect(remote, now, timeout, port);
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
            Peers.Connect(CreateWriter(socket), now, timeout);
            sockets[0] = socket;
        }
        catch
        {
            captures.Remove(socket);
            socket.Dispose();
            throw;
        }
    }

    public int Broadcast(uint header, ReadOnlyMemory<byte> payload, IPEndPoint? destination = null)
    {
        var bytes = Wire.EncodeDatagram(header, (uint)payload.Length, payload, new byte[516]);
        try
        {
            int sent = udp.SendTo(bytes, destination ?? new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
            RecordDatagram("tx", bytes.AsSpan(0, sent));
            return sent;
        }
        catch (SocketException) { return -1; }
    }

    private void ReadBroadcast()
    {
        EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
        int count;
        try
        { count = udp.ReceiveFrom(buffer, ref sender); }
        catch (SocketException) { return; }
        RecordDatagram("rx", buffer.AsSpan(0, count));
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
            int id = Peers.BeginAccept(CreateWriter(socket), now);
            if (id < 0)
            {
                captures.Remove(socket);
                socket.Dispose();
            }
            else
            {
                sockets[id] = socket;
            }
        }
        catch
        {
            captures.Remove(socket);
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
                        if (captures.TryGetValue(socket, out string? prefix))
                        {
                            Record(prefix + "-rx.bin", buffer.AsSpan(0, count));
                        }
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

        if (sockets[id] is { } socket)
        {
            captures.Remove(socket);
            socket.Dispose();
        }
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
