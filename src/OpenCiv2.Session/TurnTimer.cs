using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public enum TurnTimerSignal { Start, Stop, Restart }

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
    private bool disposed;
    public int Seconds { get; set; }
    public uint Blink { get; set; }
    public uint LastTick { get; set; }
    public bool Shown { get; set; }
    public bool Registered => registration is not null;

    private void CloseWindows()
    {
        services.CloseCity();
        services.CloseIntelligence();
        services.CloseThrone();
        services.CloseCivilopedia();
    }
    private void Publish()
    {
        registration?.Dispose();
        registration = services.Schedule(500, () => { if (!disposed) { Tick(); } });
    }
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
    }
}
