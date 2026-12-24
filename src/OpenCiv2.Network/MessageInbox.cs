using OpenCiv2.IO;

namespace OpenCiv2.Network;

/// <summary>N02 §§2–3. Per-process TCP/IP queues. Heartbeats bypass setup and both queue limits.</summary>
public sealed class MessageInbox(PeerTransport transport, MessageSendState sequence)
{
    private readonly Queue<(ushort Sender, Message Packet)> priority = new(), ordinary = new();
    private readonly int[] counts = new int[169];
    public PeerTransport.Flush BeginFlush(uint now, uint duration) => transport.BeginFlush(now, duration);
    private (PeerTransport.Flush Flush, Func<uint> Clock, Action? Resume)? pending;
    internal bool HasLink(int id) => transport.HasLink(id);
    public bool DisconnectedAndDrained => !transport.HasRemote && Priority == 0 && Ordinary == 0 && !WaitingForFlush;
    public bool WaitingForFlush => pending != null;

    // A synchronous N02 handler may have more packets to send after a drain.
    // Leave ingress and native writable notifications running between polls.
    public void FlushThen(Func<uint> milliseconds, uint duration, Action? resume = null)
    {
        if (pending != null)
        { throw new InvalidOperationException("Another packet handler is still flushing"); }
        uint now = milliseconds();
        pending = (BeginFlush(now, duration), milliseconds, resume);
        AdvanceFlush(now);
    }

    private void AdvanceFlush(uint now)
    {
        if (pending is not { } step || step.Flush.Poll(now) == null)
        { return; }
        pending = null;
        step.Resume?.Invoke();
    }

    public void CancelFlush()
    {
        pending?.Flush.Dispose();
        pending = null;
    }

    public int Priority => priority.Count;
    public bool PendingCancellation(ushort sender) =>
        priority.Any(entry => entry.Sender == sender && entry.Packet.Header.Kind == 50);
    public int Ordinary => ordinary.Count;
    public int PriorityPeak { get; private set; }
    public int OrdinaryPeak { get; private set; }
    public int Depth { get; private set; }
    public int PeakDepth { get; private set; }
    public ulong OrdinaryPolls { get; private set; }
    // A local setup dialog can defer dispatch while the provider continues
    // receiving frames. In particular, retain kind 156 until setup completes.
    public bool DispatchPaused { get; set; }
    public bool SetupComplete { get; set; }
    public bool Congested => Priority >= 34 || Ordinary >= 301;
    public event Action<ushort, Message>? Dispatch;
    public event Action? StartQueued;
    public event FrameHandler Relayed
    {
        add => transport.Relayed += value;
        remove => transport.Relayed -= value;
    }
    public event Action? DrawNext;
    public event Action? ReleaseDrag;
    public int Received(uint kind) => counts[kind];
    public void Increment(uint kind) => counts[kind] = unchecked(counts[kind] + 1);
    public void ResetCount(uint kind) => counts[kind] = 0;
    public void ResetCounts() => Array.Clear(counts);
    public void Clear()
    {
        ordinary.Clear();
        priority.Clear();
    }

    public bool Send(ushort destination, byte[] packet) =>
        Messages.SendDirected(packet, destination, sequence, (recipient, bytes, _) => transport.Send(recipient, bytes));

    public bool Header(ushort destination, uint kind) =>
        Send(destination, Messages.Encode(new(new(kind), new([]))));

    // N05 still visits every slot and records the aggregate send result.
    // Only the joining connection uses ReadyToStart to enter gameplay.
    public bool BroadcastReady(ushort joiningPlayer)
    {
        bool accepted = false;
        Messages.SendDirected(Messages.Encode(new(new(156), new([]))), 255, sequence,
            (recipient, bytes, size) => transport.Send(recipient, bytes, 0, joiningPlayer, out accepted, out _));
        return accepted;
    }

