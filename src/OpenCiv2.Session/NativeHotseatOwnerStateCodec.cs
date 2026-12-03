using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>OC2HOT01–12: inert, bounded native hotseat engine owner. External resources,
/// timer deadlines and tasks belong to the enclosing desktop save transaction.</summary>
public static class NativeHotseatOwnerStateCodec
{
    public const int MaximumMetadataBytes = NativeScenarioOwnerStateCodec.MaximumMetadataBytes;
    public const int MaximumArchiveBytes = GameplayArchive.MaximumBytes + GameplayArchive.MaximumResources * (4096 * 4 + 12) + 8;
    public const int MaximumBytes = NativeWorldCodec.MaximumBytes + 2 * ContentJson.MaximumBytes
        + MaximumArchiveBytes + MaximumMetadataBytes + ContentArchiveCodec.MaximumBytes + ScenarioCommandStateCodec.MaximumBytes + 79;
    private static ReadOnlySpan<byte> EditedEventsMagic => "OC2HOT09"u8;
    private static ReadOnlySpan<byte> Magic => "OC2HOT01"u8;
    private static ReadOnlySpan<byte> CursorMagic => "OC2HOT02"u8;
    private static ReadOnlySpan<byte> PlayerMagic => "OC2HOT03"u8;

    private static ReadOnlySpan<byte> ScenarioMagic => "OC2HOT04"u8;
    private static ReadOnlySpan<byte> AuthorityMagic => "OC2HOT05"u8;
    private static ReadOnlySpan<byte> RoundMagic => "OC2HOT06"u8;

    private static ReadOnlySpan<byte> HoldsMagic => "OC2HOT07"u8;

    private static ReadOnlySpan<byte> NoticeMagic => "OC2HOT12"u8;
    private static ReadOnlySpan<byte> CouncilMagic => "OC2HOT11"u8;
    private static ReadOnlySpan<byte> ForeignMagic => "OC2HOT10"u8;
    private static ReadOnlySpan<byte> RateMagic => "OC2HOT08"u8;

