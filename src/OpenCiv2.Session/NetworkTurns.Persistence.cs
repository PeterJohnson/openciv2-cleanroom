using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    // N03 §2. Resolve the live byte before deciding whether to run the
    // global pass. Initialization leaves the saved resume fields intact.
    private void SelectHostResume()
    {
        byte start = unchecked((byte)World.Multiplayer.ResumeCiv);
        byte candidate = start;
        if (start != 0)
        {
            var alive = World.Globals.CivsAlive;
            while (!alive.Contains(candidate & 31))
            {
                candidate = unchecked((byte)(candidate + 1));
                if (candidate == 8)
                { candidate = 0; }
                // Outside the ordinary eight seats, wrapping back into
                // that range makes the initial byte unreachable.
                if (candidate == start || start >= 8 && candidate == 0 && alive.Count == 0)
                {
                    World.PendingEndReason = EndReason.LocalSpace;
                    break;
                }
            }
        }
        resume = World.Multiplayer.ResumeCiv = candidate;
    }

    private void ClearResume()
    {
        takeover = false;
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
