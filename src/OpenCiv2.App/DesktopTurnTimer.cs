using Avalonia.Threading;
using OpenCiv2.Base;

namespace OpenCiv2.App;

/// <summary>Native graphical N03 timer ports. Scheduling and cancellation share
/// the desktop dispatcher with game pumping; no worker mutates the runtime.</summary>
public static class DesktopTurnTimer
{
    public static uint ReadClock() => Arithmetic.GameTicksFromMilliseconds(unchecked((uint)SeamApp.Clock.Milliseconds));

    public static IDisposable Schedule(int milliseconds, Action callback)
    {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(callback);
        return new Registration(milliseconds, callback);
    }
    private sealed class Registration : IDisposable
    {
        private readonly DispatcherTimer timer;
        internal Registration(int milliseconds, Action callback)
        {
            timer = new() { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            // N03 publishes a new callback after each non-expired tick. An
            // expired callback retains its logical registration without repeating.
            timer.Tick += (_, _) => { timer.Stop(); callback(); };
            timer.Start();
        }
        public void Dispose() { Dispatcher.UIThread.VerifyAccess(); timer.Stop(); }
    }
}
