using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    /// <summary>Host-only outgoing-seat barrier. Running player operations must
    /// settle before handoff. Accepted local commands which have not started are
    /// cancelled without invoking their factories. All outgoing bindings are then
    /// revoked. Scenario authority and private scenario continuations remain owned
    /// by the session and can wait for the recipient's later binding.</summary>
    public void PrepareHotseatHandoff(ParticipantId outgoing)
        => ConcealHotseat(outgoing, null);

    // A foreign recipient can answer a retained player operation without keeping its
    // initiating controller alive. This does not transfer or cancel that operation.
    internal void ConcealHotseatForDecision(ParticipantId outgoing, CommandId command)
        => ConcealHotseat(outgoing, command);

    internal (CommandId Command, Interaction Interaction)? HotseatDecision()
    {
        state.RequireActive();
        var record = state.Commands.Values.Where(r => r.Update.Status == CommandStatus.AwaitingInteraction)
            .OrderBy(r => r.Update.Correlation.Command.Value).FirstOrDefault();
        return record?.Update.Interaction is { } interaction
            ? (record.Update.Correlation.Command, interaction) : null;
    }

    private void ConcealHotseat(ParticipantId outgoing, CommandId? preservedDecision)
    {
        CheckAlive();
        state.RequireActive();
        if (state.World.Globals.Multiplayer != GameMode.Hotseat || state.Advancing)
        { throw new InvalidOperationException("Hotseat handoff requires a settled local execution lane"); }
        if (!state.Participants.ContainsKey(outgoing.Value))
        { throw new ArgumentException("Outgoing hotseat participant is not in this session", nameof(outgoing)); }
        if (preservedDecision is { } command && (!state.Commands.TryGetValue(command.Value, out var waiting)
            || waiting.Update.Status != CommandStatus.AwaitingInteraction || waiting.Update.Interaction is not { } interaction
            || interaction.Recipient == outgoing))
        { throw new InvalidOperationException("Private handoff requires a settled decision for another participant"); }
        var pending = state.Commands.Values.Where(r => r.PlayerActor?.Participant == outgoing && !r.Update.Status.Terminal()).ToArray();
        if (pending.Any(r => r.Update.Correlation.Command != preservedDecision
            && (r.Continuation is not null || r.Executor is not null || r.ReplyTo is not null)))
        { throw new InvalidOperationException("Settle outgoing player operations before handoff"); }
        if (state.Ready.Any(work => work.Input.Source?.Participant == outgoing
            && !state.Commands[work.Command.Value].Update.Status.Terminal()))
        { throw new InvalidOperationException("Apply accepted outgoing replies before handoff"); }
        foreach (var record in pending.Where(r => r.Update.Correlation.Command != preservedDecision))
        { Finish(state, record, CommandStatus.Cancelled, OwnedList<NamedValue>.Empty, "hotseat_handoff"); }
        foreach (var controller in state.Leases.Values.Where(l => l.Identity.Participant == outgoing)
            .Select(l => l.Identity.Controller).ToArray())
        { Revoke(controller); }
        state.Publish();
    }
}
