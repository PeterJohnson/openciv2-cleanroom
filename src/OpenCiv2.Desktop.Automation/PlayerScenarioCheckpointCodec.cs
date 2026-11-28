using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.IO;
using OpenCiv2.Session;

internal sealed record PlayerStepSource(string Name, string Source, uint StateVersion);
internal sealed record OrdinaryPlayerCheckpoint(PlayerStepSource Definition, PlayerStepCheckpoint? Player);
internal sealed record PlayerScenarioCheckpoint(DeclaredScenarioCheckpoint Scenario, PlayerStepSource Definition,
    PlayerStepCheckpoint? Player, bool PlayerTurn);

/// <summary>Atomic native engine and ordinary/scenario step tasks. Source is inert archived
/// data; the trusted desktop must separately approve it before restoring capabilities.</summary>
internal static class PlayerScenarioCheckpointCodec
{
    internal const int MaximumBytes = DeclaredScenarioCheckpointCodec.MaximumBytes + PlayerStepCheckpointCodec.MaximumBytes + 65536 + 1024 + 62;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal static byte[] Encode(PlayerScenarioCheckpoint saved)
    {
        Validate(saved);
        var output = new ByteWriter();
        output.Append("OC2PLAY1"u8);
        Block(output, DeclaredScenarioCheckpointCodec.Encode(saved.Scenario), DeclaredScenarioCheckpointCodec.MaximumBytes);
        Block(output, Utf8.GetBytes(saved.Definition.Name), 1024);
        Block(output, Utf8.GetBytes(saved.Definition.Source), 65536);
        output.U32(saved.Definition.StateVersion);
        output.U8(saved.PlayerTurn ? (byte)1 : (byte)0);
        output.U8(saved.Player is null ? (byte)0 : (byte)1);
        if (saved.Player is { } player)
        { Block(output, PlayerStepCheckpointCodec.Encode(player), PlayerStepCheckpointCodec.MaximumBytes); }
        if (output.Count > MaximumBytes - 32)
        { throw new InvalidDataException("Player/scenario image exceeds its budget"); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    internal static PlayerScenarioCheckpoint Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 58 or > MaximumBytes || !bytes.StartsWith("OC2PLAY1"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid player/scenario image"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            var scenario = DeclaredScenarioCheckpointCodec.Decode(Block(ref input, DeclaredScenarioCheckpointCodec.MaximumBytes));
            string name = Utf8.GetString(Block(ref input, 1024)), source = Utf8.GetString(Block(ref input, 65536));
            uint version = input.U32();
            bool turn = Flag(ref input);
            var player = Flag(ref input) ? PlayerStepCheckpointCodec.Decode(Block(ref input, PlayerStepCheckpointCodec.MaximumBytes)) : null;
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing player/scenario image bytes"); }
            var saved = new PlayerScenarioCheckpoint(scenario, new(name, source, version), player, turn);
            Validate(saved);
            return saved;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated player/scenario image", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid player/scenario metadata", error); }
    }
    internal const int OrdinaryMaximumBytes = PlayerStepCheckpointCodec.MaximumBytes + 65536 + 1024 + 64;
    internal static byte[] EncodeOrdinary(OrdinaryPlayerCheckpoint saved, NativeSinglePlayerOwnerState owner)
    {
        ValidateOrdinary(saved, owner);
        var output = new ByteWriter();
        output.Append("OC2PLY01"u8);
        Block(output, Utf8.GetBytes(saved.Definition.Name), 1024);
        Block(output, Utf8.GetBytes(saved.Definition.Source), 65536);
        output.U32(saved.Definition.StateVersion);
        output.U8(saved.Player is null ? (byte)0 : (byte)1);
        if (saved.Player is { } player)
        { Block(output, PlayerStepCheckpointCodec.Encode(player), PlayerStepCheckpointCodec.MaximumBytes); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    internal static OrdinaryPlayerCheckpoint DecodeOrdinary(ReadOnlySpan<byte> bytes, NativeSinglePlayerOwnerState owner)
    {
        if (bytes.Length is < 53 or > OrdinaryMaximumBytes || !bytes.StartsWith("OC2PLY01"u8)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid ordinary player task image"); }
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            string name = Utf8.GetString(Block(ref input, 1024)), source = Utf8.GetString(Block(ref input, 65536));
            uint version = input.U32();
            var player = Flag(ref input) ? PlayerStepCheckpointCodec.Decode(Block(ref input, PlayerStepCheckpointCodec.MaximumBytes)) : null;
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing ordinary player task bytes"); }
            var saved = new OrdinaryPlayerCheckpoint(new(name, source, version), player);
            ValidateOrdinary(saved, owner);
            return saved;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated ordinary player task", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid ordinary player metadata", error); }
    }
    internal static void ValidateOrdinary(OrdinaryPlayerCheckpoint saved, NativeSinglePlayerOwnerState owner)
    {
        ValidateSource(saved.Definition);
        ValidatePlayer(saved.Definition, saved.Player, owner.PlayerAuthorizations);
    }
    internal static void ValidateSource(PlayerStepSource source)
    {
        if (string.IsNullOrWhiteSpace(source.Name) || source.Name.Contains('\0') || Utf8.GetByteCount(source.Name) > 1024
            || Utf8.GetByteCount(source.Source) > 65536 || source.StateVersion == 0)
        { throw new InvalidDataException("Invalid player step source"); }
    }
    internal static void Validate(PlayerScenarioCheckpoint saved)
    {
        DeclaredScenarioCheckpointCodec.Validate(saved.Scenario);
        ValidateSource(saved.Definition);
        ValidatePlayer(saved.Definition, saved.Player, saved.Scenario.Owner.PlayerAuthorizations);
    }
    private static void ValidatePlayer(PlayerStepSource definition, PlayerStepCheckpoint? player, OpenCiv2.Base.OwnedList<OpenCiv2.Contracts.ClientIdentity> players)
    {
        if (player is not null)
        {
            if (players.Count != 1 || players[0] != player.Identity || player.StateVersion != definition.StateVersion
                || player.ScriptSha256 != ContentIdentity.Sha256(Utf8.GetBytes(definition.Source)))
            { throw new InvalidDataException("Player step source, schema or authority changed"); }
            _ = PlayerStepCheckpointCodec.Encode(player);
        }
        else if (players.Count != 0)
        { throw new InvalidDataException("Player authority without a saved task"); }
    }
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid player/scenario flag") };
    private static void Block(ByteWriter output, ReadOnlySpan<byte> bytes, int maximum)
    {
        if (bytes.Length > maximum)
        { throw new InvalidDataException("Player/scenario block exceeds its budget"); }
        output.I32(bytes.Length);
        output.Append(bytes);
    }
    private static ReadOnlySpan<byte> Block(ref ByteReader input, int maximum)
    {
        int count = input.I32();
        if (count < 0 || count > maximum)
        { throw new InvalidDataException("Invalid player/scenario block length"); }
        return input.Take(count);
    }
}
