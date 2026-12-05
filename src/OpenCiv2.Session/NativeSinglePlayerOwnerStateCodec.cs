using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>OC2ONE01–16: inert, bounded native single-player engine owner. External resources,
/// presentation and tasks belong to the enclosing desktop save transaction.</summary>
public static class NativeSinglePlayerOwnerStateCodec
{
    public const int MaximumMetadataBytes = NativeScenarioOwnerStateCodec.MaximumMetadataBytes;
    public const int MaximumArchiveBytes = GameplayArchive.MaximumBytes + GameplayArchive.MaximumResources * (4096 * 4 + 12) + 8;
    public const int MaximumBytes = NativeWorldCodec.MaximumBytes + 2 * ContentJson.MaximumBytes
        + MaximumArchiveBytes + MaximumMetadataBytes + 68;
    private static ReadOnlySpan<byte> CaptureMoveMagic => "OC2ONE16"u8;
    private static ReadOnlySpan<byte> HutMoveMagic => "OC2ONE15"u8;
    private static ReadOnlySpan<byte> ThroneMagic => "OC2ONE14"u8;
    private static ReadOnlySpan<byte> NoticeMagic => "OC2ONE13"u8;
    private static ReadOnlySpan<byte> CouncilMagic => "OC2ONE12"u8;
    private static ReadOnlySpan<byte> ForeignMagic => "OC2ONE11"u8;
    private static ReadOnlySpan<byte> ControlMagic => "OC2ONE10"u8;
    private static ReadOnlySpan<byte> Magic => "OC2ONE01"u8;
    private static ReadOnlySpan<byte> CreationMagic => "OC2ONE02"u8;
    private static ReadOnlySpan<byte> TechnologyMagic => "OC2ONE03"u8;
    private static ReadOnlySpan<byte> DestructionMagic => "OC2ONE09"u8;
    private static ReadOnlySpan<byte> UnitEditorMagic => "OC2ONE08"u8;
    private static ReadOnlySpan<byte> RateMagic => "OC2ONE07"u8;
    private static ReadOnlySpan<byte> GovernmentMagic => "OC2ONE06"u8;
    private static ReadOnlySpan<byte> CompletionMagic => "OC2ONE05"u8;
    private static ReadOnlySpan<byte> ResearchMagic => "OC2ONE04"u8;
    private static bool HasCreation(NativeSinglePlayerOwnerState saved) =>
        saved.RoundCommand?.Round.Entry?.Trigger?.Trigger.Dispatch?.Phase == OpenCiv2.Core.ScenarioDispatchPhase.Creation;

    public static byte[] Encode(NativeSinglePlayerOwnerState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        NativeScenarioOwnerStateCodec.ValidateSinglePlayer(saved);
        var output = new ByteWriter();
        if (NativeScenarioOwnerStateCodec.HasControlState(saved.Owner, saved.Input))
        { output.Append(ControlMagic); }
        output.Append(saved.Owner.ArrivalMove?.Move.Movement.Finish.Capture is not null ? CaptureMoveMagic : saved.Owner.ArrivalMove is not null ? HutMoveMagic : saved.RoundCommand?.Round.Entry?.Global is not null ? ThroneMagic : saved.RoundCommand?.Round.Notices is not null ? NoticeMagic : saved.Owner.Council is not null ? CouncilMagic : saved.Owner.Foreign is not null ? ForeignMagic : saved.Owner.Destruction is not null ? DestructionMagic : saved.Owner.UnitCreation is not null ? UnitEditorMagic : saved.Owner.RateEdit is not null ? RateMagic : NativeScenarioOwnerStateCodec.HasGovernmentState(saved.Owner) ? GovernmentMagic : saved.Owner.ResearchCompletion is not null ? CompletionMagic : saved.Owner.ResearchChoice is not null ? ResearchMagic : saved.Owner.Technology is not null ? TechnologyMagic : HasCreation(saved) ? CreationMagic : Magic);
        Block(output, saved.World.ToArray(), NativeWorldCodec.MaximumBytes);
        Block(output, saved.GameplayRandom.ToArray(), ContentJson.MaximumBytes);
        Block(output, saved.PresentationRandom.ToArray(), ContentJson.MaximumBytes);
        Block(output, NativeScenarioOwnerStateCodec.EncodeGameplayArchive(saved.Gameplay), MaximumArchiveBytes);
        Block(output, NativeScenarioOwnerStateCodec.EncodeSinglePlayerMetadata(saved), MaximumMetadataBytes);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }

