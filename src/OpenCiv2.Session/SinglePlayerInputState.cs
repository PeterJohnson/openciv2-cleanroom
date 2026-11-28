using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

/// <summary>Trusted owner state between human input segments. InputHandled records a completed
/// player command whose input has not yet been consumed by the round. The matching world,
/// process, RNG, call scope, gameplay inputs and scenario commands are separate state.</summary>
public sealed record SinglePlayerInputState(bool InputHandled, SinglePlayerRoundInputState Round);

public sealed partial class SessionRuntime
{
    private SinglePlayerSession SinglePlayerInputHost(bool restoring)
    {
        state.RequireActive();
        if (state.Advancing || state.SinglePlayer is null
            || state.Commands.Values.Any(c => !c.Update.Status.Terminal() && (restoring || c.PlayerActor is not null))
            || state.Requests.Count != 0 || state.Replies.Count != 0)
        { throw new InvalidOperationException("Single-player input state requires a host between player commands"); }
        return state.SinglePlayer;
    }

    /// <summary>Captures the round and its accepted-input latch on the serialized owner lane.
    /// Suspended scenario commands may coexist but must be persisted separately. Player commands,
    /// including a choice with an accepted queued reply, must finish first. No command is pumped.</summary>
    public SinglePlayerInputState CaptureSinglePlayerInput() => SinglePlayerInputHost(false).CaptureInput();

    /// <summary>Seeds a fresh, initialized single-player graph over its separately restored world.
    /// No commands may be pending. Does not replay setup, load completion, upkeep or player orders;
    /// retained scenario commands/authority must be installed separately before resuming the owner.</summary>
    public void RestoreSinglePlayerInput(SinglePlayerInputState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        var host = SinglePlayerInputHost(true);
        if (state.Revision == ulong.MaxValue)
        { throw new OverflowException("World observation revision exhausted"); }
        host.RestoreInput(saved);
        state.Publish();
    }
}

public sealed partial class SinglePlayerSession
{
    private void RequireInputState()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (failed || !Initialized || current is not null)
        { throw new InvalidOperationException("Single-player input state requires an initialized, settled host"); }
    }

    internal bool CanCaptureRound(IContinuation? continuation) => !disposed && !failed && Initialized && current is null
        && !inputHandled && continuation is Scoped scoped && rounds.OwnsEventSegment(scoped.RetainedChild(this));
    internal SinglePlayerRoundEventState CaptureRound(IContinuation continuation)
    {
        if (!CanCaptureRound(continuation))
        { throw new InvalidOperationException("Only the pending round event command can capture its segment"); }
        return rounds.CaptureEvent();
    }
    internal IContinuation RestoreRound(SinglePlayerRoundEventState saved)
    {
        RequireInputState();
        var segment = rounds.RestoreEvent(saved);
        inputHandled = false;
        // Neither the command's admission nor its execution factory may run a second time.
        return new Scoped(this, _ => throw new InvalidOperationException("Restored round admission cannot restart"),
            _ => throw new InvalidOperationException("Restored round execution cannot restart"), false, segment);
    }

    internal SinglePlayerInputState CaptureInput()
    {
        RequireInputState();
        return new(inputHandled, rounds.CaptureInput());
    }

    internal void RestoreInput(SinglePlayerInputState saved)
    {
        RequireInputState();
        rounds.RestoreInput(saved.Round);
        inputHandled = saved.InputHandled;
    }
}
