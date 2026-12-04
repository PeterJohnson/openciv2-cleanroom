using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    public const int MaximumThroneBytes = 1024 * 1024;
    private static ReadOnlySpan<byte> ThroneStateMagic => "OC2THR01"u8;
    public static byte[] EncodeThrone(GlobalTurnOperationState saved)
    {
        GlobalTurnOperation.ValidateState(saved);
        var output = new ByteWriter();
        output.Append(ThroneStateMagic);
        var global = saved.Global;
        var upgrade = global.Upgrade;
        output.I16(global.AccelerationSelection);
        Write(output, global.Call);
        output.I16(global.Turn);
        output.I32(upgrade.Civilization);
        Flag(output, upgrade.Overlays);
        output.I16(upgrade.Progress);
        output.Append(upgrade.Room.ToArray());
        Write(output, global.PresentationFailures);
        Flag(output, saved.Text is not null);
        if (saved.Text is { } text)
        { Write(output, text.Introduction); Write(output, text.Selection); }
        Write(output, saved.Prompt);
        Require(output.Count <= MaximumThroneBytes - 32, "throne checkpoint byte budget exceeded");
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    public static GlobalTurnOperationState DecodeThrone(ReadOnlySpan<byte> bytes)
    {
        Require(bytes.Length is >= 64 and <= MaximumThroneBytes && bytes.StartsWith(ThroneStateMagic)
            && SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]), "invalid throne checkpoint envelope");
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            short acceleration = input.I16();
            string call = Required(ReadString(ref input));
            short turn = input.I16();
            var upgrade = new ThroneUpgradeState(input.I32(), Flag(ref input), input.I16(), new(input.Take(10).ToArray()));
            var failures = Required(ReadOwnedListString(ref input));
            var text = Flag(ref input) ? new ThroneUpgradeText(ReadString(ref input), ReadString(ref input)) : null;
            var saved = new GlobalTurnOperationState(new(acceleration, call, turn, upgrade, failures), text, Required(ReadInteractionSpec(ref input)));
            Require(input.Remaining.IsEmpty, "trailing throne checkpoint bytes");
            GlobalTurnOperation.ValidateState(saved);
            return saved;
        }
        catch (Exception error) when (error is ArgumentException or DecodeException or OverflowException)
        { throw new InvalidDataException("Invalid throne checkpoint", error); }
    }
    private static void WriteThroneRound(ByteWriter output, PendingRoundCommand command)
    {
        Write(output, command.Actor);
        Write(output, command.Request);
        Write(output, command.Descriptor);
        Write(output, command.Update);
        Write(output, command.Input);
        var round = command.Round;
        Write(output, round.CompletedRounds);
        output.I32(round.Civilization);
        Write(output, round.Failure);
        Flag(output, round.InputHandled);
        Block(output, EncodeThrone(Required(round.Entry?.Global)), MaximumThroneBytes);
    }
    private static PendingRoundCommand ReadThroneRound(ref ByteReader input)
    {
        var actor = Required(ReadCommandActor(ref input));
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var accepted = ReadOperationInput(ref input);
        long rounds = ReadInt64(ref input);
        int civilization = input.I32();
        string failure = Required(ReadString(ref input));
        bool handled = Flag(ref input);
        var global = DecodeThrone(Block(ref input, MaximumThroneBytes));
        var entry = new SinglePlayerTurnEntryState(global.Global.AccelerationSelection, global.Global.Call, 1, "", false, false, null) { Global = global };
        return new(actor, request, descriptor, update, accepted, new(rounds, civilization, failure, handled, entry));
    }
}
