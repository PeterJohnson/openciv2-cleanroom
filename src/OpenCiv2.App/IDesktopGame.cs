using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

/// <summary>Trusted desktop lifetime and execution ports shared by local game modes.
/// Views and command controls obtain gameplay observations only through Player.</summary>
public interface IDesktopGame : IDisposable
{
    IPlayerClient? Player { get; }
    bool Ready { get; }
    bool Busy { get; }
    bool Stopped { get; }
    bool CanSave { get; }
    IWorldEditor? Editor => null;
    GameRuleIdentity RuleIdentity { get; }
    string ModeName { get; }
    string SavePath { get; }
    int ScenarioScriptCount { get; }
    bool ScenarioScriptsEnabled { get; }
    bool AdvanceOne();
    bool RetireCommand(CommandId command);
    CoreSaveStatus Save();
    string? NativeSavePath => null;
    bool CanSaveNative => false;
    CoreSaveStatus SaveNative() => throw new NotSupportedException("Native saving is unavailable");
    void NotifyExecutionBoundary();
    void MarkInstalled();
    void Suspend() { }
    void Resume() { }
    IDesktopAutomation? AttachAutomation(SessionPanel panel, Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback);
}
