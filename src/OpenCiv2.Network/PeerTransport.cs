using System.Buffers.Binary;

namespace OpenCiv2.Network;

/// <summary>N05 §§3–7. One process's stream table, driven by serialized provider events.
/// Providers must defer all dispatch while AcceptPending, except FinishAccept or teardown.</summary>
public sealed class PeerTransport
{
    private bool host;

    // N05 chunk capacity is local to the provider and shared by its streams.
    private readonly SendLimits limits = new();

    public PeerTransport(bool host) => Initialize(host);

    public PeerTransport(bool host, uint chunkCapacity) : this(host)
    {
        ArgumentOutOfRangeException.ThrowIfZero(chunkCapacity);
        limits.ChunkCapacity = chunkCapacity;
    }

    public void Initialize(bool asHost)
    {
        for (int i = 0; i < links.Length; i++)
        {
            Close(i);
        }
        host = asHost;
        LocalId = asHost ? 0 : -1;
        InFlush = false;
    }

    private sealed class Link(ISocketTransport socket, SendLimits limits)
    {
        public SendDependencies Output { get; } = new(socket, limits);
        public SendQueue Queue { get; } = new();
        public FrameReceiver Receiver { get; } = new();
    }

    private readonly Link?[] links = new Link[7];
    private int accepting;
    private uint started, timeout;
    public int LocalId { get; private set; }
    internal bool HasLink(int id) => (uint)id < links.Length && links[id] != null;
    public bool HasRemote => links.Any(link => link != null);
    public bool AcceptPending => accepting != 0;
    public int Count => (host ? 1 : 0) + links.Count(link => link != null);
    public event Action<int, int>? NewClient;
    public event Action<int>? Connected;
    public event Action<int>? Lost;
    public event Action<int>? Retired;
    public event FrameHandler? Secure;
    public event FrameHandler? Relayed;

    public void Connect(ISocketTransport stream, uint now, uint duration)
    {
        if (host || links[0] != null)
        {
            throw new InvalidOperationException();
        }

        links[0] = new(stream, limits);
        started = now;
        timeout = duration;
    }

    public int BeginAccept(ISocketTransport stream, uint now)
    {
        if (!host || AcceptPending)
        {
            throw new InvalidOperationException();
        }

        var id = Array.IndexOf(links, null, 1);
        if (id < 0)
        {
            return -1;
        }

        links[id] = new(stream, limits);
        accepting = id;
        started = now;
        return id;
    }

    public void FinishAccept(uint now)
    {
        if (!AcceptPending || unchecked(now - started) < 500)
        {
            return;
        }

        var id = accepting;
        accepting = 0;
        if (Write(id, Wire.IdTag, [(byte)id, 0]) != SendResult.Immediate)
        {
            Close(id);
        }

        NewClient?.Invoke(Count, id);
    }

    public void CheckTimeout(uint now)
    {
        if (!host && LocalId == -1 && links[0] != null && unchecked(now - started) >= timeout)
        {
            Close(0);
            Connected?.Invoke(-1);
        }
    }

    private SendResult Write(int id, uint tag, ReadOnlySpan<byte> payload)
    {
        var link = links[id]!;
        return link.Queue.Send(tag, payload, link.Output);
    }

    public int Send(ushort destination, ReadOnlySpan<byte> payload, uint flags = 0) =>
        Send(destination, payload, flags, 0, out _, out _);

    internal int Send(ushort destination, ReadOnlySpan<byte> payload, uint flags, ushort observe, out bool accepted, out int refused)
    {
        accepted = false;
        refused = 0;
        if (AcceptPending)
        {
            throw new InvalidOperationException();
        }

        if (destination == LocalId)
        {
            return -9;
        }

        if (host && destination == 255)
        {
            bool failed = false;
            for (ushort i = 1; i < links.Length; i++)
            {
                if (links[i] == null)
                { continue; }
                int sent = Send(i, payload, flags);
                if (i == observe)
                { accepted = sent >= 0; }
                if (sent == -3)
                { refused |= 1 << i; }
                failed |= sent < 0;
            }

            return failed ? -13 : payload.Length;
        }
        int id = host ? destination : 0;
        if (id >= links.Length || links[id] == null)
        {
            return -13;
        }

        var result = Write(id, Wire.RouteTag(LocalId, destination, flags), payload);
        if (result == SendResult.Fatal)
        {
            Disconnect(id);
        }

        return result switch
        {
            SendResult.Immediate => 2,
            SendResult.Queued => 1,
            SendResult.Fatal => -4,
            SendResult.IsConnected => -3,
            SendResult.Oversized => -1,
            _ => throw new InvalidOperationException()
        };
    }