    public static NativeSinglePlayerOwnerState Decode(ReadOnlySpan<byte> bytes,
        ulong replayLimit = RandomCheckpointCodec.DefaultReplayLimit)
    {
        Require(bytes.Length is >= 60 and <= MaximumBytes, "unsupported envelope");
        bool control = bytes.StartsWith(ControlMagic);
        var layout = control ? bytes[8..] : bytes;
        Require(layout.StartsWith(Magic) || layout.StartsWith(CreationMagic) || layout.StartsWith(TechnologyMagic)
            || layout.StartsWith(ResearchMagic) || layout.StartsWith(CompletionMagic) || layout.StartsWith(GovernmentMagic)
            || layout.StartsWith(RateMagic) || layout.StartsWith(UnitEditorMagic) || layout.StartsWith(DestructionMagic) || layout.StartsWith(ForeignMagic) || layout.StartsWith(CouncilMagic) || layout.StartsWith(NoticeMagic) || layout.StartsWith(ThroneMagic) || layout.StartsWith(HutMoveMagic) || layout.StartsWith(CaptureMoveMagic), "unsupported owner layout");
        Require(SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]), "integrity failure");
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(control ? 16 : 8);
            var world = new OwnedList<byte>(Block(ref input, NativeWorldCodec.MaximumBytes).ToArray());
            var gameplay = new OwnedList<byte>(Block(ref input, ContentJson.MaximumBytes).ToArray());
            var presentation = new OwnedList<byte>(Block(ref input, ContentJson.MaximumBytes).ToArray());
            var archive = NativeScenarioOwnerStateCodec.DecodeGameplayArchive(Block(ref input, MaximumArchiveBytes));
            var saved = NativeScenarioOwnerStateCodec.DecodeSinglePlayerMetadata(
                Block(ref input, MaximumMetadataBytes), world, gameplay, presentation, archive, layout.StartsWith(TechnologyMagic), layout.StartsWith(ResearchMagic), layout.StartsWith(CompletionMagic), layout.StartsWith(GovernmentMagic), layout.StartsWith(RateMagic), layout.StartsWith(UnitEditorMagic), layout.StartsWith(DestructionMagic), layout.StartsWith(ForeignMagic), layout.StartsWith(CouncilMagic), layout.StartsWith(NoticeMagic), layout.StartsWith(ThroneMagic), layout.StartsWith(HutMoveMagic), layout.StartsWith(CaptureMoveMagic));
            Require(layout.StartsWith(GovernmentMagic) || layout.StartsWith(CreationMagic) == HasCreation(saved), "owner version does not match creation state");
            Require(control == NativeScenarioOwnerStateCodec.HasControlState(saved.Owner, saved.Input), "owner control version mismatch");
            Require(input.Remaining.IsEmpty, "trailing envelope bytes");
            byte[] worldBytes = world.ToArray();
            Require(worldBytes.Length >= 64 && (worldBytes.AsSpan().StartsWith("OC2WLD01"u8) || worldBytes.AsSpan().StartsWith("OC2WLD02"u8))
                && SHA256.HashData(worldBytes.AsSpan(0, worldBytes.Length - 32)).AsSpan().SequenceEqual(worldBytes.AsSpan(worldBytes.Length - 32)),
                "world component integrity failure");
            _ = RandomCheckpointCodec.Decode(gameplay.ToArray(), replayLimit);
            _ = RandomCheckpointCodec.Decode(presentation.ToArray(), replayLimit);
            NativeScenarioOwnerStateCodec.ValidateSinglePlayer(saved);
            return saved;
        }
        catch (ContentException error) { throw new InvalidDataException("Invalid native single-player content", error); }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native single-player state", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid native single-player metadata", error); }
    }

    private static void Require(bool valid, string message)
    { if (!valid) { throw new InvalidDataException("Native single-player: " + message); } }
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
