using OpenCiv2.Network;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static readonly PollServices LobbyPoll = new(() => false, () => false, () => false,
        () => { }, () => { }, () => { }, () => { }, () => { });

    // N01 §§3, 6–8, 10. PlayerNode precedes Internet ServerQuery, the host chooses the slot.
    private static void NetworkLobbyRegistration()
    {
        using var server = new SimulatedPeer(901, true);
        using var client = new SimulatedPeer(902, false);
        var incoming = new MessageInbox(server.Transport, new());
        var replies = new MessageInbox(client.Transport, new());
        server.Transport.Secure += incoming.Secure;
        client.Transport.Secure += replies.Secure;
        var host = new NetworkLobby(incoming, true, "10.0.0.1", "Host")
        {
            Information = () => new("10.0.0.1", "Internet", "Host")
        };
        var guest = new NetworkLobby(replies, false, "10.0.0.2", "Guest");
        client.Transport.Connected += guest.Connected;
        incoming.Dispatch += host.Dispatch;
        replies.Dispatch += guest.Dispatch;
        client.Join(server.Transport, 1, 0);
        Equal(1, host.Count);
        Equal(true, guest.Query());
        int up = 0, down = 1;
        void Exchange()
        {
            while (up < client.Upstream.Attempts.Count)
            {
                server.Transport.Receive(1, client.Upstream.Attempts[up++], 600);
            }
            incoming.Poll(10, false, LobbyPoll);
            while (down < client.Downstream.Attempts.Count)
            {
                client.Transport.Receive(0, client.Downstream.Attempts[down++], 600);
            }
            replies.Poll(10, false, LobbyPoll);
        }
        Exchange();
        Equal(2, host.Count);
        Equal("Guest", host.Players[1].Name);
        Equal(GameAdvertisement.ClassicVersion, guest.Answer!.Version);
        Equal(true, host.PublishList());
        Exchange();
        Equal(1, guest.LocalSlot);
        Equal(true, host.Players.SequenceEqual(guest.Players));
        guest.RequestNation(3, 2);
        // N01 §8 puts leader before civilization on the wire.
        BytesEqual(new byte[] { 2, 0, 0, 0, 3, 0, 0, 0 }, client.Upstream.Attempts[^1][28..36]);
        Exchange();
        Equal(1, replies.Received(38));
        Equal((ushort)8, guest.Claimed);
        guest.RequestNation(3, 2);
        // N01 §8 puts leader before civilization on the wire.
        BytesEqual(new byte[] { 2, 0, 0, 0, 3, 0, 0, 0 }, client.Upstream.Attempts[^1][28..36]);
        Exchange();
        Equal(1, replies.Received(39));
        Equal((ushort)8, host.Claimed);
        guest.RequestNation(3, 2, true);
        Exchange();
        Equal((ushort)0, guest.Claimed);
        host.RequestNation(4, 1);
        host.RequestNation(4, 1);
        Equal((ushort)0, host.Claimed);
        Equal(5, incoming.Received(42));
    }

    // N02 §§2–3. Heartbeat bypass, setup stop, priority and budget under congestion.
    private static void NetworkPollOrder()
    {
        using var server = new SimulatedPeer(903, true);
        using var client = new SimulatedPeer(904, false);
        client.Join(server.Transport, 1, 0);
        var queue = new MessageInbox(server.Transport, new());
        byte[] Header(uint kind) => Messages.Encode(new(new(kind), new([])));
        queue.Enqueue(1, Header(18));
        queue.Enqueue(1, Header(54));
        queue.Enqueue(1, Header(43));
        Equal(1, queue.Received(43));
        BytesEqual(Wire.EncodeFrame(0x00010000, Header(44)), client.Downstream.Attempts[^1]);
        queue.Poll(2, false, LobbyPoll);
        Equal(1, queue.Received(54));
        Equal(1, queue.Ordinary);
        int pumps = 0;
        for (int i = 0; i < 400; i++)
        {
            Equal(true, queue.Enqueue(1, Header(47)));
        }
        Equal(false, queue.Enqueue(1, Header(47)));
        queue.Poll(1, false, LobbyPoll with { Mutating = () => true });
        Equal(400, queue.Priority);
        queue.Poll(1, false, LobbyPoll with { Pump = () => pumps++ });
        Equal(1, pumps);
        Equal(32, queue.Priority);
        Equal(368, queue.Received(47));
        Equal(1, queue.Ordinary);
        queue.Poll(33, true, LobbyPoll);
        Equal(1, queue.Ordinary);
        queue.Poll(1, false, LobbyPoll);
        Equal(1, queue.Received(18));
    }
}
