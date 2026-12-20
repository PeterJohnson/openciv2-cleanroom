using OpenCiv2.Network;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed class NetworkFlushTests
{
    private sealed class Stream : ISocketTransport
    {
        public bool Blocked { get; set; }
        public SocketResult Transmit(ReadOnlySpan<byte> bytes) =>
            Blocked ? new(0, SocketError.WouldBlock) : new(bytes.Length);
    }

    [Fact]
    public void SampleAfterDispatchAndExpireAcrossWrap()
    {
        var peers = new PeerTransport(true);
        var first = new Stream();
        var second = new Stream();
        peers.BeginAccept(first, 0);
        peers.FinishAccept(500);
        peers.BeginAccept(second, 501);
        peers.FinishAccept(1001);
        first.Blocked = second.Blocked = true;
        peers.Send(255, [42]);
        peers.Send(1, [43]);
        using var zero = peers.BeginFlush(7, 0);
        Assert.Equal(1, zero.Poll(7, () => Assert.Fail("Zero timeout dispatched an event")));
        Assert.False(peers.InFlush);
        using var outer = peers.BeginFlush(uint.MaxValue - 1, 3);
        Assert.True(peers.InFlush);
        Assert.Null(outer.Poll(0, () =>
        {
            using var inner = peers.BeginFlush(0, 1);
            Assert.Null(inner.Poll(0));
            Assert.Equal(3, inner.Poll(1));
            Assert.False(peers.InFlush);
            peers.Close(2);
        }));
        peers.Close(1);
        Assert.Equal(2, outer.Poll(1, () => Assert.Fail("Expired flush dispatched an event")));
    }

    [Fact]
    public void QueuedTransferConfirmationSurvivesProviderClosure()
    {
        var guest = new PeerTransport(false);
        guest.Connect(new Stream(), 0, 100);
        guest.Receive(0, Wire.EncodeFrame(Wire.IdTag, [1, 0]), 1);
        var inbox = new MessageInbox(guest, new()) { SetupComplete = true };
        Assert.False(inbox.DisconnectedAndDrained);
        Assert.True(inbox.Enqueue(0, Messages.Encode(new(new(15), new([])))));
        guest.Close(0);
        Assert.False(inbox.DisconnectedAndDrained);
        var services = new PollServices(() => false, () => guest.InFlush, () => false,
            () => { }, () => { }, () => { }, () => { }, () => { });
        inbox.Poll(1, false, services);
        Assert.Equal(1, inbox.Received(15));
        Assert.True(inbox.DisconnectedAndDrained);
    }

    [Fact]
    public void WritableEventCompletesDrain()
    {
        var peers = new PeerTransport(false);
        var link = new Stream { Blocked = true };
        peers.Connect(link, 0, 100);
        peers.Receive(0, Wire.EncodeFrame(Wire.IdTag, [1, 0]), 1);
        Assert.Equal(1, peers.Send(0, [42]));
        using var flush = peers.BeginFlush(2, 5000);
        Assert.Null(flush.Poll(3));
        link.Blocked = false;
        Assert.Equal(0, flush.Poll(4, () => peers.Writable(0)));
        Assert.False(peers.InFlush);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnlockDrainPrecedesAcknowledgementAndNextDispatch(bool expire)
    {
        var host = new PeerTransport(true);
        var stream = new Stream();
        host.BeginAccept(stream, 0);
        host.FinishAccept(500);
        stream.Blocked = true;
        var queue = new MessageInbox(host, new()) { SetupComplete = true };
        var services = new PollServices(() => false, () => host.InFlush, () => false,
            () => { }, () => { }, () => { }, () => { }, () => { });
        uint now = 500;
        List<uint> order = [];
        queue.Dispatch += (sender, packet) =>
        {
            order.Add(packet.Header.Kind);
            if (packet.Header.Kind != 82)
            { return; }
            queue.Header(255, 85);
            queue.FlushThen(() => now, 60000, () =>
            {
                order.Add(84);
                queue.Header(sender, 84);
                queue.FlushThen(() => now, 5000, () => order.Add(117));
            });
        };
        Assert.True(queue.Enqueue(1, Messages.EncodeArguments(82, [1, 0, 0, 0, 0, 0], [], 0)));
        Assert.True(queue.Enqueue(1, Messages.EncodeArguments(81, [2, 0, 0, 2, 0, 0], [], 0)));
        queue.Poll(2, false, services);
        Assert.True(queue.WaitingForFlush);
        Assert.Equal(new uint[] { 82 }, order);
        now += 59999;
        queue.Poll(1, false, services);
        Assert.Equal(1, queue.Priority);
        Assert.True(queue.Enqueue(1, Messages.Encode(new(new(43), new([])))));
        Assert.Equal(1, queue.Received(43));
        if (expire)
        {
            now++;
            queue.Poll(1, false, services);
            Assert.Equal(new uint[] { 82, 84 }, order);
            Assert.True(host.InFlush);
            now += 5000;
        }
        else
        {
            stream.Blocked = false;
            host.Writable(1);
        }
        queue.Poll(1, false, services);
        queue.Poll(1, false, services);
        Assert.False(queue.WaitingForFlush);
        Assert.False(host.InFlush);
        Assert.Equal(new uint[] { 82, 84, 117, 81 }, order);
    }
}
