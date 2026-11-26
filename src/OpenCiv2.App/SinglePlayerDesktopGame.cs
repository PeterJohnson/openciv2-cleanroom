using OpenCiv2.Base;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Native lifetime and save ports. Controllers receive Game.Player only.</summary>
public sealed class SinglePlayerDesktopGame(SinglePlayerGame game, Func<CoreSaveStatus> save, string savePath,
    SinglePlayerDesktopPresentation presentation, Action? release = null) : IDisposable
{
    private bool disposed;
    /// <summary>Owner-only final capture, after controllers stop but before game disposal.</summary>
    public event Action? Disposing;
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
        return save();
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
            finally { Game.Dispose(); }
        }
        finally { release?.Invoke(); }
    }
}
