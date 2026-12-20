using System.Buffers.Binary;
using OpenCiv2.IO;

namespace OpenCiv2.Network;

/// <summary>N02 ServerPath. Preserve bytes after both terminators for relay after host transfer.</summary>
public sealed record NetworkGamePath(short Kind, string Filename, string Subdirectory)
{
    private readonly byte[]? received;

    public byte[] Packet()
    {
        var bytes = new byte[540];
        Messages.InitializeHeader(bytes, 6, 540);
        received?.CopyTo(bytes, 16);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(16), Kind);
        Write(18, 260, Filename);
        Write(278, 262, Subdirectory);
        return bytes;

        void Write(int offset, int width, string value)
        {
            GameAdvertisement.WriteText(bytes, offset, value, Math.Min(width, value.Length + 1));
        }
    }

    private NetworkGamePath(byte[] body)
        : this(BinaryPrimitives.ReadInt16LittleEndian(body), GameAdvertisement.ReadText(body, 2, 260),
            GameAdvertisement.ReadText(body, 262, 262))
    {
        received = body;
    }

    public static NetworkGamePath Decode(Message message)
    {
        if (message.Header.Kind != 6 || message.Body.Count != 524)
        { throw new DecodeException(0, "Expected ServerPath"); }
        return new(message.Body.ToArray());
    }
}
