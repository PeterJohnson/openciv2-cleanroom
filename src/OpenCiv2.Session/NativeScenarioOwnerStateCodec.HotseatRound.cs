using OpenCiv2.Base;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    // OC2HOT06 replaces the human-input fields with this host event boundary.
    private static void WriteHotseatRound(ByteWriter output, NativeHotseatRoundState saved)
    {
        Flag(output, saved.NormalSeat.HasValue);
        if (saved.NormalSeat is { } seat)
        { Write(output, seat); }
        Flag(output, saved.TemporaryAccess);
        var command = saved.Command;
        Write(output, command.NoticeRecipient);
        Write(output, command.Request);
        Write(output, command.Descriptor);
        Write(output, command.Update);
        Write(output, command.Input);
        Write(output, command.Session.AdmittedCivilization);
        var round = command.Session.Round;
        Write(output, round.CompletedRounds);
        Write(output, round.Civilization);
        Write(output, round.SavedActor);
        Write(output, round.Failure);
        Flag(output, round.InputHandled);
        if (round.Notices is { } notices)
        { WriteRoundNotices(output, notices); return; }
        var entry = Required(round.Entry);
        Write(output, entry.Call);
        Write(output, entry.Stage);
        Write(output, entry.Failure);
        Flag(output, entry.Quit);
        Flag(output, entry.Completed);
        Write(output, entry.Trigger);
        Write(output, entry.NoHumans);
        Budget(output);
    }

    private static NativeHotseatRoundState ReadHotseatRound(ref ByteReader input, bool notices = false)
    {
        ParticipantId? seat = Flag(ref input) ? ReadParticipantId(ref input) : null;
        bool temporary = Flag(ref input);
        var recipient = ReadParticipantId(ref input);
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var accepted = ReadOperationInput(ref input);
        int? admitted = ReadNullableInt32(ref input);
        long rounds = ReadInt64(ref input);
        int civilization = input.I32();
        byte? actor = ReadNullableByte(ref input);
        string failure = Required(ReadString(ref input));
        bool handled = Flag(ref input);
        if (notices)
        {
            var noticeRound = new HotseatRoundEventState(rounds, civilization, actor, failure, handled, null) { Notices = ReadRoundNotices(ref input) };
            return new(new(recipient, request, descriptor, update, accepted, new(admitted, noticeRound)), seat, temporary);
        }
        var entry = new HotseatTurnEntryState(Required(ReadString(ref input)), input.I32(), Required(ReadString(ref input)),
            Flag(ref input), Flag(ref input), ReadScenarioTriggerOperationState(ref input), ReadInteractionSpec(ref input));
        return new(new(recipient, request, descriptor, update, accepted,
            new(admitted, new(rounds, civilization, actor, failure, handled, entry))), seat, temporary);
    }
}
