using System.Buffers.Binary;
using OpenCiv2.Network;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // N01 §5, N02 §2 and Appendix A. Authored byte offsets and list transitions.
    private static void DiscoveryExchange()
    {
        byte[] request = [], response = [];
        var client = new Discovery("10.0.0.1", new(), (bytes, _) => (request = bytes.ToArray()).Length);
        var info = new GameAdvertisement("10.0.0.2", "Zulu", "Player")
        {
            Open = 1,
            Alive = GameAdvertisement.Mask(8),
            Players = GameAdvertisement.Mask(2),
            Timer = 90,
            Flags = 0x8000,
            StartYear = -4000,
            Phase = -1
        };
        var host = new Discovery(info.Address, new(), (bytes, _) => (response = bytes.ToArray()).Length)
        {
            Advertise = () => info
        };
        Equal(true, client.Search());
        Equal(116, request.Length);
        Equal(1u, BinaryPrimitives.ReadUInt32LittleEndian(request.AsSpan(112)));
        host.Receive(request, 0);
        Equal(408, response.Length);
        BytesEqual("Zulu"u8.ToArray(), response[228..232]);
        Equal((byte)3, response[297]);
        Equal((short)-1, BinaryPrimitives.ReadInt16LittleEndian(response.AsSpan(404)));
        client.Receive(response, 10);
        Equal(true, client.Dirty);
        Equal(0, client.Games.Count);
        client.Listing = true;
        client.Receive(response, 11);
        Equal(info, client.Games.Single().Info);
        Equal(true, info.Selectable());
        Equal(false, info.Selectable(2));
        var id = client.Games[0].Id;
        info = info with { Address = "10.0.0.3", Game = "alpha" };
        host.Receive(request, 12);
        response[48] = (byte)'X';
        client.Receive(response, 12);
        Equal(1, client.Games.Count);
        host.Receive(request, 12);
        response.AsSpan(48, 32).CopyTo(response.AsSpan(80));
        client.Receive(response, 12);
        Equal(1, client.Games.Count);
        host.Receive(request, 12);
        client.Receive(response, 12);
        Equal(info, client.Games[0].Info);
        info = info with { Address = "10.0.0.2", Game = "A" };
        host.Receive(request, 13);
        client.Receive(response, 13);
        Equal(id, client.Games[0].Id);
        client.Expire(73, 1);
        Equal(info, client.Games.Single().Info);
        client.Expire(74, 1);
        Equal(0, client.Games.Count);
    }
}
