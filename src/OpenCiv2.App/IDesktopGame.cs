using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

/// <summary>Trusted desktop lifetime and execution ports shared by local game modes.
/// Commands use Player. An explicit Editor capability supplies authorized revealed map presentation.</summary>
public interface IDesktopGame : IDisposable
{
    IPlayerClient? Player { get; }
    bool Ready { get; }
    bool Busy { get; }
    bool Stopped { get; }
    bool CanSave { get; }
    IDesktopMusic? Music => null;
    OpenCiv2.Formats.Content.NativeMenuContent? ReadMenuContent() => null;
    Action<bool>? SetEventSound => null;
    string ContentSummary => "";
    bool ExternalContent => false;
    OpenCiv2.Formats.Classic.ClassicDialogContent? ReadHeraldWarning() => null;
    OpenCiv2.Formats.Classic.ClassicMenuDocument? ReadClassicMenuContent() => null;
    IWorldEditor? Editor => null;
    MapArtSelection? BaselineArt => null;
    ClassicAssetArchive? Graphics => null;
    HeraldMovieMedia? ReadHerald(CommandId command, InteractionId interaction) => null;
    LaunchMovieMedia? ReadLaunch(CommandId command, InteractionId interaction) => null;
    EndingMovieMedia? ReadEnding(CommandId command, InteractionId interaction) => null;
    WonderMovieMedia? ReadWonderMovie(int wonder) => null;
    ThronePresentation? ReadThrone() => null;
    CreditsPages? PrepareCreditsPages() => null;
    EncyclopediaContext? PrepareEncyclopedia() => null;
    EncyclopediaPages? PrepareEncyclopediaPages() => null;
    CouncilPresentation? ReadCouncil(CommandId command, InteractionId interaction) => null;
    GameRuleIdentity RuleIdentity { get; }
    string ModeName { get; }
    string SavePath { get; }
    ManualSaveTarget? ManualSave => null;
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
