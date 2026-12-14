using System.Text.Json;
using Avalonia;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

/// <summary>N03 native dispatcher scheduling and real countdown expiry. Authored
/// world/presentation; full hotseat authentication and modal-window joins remain separate.</summary>
internal static class DesktopTimerChecks
{
    internal static void Run(string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        var world = new GameState(new()) { PlayerPhaseActive = true };
        world.Multiplayer.LocalHuman = world.Multiplayer.NetworkTurnCiv = 1;
        world.Multiplayer.Saved.TurnTimeLimit = 1000;
        var closes = new List<string>();
        int cleared = 0, refreshed = 0, progress = 0;
        using var expiry = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var clock = new DesktopTurnClock();
        using var timer = new TurnTimer(world, new(clock.Read, clock.Schedule,
            () => closes.Add("city"), () => closes.Add("intelligence"), () => closes.Add("throne"), () => closes.Add("pedia"),
            () => { }, () => ++refreshed, () => { ++cleared; if (!world.PlayerPhaseActive) { expiry.Cancel(); } }, _ => ++progress,
            _ => throw new InvalidOperationException("Local countdown must not broadcast")));
        timer.Start();
        Thread.Sleep(125); // Sample partway to the first tick before entering the dispatcher loop.
        clock.Pause();
        var held = timer.Capture(clock.Remaining);
        Require(held is { Registered: true, CallbackPending: true, RemainingMilliseconds: > 0 and < 500, ElapsedTicks: > 0 },
            "chooser retains the elapsed fraction and remaining callback delay " + held);
        RunFor(750);
        Require(timer.Capture(clock.Remaining) == held && world.PlayerPhaseActive && closes.Count == 4 && cleared == 0,
            "chooser does not deliver a tick or close caller windows");
        clock.Resume();
        Require(timer.Registered && clock.Remaining <= held.RemainingMilliseconds && clock.Remaining > 0 && closes.Count == 4,
            "return to the caller continues the original deadline");
        Dispatcher.UIThread.MainLoop(expiry.Token);
        Require(!world.PlayerPhaseActive && timer.Seconds == 0, "native countdown expires");
        Require(timer.Registered && cleared == 1 && refreshed >= 1, "expiry retains registration without rescheduling");
        Require(string.Join(',', closes) == "city,intelligence,throne,pedia,city,intelligence,throne,pedia", "ordered start and expiry closures");
        int closeCount = closes.Count;
        RunFor(650);
        Require(closes.Count == closeCount && cleared == 1, "expired registration does not repeat");
        timer.Stop(); Require(!timer.Registered && cleared == 2, "outer stop releases expired registration");
        world.PlayerPhaseActive = true; timer.Start(); timer.Stop();
        RunFor(650);
        Require(world.PlayerPhaseActive && timer.Seconds == 1, "stopped native registration does not deliver a new tick");
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "desktop-timer.json"), JsonSerializer.Serialize(new { passed = true, cleared, refreshed, progress }));
        File.WriteAllText(Path.Combine(output, "desktop-timer.identity.json"), ApplicationIdentity.Read(typeof(DesktopTimerChecks).Assembly));
    }
    private static void RunFor(int milliseconds)
    {
        using var stop = new CancellationTokenSource(milliseconds);
        Dispatcher.UIThread.MainLoop(stop.Token);
    }
    private static void Require(bool condition, string message)
    { if (!condition) { throw new InvalidOperationException(message); } }
}
