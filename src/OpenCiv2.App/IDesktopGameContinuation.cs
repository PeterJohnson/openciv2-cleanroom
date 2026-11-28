using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

/// <summary>Optional trusted persistence owner. Created before installation; controllers still
/// receive only their normal player/scenario capabilities.</summary>
public interface IDesktopGameContinuation : IDisposable
{
    bool CanSave { get; }
    CoreSaveStatus Save();
    IDesktopAutomation Attach(SessionPanel panel);
}
