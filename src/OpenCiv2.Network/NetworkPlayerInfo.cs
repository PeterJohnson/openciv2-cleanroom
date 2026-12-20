using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.IO;

namespace OpenCiv2.Network;

/// <summary>N02 Appendix A. PlayerInfo is a fixed packet even when optional names are absent.</summary>
public sealed record NetworkPlayerInfo(int Civilization, int Leader, int Gender, string Name, int Style)
{
    public string? Plural { get; init; }
    public string? Adjective { get; init; }
    public OwnedList<string>? Titles { get; init; }

    public byte[] Packet()
    {
        if (Titles != null && Titles.Count != 7)
        {
            throw new ArgumentException("Seven government titles are required");
        }
        var bytes = new byte[280];
        Messages.InitializeHeader(bytes, 46, 280);
        void Set(int at, int value) => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), value);
        Set(16, Civilization);
        Set(20, Leader);
        Set(24, Gender);
        Set(28, Plural == null ? 0 : 1);
        GameAdvertisement.WriteText(bytes, 32, Name, 24);
        GameAdvertisement.WriteText(bytes, 56, Plural ?? "", 24);
        GameAdvertisement.WriteText(bytes, 80, Adjective ?? "", 24);
        Set(104, Titles == null ? 0 : 1);
        if (Titles != null)
        {
            for (int i = 0; i < 7; i++)
            {
                GameAdvertisement.WriteText(bytes, 108 + i * 24, Titles[i], 24);
            }
        }
        Set(276, Style);
        return bytes;
    }

    public static NetworkPlayerInfo Decode(Message packet)
    {
        if (packet.Header.Kind != 46 || packet.Body.Count != 264)
        {
            throw new DecodeException(0, "Expected PlayerInfo");
        }
        var bytes = packet.Body.ToArray();
        int Read(int position) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(position - 16));
        string Text(int position) => GameAdvertisement.ReadText(bytes, position - 16, 24);
        if (Read(16) is < 1 or > 7 || Read(20) is < 0 or > 20 || Read(24) is < 0 or > 1)
        {
            throw new DecodeException(16, "Invalid civilization, leader or gender");
        }
        return new(Read(16), Read(20), Read(24), Text(32), Read(276))
        {
            Plural = Read(28) != 0 ? Text(56) : null,
            Adjective = Read(28) != 0 ? Text(80) : null,
            Titles = Read(104) != 0 ? new(Enumerable.Range(0, 7).Select(i => Text(108 + i * 24))) : null
        };
    }
}
