using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public enum TurnTimerSignal { Start, Stop, Restart }

/// <summary>Native paused countdown. Elapsed ticks retain N03 rounding; the pending
/// callback delay belongs to the host scheduler. Offline/authentication time is excluded.</summary>
public sealed record TurnTimerState(int Seconds, uint Blink, uint ElapsedTicks, bool Shown,
    bool Registered, bool CallbackPending, int RemainingMilliseconds);

/// <summary>Exact host execution state for isolated replay. Unlike a saved countdown,
/// this retains the recorded clock epoch; reading it never samples the clock.</summary>
public sealed record TurnTimerReplayState(int Seconds, uint Blink, uint LastTick, bool Shown,
    bool Registered, bool CallbackPending);

/// <summary>N03 §10 environmental ports. Schedule returns null on scheduling failure.
/// Callbacks and all operations run on the owner's serialized lane; cancellation
/// releases a registration but does not retract an already delivered callback.</summary>
public sealed record TurnTimerServices(Func<uint> Clock, Func<int, Action, IDisposable?> Schedule,
    Action CloseCity, Action CloseIntelligence, Action CloseThrone, Action CloseCivilopedia,
    Action InvalidateCaption, Action RefreshInformation, Action ClearProgress, Action<int> ShowProgress,
    Action<TurnTimerSignal> Broadcast);

/// <summary>N03 §10 countdown shared by local hotseat and later network hosts.
/// Registration and display state belong to this trusted host, not classic saves.
/// The host must close retained windows through their actual operation replies.
/// This object never submits an End Turn command or changes unit orders.</summary>
public sealed class TurnTimer(GameState world, TurnTimerServices services) : IDisposable
{
    private IDisposable? registration;
    private bool disposed, callbackPending;
    public int Seconds { get; set; }
    public uint Blink { get; set; }
    public uint LastTick { get; set; }
    public bool Shown { get; set; }
    public bool Registered => registration is not null;
    public TurnTimerReplayState InspectReplay() => new(Seconds, Blink, LastTick, Shown, Registered, callbackPending);

    /// <summary>Bootstrap an isolated replay timer with its independently recreated
    /// registration. No clock read, scheduling, window closure or gameplay step occurs.</summary>
    public void RestoreReplay(TurnTimerReplayState saved, IDisposable? restoredRegistration)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(saved);
        if (Registered || saved.Registered != (restoredRegistration is not null) || saved.CallbackPending && !saved.Registered)
        { throw new ArgumentException("Invalid timer replay registration or state"); }
        Seconds = saved.Seconds;
        Blink = saved.Blink;
        LastTick = saved.LastTick;
        Shown = saved.Shown;
        callbackPending = saved.CallbackPending;
        registration = restoredRegistration;
    }

    /// <summary>Deliver the callback associated with a scheduler registration. The
    /// host retains its identity even when cancellation raced with delivery.</summary>
    public void DeliverScheduledCallback()
    {
        if (!disposed)
        { callbackPending = false; Tick(); }
    }

    private void CloseWindows()
    {
        services.CloseCity();
        services.CloseIntelligence();
        services.CloseThrone();
        services.CloseCivilopedia();
    }
    private void Publish(int delay = 500)
    {
        registration?.Dispose();
        callbackPending = true;
        registration = services.Schedule(delay, DeliverScheduledCallback);
        if (registration is null)
        { callbackPending = false; }
    }

    public TurnTimerState Capture(int remainingMilliseconds)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var saved = new TurnTimerState(Seconds, Blink, unchecked(services.Clock() - LastTick), Shown,
            Registered, callbackPending, callbackPending ? remainingMilliseconds : 0);
        Validate(saved);
        return saved;
    }

    public static void Validate(TurnTimerState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.CallbackPending && !saved.Registered || saved.RemainingMilliseconds is < 0 or > 500
            || !saved.CallbackPending && saved.RemainingMilliseconds != 0)
        { throw new ArgumentException("Invalid native turn timer state"); }
    }

    /// <summary>Install into an unregistered timer after authentication. No start/reset,
    /// window closure, broadcast or game step runs. The host supplies a fresh clock epoch.</summary>
    public void Restore(TurnTimerState saved)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Validate(saved);
        if (Registered)
        { throw new InvalidOperationException("Stop the timer before restoring state"); }
        callbackPending = false;
        Seconds = saved.Seconds;
        Blink = saved.Blink;
        Shown = saved.Shown;
        LastTick = unchecked(services.Clock() - saved.ElapsedTicks);
        if (saved.CallbackPending)
        {
            Publish(saved.RemainingMilliseconds);
            if (!Registered)
            { throw new InvalidOperationException("Could not restore the pending turn timer"); }
        }
        else if (saved.Registered)
        { registration = new RetainedRegistration(); }
    }
    private sealed class RetainedRegistration : IDisposable
    { public void Dispose() { } }
    private void Broadcast(TurnTimerSignal signal, bool notify)
    {
        if (notify && world.Globals.Multiplayer >= GameMode.Tcp)
        { services.Broadcast(signal); }
    }
    public void Start(bool notify = false)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (world.Multiplayer.NetworkTurnCiv == world.Multiplayer.LocalHuman)
        { CloseWindows(); }
        Seconds = world.Multiplayer.Saved.TurnTimeLimit / 1000;
        Blink = 0;
        services.InvalidateCaption();
        services.RefreshInformation();
        Publish();
        LastTick = services.Clock();
        Broadcast(TurnTimerSignal.Start, notify);
    }
    public void Stop(bool notify = false)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (world.Multiplayer.NetworkTurnCiv == world.Multiplayer.LocalHuman)
        { CloseWindows(); }
        if (registration is not null)
        {
            registration.Dispose();
            registration = null;
            callbackPending = false;
            services.ClearProgress();
            if (world.PlayerPhaseActive)
            { Broadcast(TurnTimerSignal.Stop, notify); }
        }
    }
    public void Resume(bool notify = false)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        CloseWindows();
        if (Seconds != 0 && Shown)
        {
            Publish();
            LastTick = services.Clock();
            Broadcast(TurnTimerSignal.Restart, notify);
        }
    }
    public void Tick()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (world.Multiplayer.Saved.TurnTimeLimit == 0)
        { return; }
        Blink ^= 1;
        if (Blink != 0)
        {
            if (Seconds != 0)
            {
                int elapsedTicks = unchecked((int)(services.Clock() - LastTick));
                // F01's 53-bit significand: this bounded division and addition
                // have no extended-exponent overflow/underflow distinction.
                double elapsed = elapsedTicks / 60.0;
                int rounded = (int)(elapsed + 0.5);
                Seconds = Math.Max(0, unchecked(Seconds - rounded));
                LastTick = services.Clock();
            }
            if (Seconds == 0)
            {
                CloseWindows();
                world.PlayerPhaseActive = false;
                services.ClearProgress();
                return;
            }
            services.RefreshInformation();
        }
        int percent = Arithmetic.Divide32(unchecked(Seconds * 100000), world.Multiplayer.Saved.TurnTimeLimit);
        services.ShowProgress(percent);
        Publish();
    }
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        registration?.Dispose();
        registration = null;
        callbackPending = false;
    }
}
