using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Native lifetime and save ports. Controllers receive Game.Player only.</summary>
public sealed class SinglePlayerDesktopGame(SinglePlayerGame game, Func<CoreSaveStatus> save, string savePath,
    Action? release = null) : IDisposable
{
    private bool disposed;
    public SinglePlayerGame Game { get; } = game;
    public string SavePath { get; } = savePath;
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
        { Game.Dispose(); }
        finally { release?.Invoke(); }
    }
}
