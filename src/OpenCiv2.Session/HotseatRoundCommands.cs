using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    // A private descriptor, never installed in the player command registry. The round
    // is the authority owner; no frontend is needed during entry, AI work or concealment.
    private static readonly CommandDescriptor HotseatRoundDescriptor = new(1, "host.hotseat-round",
        "Continue the host-owned local round.", AccessClass.Player, new([]), HotseatRoundHost.ResultSchema);

    internal CommandUpdate SubmitHotseatRound(HotseatRoundHost round, ParticipantId noticeRecipient, bool inputHandled)
    {
        state.RequireActive();
        if (state.Advancing || state.Pending || state.Requests.Count != 0 || state.Replies.Count != 0)
        { throw new InvalidOperationException("Settle pending commands before continuing the hotseat round"); }
        if (state.SinglePlayer is not null || state.Replay is not null || state.SingleReplay is not null)
        { throw new InvalidOperationException("Single-player owners and replay profiles cannot execute hotseat rounds"); }
        if (!state.Participants.TryGetValue(noticeRecipient.Value, out var recipient) || recipient.Connection is not null)
        { throw new ArgumentException("Round notices require an existing local participant", nameof(noticeRecipient)); }
        // BeginSegment reserves the retained owner before queueing. It performs no game
        // step; cancellation, execution failure and runtime disposal release it once.
        var id = Correlation(state);
        var segment = round.BeginOwnedSegment(inputHandled);
        var definition = new CommandDefinition(HotseatRoundDescriptor, (_, _, _) => new("host_only"),
            _ => throw new InvalidOperationException("A queued round already owns its segment"));
        var record = new CommandRecord(null, new(HotseatRoundDescriptor.Name, new([])), definition,
            EmptyUpdate(id, CommandStatus.Pending))
        { HotseatRound = round, HotseatNoticeRecipient = recipient, Continuation = segment };
        state.Commands.Add(id.Command.Value, record);
        state.Ready.Enqueue(new(id.Command, new()));
        return Snapshot(record);
    }

    internal CommandUpdate? HotseatRoundResult(HotseatRoundHost round, CommandId command)
    {
        state.RequireActive();
        return state.Commands.TryGetValue(command.Value, out var record) && ReferenceEquals(record.HotseatRound, round)
            ? Snapshot(record) : null;
    }
}
