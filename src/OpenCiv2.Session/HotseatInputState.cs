using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

/// <summary>Trusted hotseat input continuation. This is scheduler state, not a complete save
/// or an authentication capability. World/process/RNG state, participant bindings, commands,
/// private caches and timer deadline must be persisted and admitted by the enclosing owner.</summary>
public sealed record HotseatInputState(bool InputHandled, bool AdvanceRequested, int AdmittedCivilization,
    HotseatRoundInputState Round);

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
    private static SessionRuntime RequireInputWorld(SessionRuntime runtime, HotseatInputState? saved, bool initializing)
    {
        RequireMode(runtime, GameMode.Hotseat);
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
