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

/// <summary>Per-owner dispatcher time. A file chooser freezes physical time
/// below the replay transcript, preserving the logical N03 registration.</summary>
public sealed class DesktopTurnClock
{
    private ulong excluded;
    private ulong? paused;
    private Registration? pending;
    private ulong Now => (paused ?? SeamApp.Clock.Milliseconds) - excluded;
    public uint Read() => Arithmetic.GameTicksFromMilliseconds(unchecked((uint)Now));
    internal int Remaining => pending?.Remaining ?? 0;

    internal void Pause()
    {
        if (paused is not null)
        { throw new InvalidOperationException("The save chooser is already open"); }
        paused = SeamApp.Clock.Milliseconds;
        pending?.Disarm();
    }

    internal void Resume()
    {
        if (paused is not { } start)
        { return; }
        excluded += SeamApp.Clock.Milliseconds - start;
        paused = null;
        pending?.Arm();
    }

    public IDisposable Schedule(int delay, Action callback)
    {
        var registration = new Registration(this, Now + (uint)delay, callback);
        pending = registration;
        if (paused is null)
        { registration.Arm(); }
        return registration;
    }

    private sealed class Registration(DesktopTurnClock owner, ulong deadline, Action callback) : IDisposable
    {
        private IDisposable? native;
        internal int Remaining
        {
            get
            {
                ulong now = owner.Now;
                return deadline > now ? (int)(deadline - now) : 0;
            }
        }
        internal void Arm()
        {
            native = DesktopTurnTimer.Schedule(Remaining, () =>
            {
                if (owner.pending != this || owner.paused is not null)
                { return; }
                owner.pending = null;
                callback();
            });
        }
        internal void Disarm()
        {
            native?.Dispose();
            native = null;
        }
        public void Dispose()
        {
            Disarm();
            if (owner.pending == this)
            { owner.pending = null; }
        }
    }
}