    public bool InFlush { get; private set; }

    public Flush BeginFlush(uint now, uint duration)
    {
        InFlush = true;
        return new(this, now, duration);
    }

    /// <summary>N05 §7. One iteration per resume. Sample only after dispatch, retaining
    /// the previous count across a timeout. Nested calls share the transport flag.</summary>
    public sealed class Flush : IDisposable
    {
        private readonly PeerTransport owner;
        private readonly uint start, timeout;
        private int remaining = 1;
        private bool done;

        internal Flush(PeerTransport owner, uint start, uint timeout)
        {
            this.owner = owner;
            this.start = start;
            this.timeout = timeout;
        }

        public int? Poll(uint now, Action? dispatchOne = null)
        {
            if (done)
            {
                return remaining;
            }
            if (unchecked(now - start) < timeout)
            {
                dispatchOne?.Invoke();
                remaining = 0;
                foreach (var link in owner.links)
                {
                    remaining = unchecked(remaining + (link?.Queue.Count ?? 0));
                }
                if (remaining != 0)
                {
                    return null;
                }
            }
            Dispose();
            return remaining;
        }

        public void Dispose()
        {
            if (!done)
            {
                done = true;
                owner.InFlush = false;
            }
        }
    }

    public bool Pending(int id) => links[id]?.Queue.Count > 0;

    public void Writable(int id)
    {
        if (AcceptPending || links[id] is not { } link)
        {
            return;
        }

        link.Queue.WriteEvent(link.Output, () => Disconnect(id));
    }

    public ReceiveResult Receive(int id, ReadOnlySpan<byte> bytes, uint now)
    {
        if (AcceptPending)
        {
            throw new InvalidOperationException();
        }

        if (links[id] is not { } link)
        {
            return new(0, ReceiveStop.Closed);
        }

        return link.Receiver.Feed(bytes, frame => Route(frame, now));
    }

    private void Route(FrameView frame, uint now)
    {
        if (frame.Tag == Wire.IdTag && LocalId == -1)
        {
            if (unchecked(now - started) >= timeout)
            {
                CheckTimeout(now);
                return;
            }
            if (links[0] == null || frame.Payload.Length < 2)
            {
                return;
            }

            var id = BinaryPrimitives.ReadUInt16LittleEndian(frame.Payload);
            if (id is < 1 or > 6)
            {
                return;
            }

            LocalId = id;
            Connected?.Invoke(id);
            return;
        }
        if (frame.Tag == Wire.PingReplyTag)
        {
            return;
        }

        if (frame.Tag == Wire.PingRequestTag)
        {
            if (frame.Payload.Length < 2)
            {
                return;
            }

            int target = host ? BinaryPrimitives.ReadUInt16LittleEndian(frame.Payload) : 0;
            if (target < links.Length && links[target] != null)
            {
                Write(target, Wire.PingReplyTag, frame.Payload);
            }

            return;
        }
        var destination = (frame.Tag >> 16) & 255;
        if (!host || destination == 0)
        {
            Secure?.Invoke(frame);
        }
        else if (destination == 255 && Secure != null)
        {
            for (ushort i = 1; i < links.Length; i++)
            {
                if (links[i] != null && i != frame.Tag >> 24)
                {
                    Write(i, Wire.RouteTag(LocalId, i, frame.Tag), frame.Payload);
                }
            }

            Secure?.Invoke(frame);
        }
        else if (destination < links.Length && links[destination] != null)
        {
            Write((int)destination, frame.Tag, frame.Payload);
            Relayed?.Invoke(frame);
        }
    }

    public void Disconnect(int id)
    {
        if (links[id] == null)
        {
            return;
        }

        if (host)
        {
            Close(id);
        }

        Lost?.Invoke(id);
        if (!host)
        {
            Close(id);
        }
    }

    public void Close(int id)
    {
        if (links[id] is not { } link)
        {
            return;
        }

        links[id] = null;
        if (accepting == id)
        {
            accepting = 0;
        }

        link.Receiver.Close();
        link.Queue.Clear();
        if (!host)
        {
            LocalId = -1;
        }

        Retired?.Invoke(id);
    }
}
