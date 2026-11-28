using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

public sealed record ScenarioContinuation(GameRuleIdentity Identity, ContentArchive Content, ResolvedPack Pack,
    string ScenarioId, NativeEventSnapshot Events, OwnedList<byte> ClassicWorld);

/// <summary>Quiescent native scenario continuation: bound world, exact sources and S02 runtime
/// state. The owner additionally verifies installed rules before effects. No task/VM stack is stored.</summary>
public static class ScenarioContinuationCodec
{
    public const int MaximumBytes = ContentArchiveCodec.MaximumBytes + NativeEventSnapshotCodec.MaximumBytes
        + RuleContinuationCodec.MaximumSaveBytes + 128 * 1024;
    private static ReadOnlySpan<byte> Magic => "OC2SCN01"u8;
    private static ReadOnlySpan<byte> HotseatMagic => "OC2SCN02"u8;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static ResolvedPack Match(GameRuleIdentity identity, ContentArchive content, string scenario,
        NativeEventSnapshot events, ReadOnlySpan<byte> world)
    {
        var pack = content.Load();
        RuleContinuationCodec.Match(identity, pack.Gameplay.Bundle);
        if (!pack.Scenarios.Any(s => s.Id == scenario) || !pack.Components.TryGetValue("events", out var source)
            || events.Owner != source.File.Owner || events.Source != source.File.Receipt)
        { throw new InvalidDataException("Scenario continuation sources do not match the selected scenario/events."); }
        var stored = ClassicFiles.DecodeStoredSave(world);
        var globals = StateConversion.ToLive(stored.Globals);
        if (!globals.Status.HasScenario || globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat) || stored.Events is not null)
        { throw new InvalidDataException("Scenario continuation requires a local scenario world without a classic event block."); }
        return pack;
    }

    public static byte[] Encode(GameRuleIdentity identity, ContentArchive content, string scenario,
        NativeEventSnapshot events, ReadOnlySpan<byte> world)
    {
        if (world.Length is 0 or > RuleContinuationCodec.MaximumSaveBytes)
        { throw new InvalidDataException("Scenario continuation world exceeds its byte budget."); }
        Match(identity, content, scenario, events, world);
        var output = new ByteWriter();
        output.Append(ClassicFiles.DecodeStoredSave(world).Globals.Multiplayer == (short)GameMode.Hotseat ? HotseatMagic : Magic);
        void Block(ReadOnlySpan<byte> value, int maximum)
        {
            if (value.Length is 0 || value.Length > maximum || (long)output.Count + value.Length + 4 + 32 > MaximumBytes)
            { throw new InvalidDataException("Scenario continuation exceeds its byte budget."); }
            output.I32(value.Length);
            output.Append(value);
        }
        Block(GameRuleIdentityContent.Encode(identity), 64 * 1024);
        Block(ContentArchiveCodec.Encode(content), ContentArchiveCodec.MaximumBytes);
        Block(Utf8.GetBytes(scenario), 4096);
        Block(NativeEventSnapshotCodec.Encode(events), NativeEventSnapshotCodec.MaximumBytes);
        Block(world, RuleContinuationCodec.MaximumSaveBytes);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static ScenarioContinuation Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 60 or > MaximumBytes || !(bytes.StartsWith(Magic) || bytes.StartsWith(HotseatMagic)))
        { throw new InvalidDataException("Unsupported scenario continuation."); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Scenario continuation integrity failure."); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            static byte[] Block(ref ByteReader input, int maximum)
            {
                int length = input.I32();
                if (length < 1 || length > maximum)
                { throw new InvalidDataException("Invalid scenario continuation block length."); }
                return input.Take(length).ToArray();
            }
            var identity = GameRuleIdentityContent.Decode(Block(ref input, 64 * 1024));
            var content = ContentArchiveCodec.Decode(Block(ref input, ContentArchiveCodec.MaximumBytes));
            string scenario = Utf8.GetString(Block(ref input, 4096));
            var events = NativeEventSnapshotCodec.Decode(Block(ref input, NativeEventSnapshotCodec.MaximumBytes));
            byte[] world = Block(ref input, RuleContinuationCodec.MaximumSaveBytes);
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing scenario continuation bytes."); }
            var pack = Match(identity, content, scenario, events, world);
            bool hotseat = ClassicFiles.DecodeStoredSave(world).Globals.Multiplayer == (short)GameMode.Hotseat;
            if (hotseat != bytes.StartsWith(HotseatMagic))
            { throw new InvalidDataException("Scenario continuation mode does not match its envelope"); }
            return new(identity, content, pack, scenario, events, new(world));
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated scenario continuation.", error); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("Invalid scenario continuation text.", error); }
    }
}
