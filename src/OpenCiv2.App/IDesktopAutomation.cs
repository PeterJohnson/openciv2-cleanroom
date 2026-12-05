using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>An optional desktop task driven on the same lane as the game session.</summary>
public interface IDesktopAutomation : IDisposable
{
    DesktopAutomationState State { get; }
    void Start();
    void TogglePause();
    void Cancel();
    void Tick();
    bool Retains(CommandId command);
    /// <summary>Release revoked player tasks after an editor control change. Scenario
    /// tasks retain their independent session authority; restarting a player task is explicit.</summary>
    void PlayerControlChanged() { }
}

/// <summary>Independent scenario controls sharing the primary adapter's single Tick and lifetime.</summary>
public interface IDesktopCombinedAutomation : IDesktopAutomation
{
    DesktopAutomationState? ScenarioState { get; }
    void ToggleScenarioPause();
    void CancelScenarios();
}

/// <summary>Host-owned private task collection for one hotseat game. Conceal follows
/// controller revocation; BindPlayer follows authentication. No seat data is exposed
/// while concealed. Live tasks require a complete task continuation for native saving.</summary>
public interface IHotseatDesktopAutomation : IDesktopAutomation
{
    bool HasLiveTasks { get; }
    /// <summary>Exact active player leases owned by this trusted task host.
    /// Suspended tasks have no live lease. This authorizes capture, not replay.</summary>
    OwnedList<ClientIdentity> PlayerAuthorizations => OwnedList<ClientIdentity>.Empty;
    void Conceal();
    void BindPlayer();
}

public sealed record DesktopAutomationState(string Status, string Detail,
    bool CanStart = false, bool CanPause = false, bool CanCancel = false, bool Paused = false);