    // For host control packets with no receiver timeout. Only an immediate
    // IsConnected means zero bytes accepted on a still-live link. Never
    // replay an accepted or queued frame to other broadcast recipients.
    public void BroadcastControl(byte[] packet)
    {
        int refused = 0;
        Messages.SendDirected(packet, 255, sequence,
            (recipient, bytes, size) => transport.Send(recipient, bytes, 0, 0, out _, out refused));
        for (ushort id = 1; id < 7; ++id)
        {
            if ((refused & (1 << id)) != 0 && !Send(id, packet))
            { transport.Disconnect(id); }
        }
    }

    public void SendControl(ushort destination, byte[] packet)
    {
        if (destination == 255)
        { BroadcastControl(packet); }
        else if (!Send(destination, packet) && sequence.LastResult == -3 && !Send(destination, packet))
        { transport.Disconnect(destination); }
    }

    public void ControlHeader(ushort destination, uint kind) =>
        SendControl(destination, Messages.Encode(new(new(kind), new([]))));

    public void Secure(FrameView frame)
    {
        try
        {
            Enqueue((ushort)(frame.Tag >> 24), frame.Payload);
        }
        finally
        {
            if (Congested)
            {
                ReleaseDrag?.Invoke();
            }
        }
    }

    public bool Enqueue(ushort sender, ReadOnlySpan<byte> bytes)
    {
        MessageHeader header;
        try
        {
            header = Messages.DecodeHeader(bytes);
        }
        catch (DecodeException)
        {
            return false;
        }
        if (header.Kind >= counts.Length || header.Size != bytes.Length || sender > 7)
        {
            return false;
        }
        if (header.Kind is 43 or 44)
        {
            Increment(header.Kind);
            if (header.Kind == 43)
            {
                Header(sender, 44);
            }
            return true;
        }
        bool urgent = header.Kind is >= 42 and <= 102;
        var queue = urgent ? priority : ordinary;
        if (queue.Count == (urgent ? 400 : 1600))
        {
            return false;
        }
        queue.Enqueue((sender, Messages.Decode(bytes)));
        PriorityPeak = Math.Max(PriorityPeak, Priority);
        OrdinaryPeak = Math.Max(OrdinaryPeak, Ordinary);
        if (sender == 0 && !SetupComplete && header.Kind == 22)
        { StartQueued?.Invoke(); }
        return true;
    }

    /// <summary>Caller supplies live guards, native input, drawing and deferred interaction services.</summary>
    public void Poll(int budget, bool priorityOnly, PollServices services)
    {
        if (services.Mutating())
        { return; }
        if (pending is { } step)
        { AdvanceFlush(step.Clock()); }
        if (WaitingForFlush || services.Flushing())
        {
            return;
        }
        if (services.DeferredReady() && !services.Flushing())
        {
            services.DeferredInput();
        }
        PeakDepth = Math.Max(PeakDepth, ++Depth);
        try
        {
            while (budget > 0 && !DispatchPaused)
            {
                services.Draw();
                DrawNext?.Invoke();
                if (!Congested)
                {
                    services.Pump();
                    budget--;
                }
                if (!priority.TryDequeue(out var entry) && (priorityOnly || !ordinary.TryDequeue(out entry)))
                {
                    break;
                }
                uint kind = entry.Packet.Header.Kind;
                Increment(kind);
                if (kind > 53 && !SetupComplete)
                {
                    break;
                }
                Dispatch?.Invoke(entry.Sender, entry.Packet);
                if (WaitingForFlush || services.Flushing())
                { return; }
            }
            if (!priorityOnly)
            {
                services.RefreshDiscovery();
                services.Popup();
            }
        }
        finally
        {
            if (!priorityOnly)
            { OrdinaryPolls = unchecked(OrdinaryPolls + 1); }
            Depth--;
        }
    }
}

public sealed record PollServices(Func<bool> Mutating, Func<bool> Flushing, Func<bool> DeferredReady,
    Action DeferredInput, Action Draw, Action Pump, Action RefreshDiscovery, Action Popup);
