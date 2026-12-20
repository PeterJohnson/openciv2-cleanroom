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
}
