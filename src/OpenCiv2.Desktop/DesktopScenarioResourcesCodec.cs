using System.Security.Cryptography;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;

/// <summary>OC2DSK03 wraps a desktop scenario/task checkpoint with its remaining classic inputs.
/// Recorded paths are lookup identities, never filesystem authority during restoration.</summary>
internal static class DesktopScenarioResourcesCodec
{
    internal static int MaximumBytes(int checkpointLimit) => checked(checkpointLimit + ClassicGameplayResourcesCodec.MaximumBytes + 48);
    internal static bool Recognizes(ReadOnlySpan<byte> bytes) => bytes.StartsWith("OC2DSK03"u8);
    internal static byte[] Encode(byte[] checkpoint, ClassicGameplayResources resources, int checkpointLimit)
    {
        if (checkpoint.Length > checkpointLimit || !Checkpoint(checkpoint))
        { throw new InvalidDataException("Invalid desktop scenario checkpoint"); }
        byte[] captured = ClassicGameplayResourcesCodec.Encode(resources);
        var output = new ByteWriter();
        output.Append("OC2DSK03"u8);
        output.I32(checkpoint.Length);
        output.Append(checkpoint);
        output.I32(captured.Length);
        output.Append(captured);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    internal static (byte[] Checkpoint, ClassicGameplayResources Resources) Decode(ReadOnlySpan<byte> bytes, int checkpointLimit)
    {
        if (bytes.Length < 48 || bytes.Length > MaximumBytes(checkpointLimit) || !Recognizes(bytes)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid desktop scenario resources"); }
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            byte[] checkpoint = Blob(ref input, checkpointLimit).ToArray();
            var resources = ClassicGameplayResourcesCodec.Decode(Blob(ref input, ClassicGameplayResourcesCodec.MaximumBytes));
            if (!input.Remaining.IsEmpty || !Checkpoint(checkpoint))
            { throw new InvalidDataException("Invalid desktop scenario resource components"); }
            return (checkpoint, resources);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated desktop scenario resources", error); }
    }
    private static bool Checkpoint(ReadOnlySpan<byte> bytes) => bytes.StartsWith("OC2DSK01"u8) || bytes.StartsWith("OC2DSK02"u8);
    private static ReadOnlySpan<byte> Blob(ref ByteReader input, int maximum)
    {
        int count = input.I32();
        if (count < 0 || count > maximum)
        { throw new InvalidDataException("Invalid desktop scenario resource length"); }
        return input.Take(count);
    }
}
