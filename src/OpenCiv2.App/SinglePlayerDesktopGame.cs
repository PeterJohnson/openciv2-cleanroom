using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

/// <summary>Native lifetime and save ports. Controllers receive Game.Player only.</summary>
public sealed class SinglePlayerDesktopGame(SinglePlayerGame game, Func<CoreSaveStatus> save, string savePath,
    SinglePlayerDesktopPresentation presentation, Action? release = null) : IDesktopGame
{
    private bool disposed;
    private IDesktopGameContinuation? continuation;
    public bool CanSave => continuation?.CanSave ?? Game.CanSaveContinuation;
    public IPlayerClient Player => Game.Player;
    public bool Ready => Game.Ready;
    public bool Busy => Game.Busy;
    public bool Stopped => Game.Stopped;
    public GameRuleIdentity RuleIdentity => Game.RuleIdentity;
    public string ModeName => "Single player";
    public int ScenarioScriptCount => Game.DeclaredScenarioScripts.Count;
    public bool ScenarioScriptsEnabled => Game.ScenarioScriptsEnabled;
    public bool AdvanceOne() => Game.AdvanceOne();
    public bool RetireCommand(CommandId command) => Game.RetireCommand(command);
    public void SetContinuation(IDesktopGameContinuation value)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (continuation is not null)
        { throw new InvalidOperationException("Desktop continuation already attached"); }
        continuation = value ?? throw new ArgumentNullException(nameof(value));
    }
    internal IDesktopAutomation? AttachAutomation(SessionPanel panel,
        Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback)
    { NotifyExecutionBoundary(); return continuation?.Attach(panel) ?? fallback?.Invoke(Game, panel); }
    IDesktopAutomation? IDesktopGame.AttachAutomation(SessionPanel panel,
        Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback) => AttachAutomation(panel, fallback);
    /// <summary>Owner-only final capture, after controllers stop but before game disposal.</summary>
    public event Action? Disposing;
    /// <summary>The candidate became the desktop's active game; canceled candidates never publish this.</summary>
    public event Action? Installed;
    /// <summary>Serialized checkpoint opportunity before/after engine pumping and before task execution or retirement.</summary>
    public event Action? ExecutionBoundary;
    internal void NotifyExecutionBoundary() => ExecutionBoundary?.Invoke();
    void IDesktopGame.NotifyExecutionBoundary() => NotifyExecutionBoundary();
    /// <summary>Game and media have released their resources.</summary>
    public event Action? Disposed;
    internal void MarkInstalled() => Installed?.Invoke();
    void IDesktopGame.MarkInstalled() => MarkInstalled();
    public SinglePlayerGame Game { get; } = game;
    public string SavePath { get; } = savePath;
    /// <summary>Attach before the first input, retaining view changes that callbacks can read.</summary>
    public SinglePlayerReplayRecorder BeginReplayRecording(string initializationSha256, string scriptSha256,
        IPlatformClock? clock = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return Game.BeginReplayRecording(initializationSha256, scriptSha256, clock,
            captureView: presentation.CaptureReplayView, compactAdvances: true);
    }
    public SinglePlayerReplayViewHost ReplayViewHost => presentation.ReplayViewHost;
    public CoreSaveStatus Save()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return continuation?.Save() ?? save();
    }
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        try
        {
            try
            { Disposing?.Invoke(); }
            finally
            {
                try
                { continuation?.Dispose(); }
                finally { Game.Dispose(); }
            }
        }
        finally
        {
            try
            { release?.Invoke(); }
            finally { Disposed?.Invoke(); }
        }
    }
}
