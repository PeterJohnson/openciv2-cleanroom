using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private void ClearResume()
    {
        resume = 0;
        World.Multiplayer.ResumeCiv = World.Multiplayer.Saved.ResumeCiv = 0;
        World.Multiplayer.ResumeEvent = World.Multiplayer.Saved.ResumeEvent = 0;
    }

    public bool CanSave => !Stopped && !Transferring && !scheduled && stage == Stage.Human &&
        NeedsInput && !runtime.HasPendingCommands;

    public LocalPasswordChange BeginPasswordChange()
    {
        if (!CanSave)
        {
            throw new InvalidOperationException("A password change requires the local player.");
        }
        return new(World, Local, () => timer.Stop(true), () =>
        {
            timer.Resume(true);
            Synchronize();
        });
    }

    public CoreSaveStatus SaveClassic(string path, IFileStorage storage, ClassicFileState files, MapPoint cursor)
    {
        if (!CanSave)
        {
            throw new InvalidOperationException("A network save requires a settled local input phase.");
        }
        files.Cursor = cursor;
        return ClassicGameFiles.Save(runtime, files, path, false, storage);
    }
}
