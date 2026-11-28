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

/// <summary>Trusted multi-seat persistence. Attach runs only after the saved player
/// authenticates; absent seats retain inert state until their normal handoff.</summary>
public interface IHotseatDesktopContinuation : IDisposable
{
    bool CanSave { get; }
    CoreSaveStatus Save();
    IHotseatDesktopAutomation Attach(HotseatGame game, SessionPanel panel);
}
