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
    {
        CheckAlive();
        state.RequireActive();
        if (state.World.Globals.Multiplayer != GameMode.Hotseat || state.Advancing)
        { throw new InvalidOperationException("Hotseat handoff requires a settled local execution lane"); }
        if (!state.Participants.ContainsKey(outgoing.Value))
        { throw new ArgumentException("Outgoing hotseat participant is not in this session", nameof(outgoing)); }
        var pending = state.Commands.Values.Where(r => r.PlayerActor?.Participant == outgoing && !r.Update.Status.Terminal()).ToArray();
        if (pending.Any(r => r.Continuation is not null || r.Executor is not null || r.ReplyTo is not null))
        { throw new InvalidOperationException("Settle outgoing player operations before handoff"); }
        if (state.Ready.Any(work => work.Input.Source?.Participant == outgoing
            && !state.Commands[work.Command.Value].Update.Status.Terminal()))
        { throw new InvalidOperationException("Apply accepted outgoing replies before handoff"); }
        foreach (var record in pending)
        { Finish(state, record, CommandStatus.Cancelled, OwnedList<NamedValue>.Empty, "hotseat_handoff"); }
        foreach (var controller in state.Leases.Values.Where(l => l.Identity.Participant == outgoing)
            .Select(l => l.Identity.Controller).ToArray())
        { Revoke(controller); }
        state.Publish();
    }
}
