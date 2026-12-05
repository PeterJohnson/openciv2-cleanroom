using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    // A private descriptor, never installed in the player command registry. The round
    // is the authority owner; no frontend is needed during entry, AI work or concealment.
    private static readonly CommandDescriptor HotseatRoundDescriptor = new(1, "host.hotseat-round",
        "Continue the host-owned local round.", AccessClass.Player, new([]), HotseatRoundHost.ResultSchema);
    private static readonly CommandDescriptor HotseatLoadDescriptor = new(1, "host.hotseat-load",
        "Complete loading before hotseat play.", AccessClass.Player, new([]), HotseatRoundHost.ResultSchema);

    internal static bool IsHotseatDescriptor(CommandDescriptor descriptor)
        => descriptor == HotseatRoundDescriptor || descriptor == HotseatLoadDescriptor;
    internal static bool IsHotseatRoundDescriptor(CommandDescriptor descriptor) => descriptor == HotseatRoundDescriptor;

    internal CommandUpdate SubmitHotseatRound(HotseatRoundHost round, ParticipantId noticeRecipient, bool inputHandled)
        => SubmitHotseatWork(round, noticeRecipient, HotseatRoundDescriptor, () => round.BeginOwnedSegment(inputHandled));

    internal CommandUpdate SubmitHotseatLoad(HotseatRoundHost round, ParticipantId noticeRecipient, Func<IContinuation> create)
        => SubmitHotseatWork(round, noticeRecipient, HotseatLoadDescriptor, create);

    private CommandUpdate SubmitHotseatWork(HotseatRoundHost round, ParticipantId noticeRecipient, CommandDescriptor descriptor, Func<IContinuation> create)
    {
        state.RequireActive();
        if (state.Advancing || state.Pending || state.Requests.Count != 0 || state.Replies.Count != 0)
        { throw new InvalidOperationException("Settle pending commands before continuing the hotseat round"); }
        if (state.SinglePlayer is not null || state.Replay is not null || state.SingleReplay is { Hotseat: false })
        { throw new InvalidOperationException("Single-player owners and replay profiles cannot execute hotseat rounds"); }
        if (!state.Participants.TryGetValue(noticeRecipient.Value, out var recipient) || recipient.Connection is not null)
        { throw new ArgumentException("Round notices require an existing local participant", nameof(noticeRecipient)); }
        // Reserve a round segment or a deferred load continuation before queueing.
        // No game step runs here; cancellation/failure/disposal releases it once.
        var id = Correlation(state);
        var segment = create();
        var definition = new CommandDefinition(descriptor, (_, _, _) => new("host_only"),
            _ => throw new InvalidOperationException("A queued round already owns its segment"));
        var record = new CommandRecord(null, new(descriptor.Name, new([])), definition,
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
