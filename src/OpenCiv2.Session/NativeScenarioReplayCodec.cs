using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>OC2NRP01: initial native engine owner plus a scenario-audited input journal (v6–v10). Decoding is inert;
/// neither checksums nor recorded grants authorize replay execution.</summary>
public static class NativeScenarioReplayCodec
{
    public const int MaximumBytes = NativeScenarioOwnerStateCodec.MaximumBytes + SinglePlayerReplayCodec.MaximumBytes + 48;
    private static ReadOnlySpan<byte> Magic => "OC2NRP01"u8;
    public static byte[] Encode(NativeScenarioReplayDocument document)
    {
        Validate(document);
        byte[] replay = SinglePlayerReplayCodec.Encode(document.Replay);
        var w = new ByteWriter();
        w.Append(Magic);
        w.I32(document.Owner.Count);
        w.Append(document.Owner.ToArray());
        w.I32(replay.Length);
        w.Append(replay);
        w.Append(SHA256.HashData(w.ToArray()));
        return w.ToArray();
    }
    public static NativeScenarioReplayDocument Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 48 or > MaximumBytes || !bytes.StartsWith(Magic)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid native scenario replay envelope"); }
        try
        {
            var r = new ByteReader(bytes[8..^32]);
            int length = r.I32();
            if (length is < 1 or > NativeScenarioOwnerStateCodec.MaximumBytes)
            { throw new InvalidDataException("Invalid replay owner length"); }
            var owner = new OwnedList<byte>(r.Take(length).ToArray());
            length = r.I32();
            if (length is < 1 or > SinglePlayerReplayCodec.MaximumBytes)
            { throw new InvalidDataException("Invalid replay tape length"); }
            var replay = SinglePlayerReplayCodec.Decode(r.Take(length));
            if (!r.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native replay bytes"); }
            var document = new NativeScenarioReplayDocument(owner, replay);
            Validate(document);
            return document;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native scenario replay", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid native scenario replay", error); }
    }
    private static void Validate(NativeScenarioReplayDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Owner.Count is < 1 or > NativeScenarioOwnerStateCodec.MaximumBytes)
        { throw new InvalidDataException("Invalid replay owner length"); }
        var initialization = document.Replay.Initialization;
        if (initialization.Parameters.Count != 1 || initialization.Parameters[0] is not { Name: "services", Value: CommandValue.Text services }
            || initialization != NativeScenarioReplay.Initialization(document.Owner, initialization.EngineSha256, services.Value)
            || document.Replay.Tape.Initial.ScenarioSha256 is null)
        { throw new InvalidDataException("Native replay does not bind its complete owner and environment"); }
        _ = NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray());
    }
}
