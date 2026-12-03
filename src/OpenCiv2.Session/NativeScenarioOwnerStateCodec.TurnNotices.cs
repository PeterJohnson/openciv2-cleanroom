using System.Security.Cryptography;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    public const int MaximumTurnNoticeBytes = 4 * 1024 * 1024;
    private static ReadOnlySpan<byte> TurnNoticeMagic => "OC2TNT01"u8;
    public static byte[] EncodeTurnNotices(HumanTurnNoticesOperationState saved)
    {
        HumanTurnNoticesOperation.ValidateState(saved);
        var output = new ByteWriter();
        output.Append(TurnNoticeMagic);
        var notice = saved.Notice;
        output.I32(notice.Owner);
        Write(output, notice.Call);
        Flag(output, notice.PresentationFailed);
        switch (notice.Pending)
        {
            case HumanTurnNotice.CouncilInvitation invitation:
                output.U8(0);
                Write(output, invitation.City);
                Write(output, invitation.CityName);
                output.I32(invitation.Year);
                break;
            case HumanTurnNotice.Council council:
                output.U8(1);
                var s = council.Summary;
                output.I32(s.Cities);
                output.I32(s.Population);
                output.I32(s.Units);
                output.I32(s.Disorder);
                output.I32(s.Gold);
                output.I32(s.TaxRate);
                output.I32(s.ScienceRate);
                output.I32(s.Research);
                output.I32(s.Wars);
                break;
            case HumanTurnNotice.Tutorial tutorial:
                output.U8(2);
                output.I32((int)tutorial.Kind);
                Write(output, tutorial.City);
                break;
            default:
                throw new InvalidDataException("Unsupported turn notice");
        }
        Write(output, saved.Prompt);
        Write(output, saved.CouncilFailure);
        Flag(output, saved.Council is not null);
        if (saved.Council is { } child)
        { Block(output, EncodeCouncil(child), MaximumCouncilBytes); }
        Require(output.Count <= MaximumTurnNoticeBytes - 32, "turn notice byte budget exceeded");
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    public static HumanTurnNoticesOperationState DecodeTurnNotices(ReadOnlySpan<byte> bytes)
    {
        Require(bytes.Length is >= 42 and <= MaximumTurnNoticeBytes && bytes.StartsWith(TurnNoticeMagic)
            && SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]), "invalid turn notice envelope");
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            int owner = input.I32();
            string call = Required(ReadString(ref input));
            bool failed = Flag(ref input);
            HumanTurnNotice pending = input.U8() switch
            {
                0 => new HumanTurnNotice.CouncilInvitation(owner, ReadNullableCityTarget(ref input), Required(ReadString(ref input)), input.I32()),
                1 => new HumanTurnNotice.Council(new(owner, input.I32(), input.I32(), input.I32(), input.I32(), input.I32(), input.I32(), input.I32(), input.I32(), input.I32())),
                2 => new HumanTurnNotice.Tutorial(owner, (HumanTurnHint)input.I32(), ReadNullableCityTarget(ref input)),
                _ => throw new InvalidDataException("Invalid turn notice variant")
            };
            var prompt = Required(ReadInteractionSpec(ref input));
            string failure = Required(ReadString(ref input));
            var child = Flag(ref input) ? DecodeCouncil(Block(ref input, MaximumCouncilBytes)) : null;
            Require(input.Remaining.IsEmpty, "trailing turn notice bytes");
            var saved = new HumanTurnNoticesOperationState(new(owner, call, pending, failed), prompt, child, failure);
            HumanTurnNoticesOperation.ValidateState(saved);
            return saved;
        }
        catch (Exception error) when (error is ArgumentException or DecodeException or OverflowException)
        { throw new InvalidDataException("Invalid turn notice state", error); }
    }
    private static void WriteRoundNotices(ByteWriter output, HumanTurnRoundNoticeState value)
    { Flag(output, value.HumanMoved); Block(output, EncodeTurnNotices(value.Operation), MaximumTurnNoticeBytes); }
    private static HumanTurnRoundNoticeState ReadRoundNotices(ref ByteReader input)
        => new(Flag(ref input), DecodeTurnNotices(Block(ref input, MaximumTurnNoticeBytes)));
    private static void WriteNoticeRound(ByteWriter output, PendingRoundCommand? command)
    {
        Flag(output, command is not null);
        if (command is null)
        { return; }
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
        WriteRoundNotices(output, Required(round.Notices));
    }
    private static PendingRoundCommand ReadNoticeRound(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        var actor = Required(ReadCommandActor(ref input));
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var accepted = ReadOperationInput(ref input);
        var round = new SinglePlayerRoundEventState(ReadInt64(ref input), input.I32(), Required(ReadString(ref input)), Flag(ref input), null)
        { Notices = ReadRoundNotices(ref input) };
        return new(actor, request, descriptor, update, accepted, round);
    }
}