    public static byte[] Encode(NativeHotseatOwnerState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        NativeScenarioOwnerStateCodec.ValidateHotseat(saved);
        var output = new ByteWriter();
        if (saved.NativeScenario?.Events.EditedSounds is not null)
        { output.Append(EditedEventsMagic); }
        bool notices = saved.Round?.Command.Session.Round.Notices is not null, council = saved.Owner.Council is not null, foreign = saved.Owner.Foreign is not null, rates = saved.Owner.RateEdit is not null, holds = notices || council || foreign || rates || saved.Owner.RateHolds != default;
        output.Append(notices ? NoticeMagic : council ? CouncilMagic : foreign ? ForeignMagic : rates ? RateMagic : holds ? HoldsMagic : saved.Round is not null ? RoundMagic : saved.ScenarioScriptsEnabled ? AuthorityMagic : saved.NativeScenario is not null ? ScenarioMagic : saved.Owner.Automations.Count > 0 ? PlayerMagic : saved.Owner.FrontendSubmissionCursor.HasValue ? CursorMagic : Magic);
        if (holds || saved.Round is not null)
        {
            output.U8(saved.NativeScenario is not null ? (byte)1 : (byte)0);
            output.U8(saved.ScenarioScriptsEnabled ? (byte)1 : (byte)0);
            if (holds)
            { output.U8(saved.Round is not null ? (byte)1 : (byte)0); }
        }
        Block(output, saved.World.ToArray(), NativeWorldCodec.MaximumBytes);
        Block(output, saved.GameplayRandom.ToArray(), ContentJson.MaximumBytes);
        Block(output, saved.PresentationRandom.ToArray(), ContentJson.MaximumBytes);
        Block(output, NativeScenarioOwnerStateCodec.EncodeGameplayArchive(saved.Gameplay), MaximumArchiveBytes);
        Block(output, NativeScenarioOwnerStateCodec.EncodeHotseatMetadata(saved), MaximumMetadataBytes);
        if (saved.NativeScenario is { } native)
        { Block(output, native.Content.ToArray(), ContentArchiveCodec.MaximumBytes); }
        if (saved.NativeScenario?.Authority is { } authority)
        { Block(output, authority.Commands.ToArray(), ScenarioCommandStateCodec.MaximumBytes); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static NativeHotseatOwnerState Decode(ReadOnlySpan<byte> bytes,
        ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
    {
        bool editedEvents = bytes.StartsWith(EditedEventsMagic);
        var layout = editedEvents ? bytes[8..] : bytes;
        bool notices = layout.StartsWith(NoticeMagic), council = layout.StartsWith(CouncilMagic), foreign = layout.StartsWith(ForeignMagic), rates = layout.StartsWith(RateMagic), holds = notices || council || foreign || rates || layout.StartsWith(HoldsMagic), round = layout.StartsWith(RoundMagic), authority = layout.StartsWith(AuthorityMagic), native = authority || layout.StartsWith(ScenarioMagic),
            players = holds || round || native || layout.StartsWith(PlayerMagic), exactCursor = players || layout.StartsWith(CursorMagic);
        Require(bytes.Length is >= 60 and <= MaximumBytes && (exactCursor || layout.StartsWith(Magic)), "unsupported envelope");
        Require(SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]), "integrity failure");
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(editedEvents ? 16 : 8);
            if (holds || round)
            {
                byte hasNative = input.U8(), hasAuthority = input.U8();
                Require(hasNative <= 1 && hasAuthority <= hasNative, "invalid round content flags");
                native = hasNative != 0;
                authority = hasAuthority != 0;
                if (holds)
                {
                    byte hasRound = input.U8();
                    Require(hasRound <= 1 && (!notices || hasRound == 1) && (!(rates || foreign || council) || hasRound == 0), "invalid round flag");
                    round = hasRound != 0;
                }
            }
            var world = new OwnedList<byte>(Block(ref input, NativeWorldCodec.MaximumBytes).ToArray());
            var gameplay = new OwnedList<byte>(Block(ref input, ContentJson.MaximumBytes).ToArray());
            var presentation = new OwnedList<byte>(Block(ref input, ContentJson.MaximumBytes).ToArray());
            var archive = NativeScenarioOwnerStateCodec.DecodeGameplayArchive(Block(ref input, MaximumArchiveBytes));
            var metadata = Block(ref input, MaximumMetadataBytes);
            var content = native ? new OwnedList<byte>(Block(ref input, ContentArchiveCodec.MaximumBytes).ToArray()) : null;
            var commands = authority ? new OwnedList<byte>(Block(ref input, ScenarioCommandStateCodec.MaximumBytes).ToArray()) : null;
            var saved = NativeScenarioOwnerStateCodec.DecodeHotseatMetadata(
                metadata, world, gameplay, presentation, archive, exactCursor, players, content, commands, round, holds, rates, editedEvents, foreign, council, notices);
            Require(editedEvents == (saved.NativeScenario?.Events.EditedSounds is not null), "event binding version mismatch");
            Require(input.Remaining.IsEmpty, "trailing envelope bytes");
            byte[] worldBytes = world.ToArray();
            Require(worldBytes.Length >= 64 && (worldBytes.AsSpan().StartsWith("OC2WLD01"u8) || worldBytes.AsSpan().StartsWith("OC2WLD02"u8))
                && SHA256.HashData(worldBytes.AsSpan(0, worldBytes.Length - 32)).AsSpan().SequenceEqual(worldBytes.AsSpan(worldBytes.Length - 32)),
                "world component integrity failure");
            _ = RandomCheckpointCodec.Decode(gameplay.ToArray(), replayLimit);
            _ = RandomCheckpointCodec.Decode(presentation.ToArray(), replayLimit);
            NativeScenarioOwnerStateCodec.ValidateHotseat(saved);
            return saved;
        }
        catch (ContentException error) { throw new InvalidDataException("Invalid native hotseat content", error); }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native hotseat state", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid native hotseat metadata", error); }
    }

    private static void Require(bool valid, string message)
    { if (!valid) { throw new InvalidDataException("Native hotseat: " + message); } }
    private static void Block(ByteWriter output, ReadOnlySpan<byte> bytes, int maximum)
    {
        Require(bytes.Length <= maximum && (long)output.Count + bytes.Length + 36 <= MaximumBytes, "component byte budget exceeded");
        output.I32(bytes.Length);
        output.Append(bytes);
    }
    private static ReadOnlySpan<byte> Block(ref ByteReader input, int maximum)
    {
        int length = input.I32();
        Require(length >= 0 && length <= maximum, "invalid component length");
        return input.Take(length);
    }
}
