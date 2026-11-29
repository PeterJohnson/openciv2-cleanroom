using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

/// <summary>Trusted hotseat input continuation. This is scheduler state, not a complete save
/// or an authentication capability. World/process/RNG state, participant bindings, commands,
/// private caches and timer deadline must be persisted and admitted by the enclosing owner.</summary>
public sealed record HotseatInputState(bool InputHandled, bool AdvanceRequested, int AdmittedCivilization,
    HotseatRoundInputState Round);

/// <summary>Session locals around an admitted host event. Private access and command
/// delivery remain with the enclosing owner; no player input phase is implied.</summary>
public sealed record HotseatSessionEventState(int? AdmittedCivilization, HotseatRoundEventState Round);

public sealed partial class SessionRuntime
{
    /// <summary>Capture on the serialized owner lane after player and host commands settle.
    /// Scenario commands may coexist but are not included. Does not pump or consume input.</summary>
    public HotseatInputState CaptureHotseatInput()
    {
        state.RequireActive();
        if (state.Advancing || state.LocalGameplay is not HotseatSession host
            || state.Requests.Count != 0 || state.Replies.Count != 0
            || state.Commands.Values.Any(c => c.Scenario is null && !c.Update.Status.Terminal()))
        { throw new InvalidOperationException("Hotseat input capture requires settled player and host commands"); }
        return host.CaptureInput();
    }
}

public sealed partial class HotseatSession
{
    private static SessionRuntime RequireInputWorld(SessionRuntime runtime, HotseatInputState? saved, bool initializing,
        HotseatSessionEventState? pending = null)
    {
        RequireMode(runtime, GameMode.Hotseat);
        if (pending is not null)
        {
            ValidateEvent(pending);
            if (saved is not null || initializing || !runtime.World.TurnLoopActive)
            { throw new ArgumentException("Hotseat event restoration requires its own active round boundary"); }
        }
        if (saved is null)
        { return runtime; }
        if (initializing)
        { throw new ArgumentException("Native input restoration cannot also initialize a classic load"); }
        HotseatRoundHost.ValidateInput(saved.Round);
        var world = runtime.World;
        if (saved.AdmittedCivilization is < 0 or >= EntityLimits.Civilizations
            || saved.AdmittedCivilization != world.Multiplayer.LocalHuman
            || saved.AdmittedCivilization != world.Globals.TurnCiv
            || saved.AdmittedCivilization != saved.Round.Civilization
            || saved.AdmittedCivilization != saved.Round.Human.Observer
            || saved.Round.Fallback || saved.Round.NextCivilization != saved.Round.Civilization + 1
            || !world.Globals.HumanPlayers.Contains(saved.AdmittedCivilization)
            || !world.Multiplayer.HotseatParticipants.Contains(saved.AdmittedCivilization)
            || !world.TurnLoopActive)
        { throw new ArgumentException("Hotseat input state does not match the saved human phase"); }
        return runtime;
    }

    internal static void ValidateEvent(HotseatSessionEventState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        HotseatRoundHost.ValidateEventState(saved.Round);
        if (saved.AdmittedCivilization is < 0 or >= EntityLimits.Civilizations)
        { throw new ArgumentException("Invalid admitted hotseat civilization"); }
    }

    internal bool CanCaptureRound(IContinuation? continuation) => !disposed && !failed && Initialized && !initializeOnly
        && current is null && !PasswordChangeActive && !inputHandled && advanceRequested
        && continuation is Scoped scoped && scoped.RetainedChild(this) is RoundStep step
        && rounds.OwnsEventSegment(step.RetainedChild(this));

    internal HotseatSessionEventState CaptureRound(IContinuation continuation)
    {
        if (!CanCaptureRound(continuation))
        { throw new InvalidOperationException("Only the pending hotseat round can capture its event"); }
        return new(admittedCivilization, rounds.CaptureEvent());
    }

    internal IContinuation RestoreRound(HotseatSessionEventState saved)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ValidateEvent(saved);
        if (failed || !Initialized || initializeOnly || current is not null || PasswordChangeActive)
        { throw new InvalidOperationException("Hotseat round restoration requires an initialized idle session"); }
        var segment = rounds.RestoreOwnedEvent(saved.Round);
        admittedCivilization = saved.AdmittedCivilization;
        inputHandled = false;
        advanceRequested = true;
        return segment;
    }

    internal HotseatInputState CaptureInput()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (failed || !Initialized || initializeOnly || current is not null || PasswordChangeActive || admittedCivilization is null)
        { throw new InvalidOperationException("Hotseat input capture requires an initialized human phase"); }
        var saved = new HotseatInputState(inputHandled, advanceRequested, admittedCivilization.Value, rounds.CaptureInput());
        _ = RequireInputWorld(runtime, saved, false);
        return saved;
    }
}
