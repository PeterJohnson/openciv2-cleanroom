using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

/// <summary>Optional multi-seat task archive supplied by the automation launcher.</summary>
public interface IDesktopHotseatPersistence
{
    bool SupportsScenarioTasks => false;
    void Prepare(HotseatDesktopGame owner, DesktopHotseatTaskSave save);
    IDesktopHotseatRestore Read(byte[] bytes, NativeHotseatOwnerState engine);
}

public delegate CoreSaveStatus DesktopHotseatTaskSave(HotseatDesktopState state, byte[] tasks);

public interface IDesktopHotseatRestore
{
    OwnedList<ClientIdentity> PlayerAuthorizations { get; }
    OwnedList<ScenarioAuthorization>? ScenarioAuthorizations => null;
    bool Approve(Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation);
    void Attach(HotseatDesktopGame owner, DesktopHotseatTaskSave save);
}
