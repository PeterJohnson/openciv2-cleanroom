using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // N03 §10 and F01 arithmetic. Authored clocks/schedulers, not native timer traces.
    private sealed class TimerRegistration(Action cancel) : IDisposable
    {
        public void Dispose() => cancel();
    }
    private sealed class TurnTimerFixture : IDisposable
    {
        public readonly GameState World;
        public readonly TurnTimer Timer;
        public readonly List<string> Log = [];
        public readonly List<Action> Delivered = [];
        public uint Clock;
        public bool FailSchedule;
        public int ExpectedDelay = 500;
        public Action<string>? During;
        public Func<uint>? ReadClock;
        public TurnTimerFixture(GameState? world = null)
        {
            World = world ?? new(new());
            if (world is null)
            {
                World.Globals.Multiplayer = GameMode.Hotseat;
                World.Multiplayer.LocalHuman = World.Multiplayer.NetworkTurnCiv = 1;
                World.Multiplayer.Saved.TurnTimeLimit = 60_000;
                World.PlayerPhaseActive = true;
            }
            Timer = new(World, new(() => { Effect("clock"); return ReadClock?.Invoke() ?? Clock; },
                (delay, callback) =>
                {
                    Equal(ExpectedDelay, delay); Effect("schedule"); Delivered.Add(callback);
                    return FailSchedule ? null : new TimerRegistration(() => Effect("cancel"));
                }, () => Effect("city"), () => Effect("intelligence"), () => Effect("throne"), () => Effect("pedia"),
                () => Effect("caption"), () => Effect("information"), () => Effect("clear"),
                percent => Effect("progress:" + percent), signal => Effect("broadcast:" + signal)));
        }
        private void Effect(string value) { Log.Add(value); During?.Invoke(value); }
        public void Dispose() => Timer.Dispose();
    }
    private static void TurnTimerLifecycle()
    {
        using var f = new TurnTimerFixture(); var t = f.Timer; t.Blink = 7; t.Seconds = 9;
        f.Clock = 120; t.Start(true);
        Equal("city,intelligence,throne,pedia,caption,information,schedule,clock", string.Join(',', f.Log));
        Equal((60, 0u, 120u, true), (t.Seconds, t.Blink, t.LastTick, t.Registered));
        t.Blink = 2; f.Log.Clear(); t.Stop(true);
        Equal("city,intelligence,throne,pedia,cancel,clear", string.Join(',', f.Log));
        Equal((60, 2u, false), (t.Seconds, t.Blink, t.Registered));
        f.Log.Clear(); t.Stop();
        Equal("city,intelligence,throne,pedia", string.Join(',', f.Log));
        f.Log.Clear(); t.Resume();
        Equal("city,intelligence,throne,pedia", string.Join(',', f.Log));
        t.Shown = true; t.Seconds = -1; f.Clock = 200; f.Log.Clear(); t.Resume();
        Equal("city,intelligence,throne,pedia,schedule,clock", string.Join(',', f.Log));
        Equal((-1, 2u, 200u), (t.Seconds, t.Blink, t.LastTick));
        f.World.Multiplayer.NetworkTurnCiv = 2; f.Log.Clear(); t.Start();
        Equal("caption,information,cancel,schedule,clock", string.Join(',', f.Log));
        // Selection of the close sequence survives a changed actor in its first child.
        f.World.Multiplayer.NetworkTurnCiv = 1;
        f.During = kind => { if (kind == "city") { f.World.Multiplayer.LocalHuman = 3; } };
        f.Log.Clear(); t.Stop();
        Equal("city,intelligence,throne,pedia,cancel,clear", string.Join(',', f.Log));
    }
    private static void TurnTimerArithmetic()
    {
        foreach (var (ticks, remaining) in new (int, int)[] { (29, 10), (30, 9), (89, 9), (90, 8),
            (-29, 10), (-30, 10), (-89, 10), (-90, 11), (int.MaxValue, 0), (int.MinValue, 35791403) })
        {
            using var f = new TurnTimerFixture(); f.Timer.Seconds = 10; f.Clock = unchecked((uint)ticks);
            f.Timer.Tick(); Equal(remaining, f.Timer.Seconds);
        }
        using var wrap = new TurnTimerFixture(); wrap.Timer.Seconds = 10;
        wrap.Timer.LastTick = uint.MaxValue - 29; wrap.Clock = 0; wrap.Timer.Tick();
        Equal(9, wrap.Timer.Seconds);
        using var percentage = new TurnTimerFixture(); percentage.World.Multiplayer.Saved.TurnTimeLimit = 30_000;
        percentage.Timer.Seconds = 30_000; percentage.Timer.Blink = 1; percentage.Timer.Tick();
        Equal(true, percentage.Log.Contains("progress:-43165"));
        Equal(false, percentage.Log.Contains("clock"));
        using var high = new TurnTimerFixture(); high.Timer.Seconds = 10; high.Timer.Blink = 2;
        high.Clock = 60; high.Timer.Tick(); high.Clock = 120; high.Timer.Tick();
        Equal((8, 2u), (high.Timer.Seconds, high.Timer.Blink));
    }
    private static void TurnTimerLiveReads()
    {
        using var f = new TurnTimerFixture(); int reads = 0; f.Timer.Seconds = 10;
        f.ReadClock = () =>
        {
            if (++reads == 1) { f.Timer.Seconds = 20; f.Timer.LastTick = 1000; return 1060; }
            return 2000;
        };
        f.Timer.Tick(); Equal((19, 2000u), (f.Timer.Seconds, f.Timer.LastTick));
        f.During = kind => { if (kind == "information") { f.World.Multiplayer.Saved.TurnTimeLimit = 0; } };
        f.Timer.Blink = 0; f.Log.Clear();
        Throws<DivideByZeroException>(() => f.Timer.Tick());
        Equal(true, f.Log.Contains("information")); Equal(false, f.Log.Contains("schedule"));
        f.During = null; f.Timer.Blink = 1; f.Timer.Seconds = 67108864; // Wrapped product = i32 minimum.
        f.World.Multiplayer.Saved.TurnTimeLimit = -1;
        Throws<OverflowException>(() => f.Timer.Tick());
    }
    private static void TurnTimerExpiryAndQueuedCallback()
    {
        using var f = new TurnTimerFixture(); f.Timer.Start(); var delivered = f.Delivered[0];
        f.Clock = 3600; f.Log.Clear(); delivered();
        Equal(0, f.Timer.Seconds); Equal(false, f.World.PlayerPhaseActive); Equal(true, f.Timer.Registered);
        Equal("clock,clock,city,intelligence,throne,pedia,clear", string.Join(',', f.Log));
        f.World.Multiplayer.Saved.TurnTimeLimit = 0; f.Log.Clear(); delivered();
        Equal(0, f.Log.Count); Equal(1u, f.Timer.Blink); Equal(true, f.Timer.Registered);
        f.Timer.Stop(); Equal(false, f.Timer.Registered);
        // Stop does not retract a callback already delivered by the scheduler.
        f.World.Multiplayer.Saved.TurnTimeLimit = 60_000; f.Timer.Seconds = 5; f.Timer.Blink = 0;
        f.Clock = 3660; f.Log.Clear(); delivered();
        Equal(4, f.Timer.Seconds); Equal(true, f.Timer.Registered);
        f.Timer.Dispose(); f.Log.Clear(); delivered(); Equal(0, f.Log.Count);
    }
    private static void TurnTimerSchedulingAndSignals()
    {
        using var f = new TurnTimerFixture(); f.World.Globals.Multiplayer = GameMode.Tcp;
        f.FailSchedule = true; f.Timer.Start(true);
        Equal(false, f.Timer.Registered); Equal("broadcast:Start", f.Log[^1]);
        f.Log.Clear(); f.Timer.Stop(true); Equal(false, f.Log.Any(v => v.StartsWith("broadcast:")));
        f.FailSchedule = false; f.Timer.Shown = true; f.Timer.Resume(true);
        Equal("broadcast:Restart", f.Log[^1]);
        f.During = kind => { if (kind == "clear") { f.World.PlayerPhaseActive = false; } };
        f.Log.Clear(); f.Timer.Stop(true); Equal(false, f.Log.Contains("broadcast:Stop"));
        f.During = null; f.Timer.Start();
        f.During = kind => { if (kind == "clear") { f.World.PlayerPhaseActive = true; } };
        f.Log.Clear(); f.Timer.Stop(true); Equal("broadcast:Stop", f.Log[^1]);
        // Cancellation can publish a replacement, but Stop clears that replacement too.
        f.During = null; f.Timer.Start(); bool replace = true;
        f.During = kind => { if (kind == "cancel" && replace) { replace = false; f.Timer.Resume(); } };
        f.Timer.Stop(); Equal(false, f.Timer.Registered);
    }
    private static void HotseatOwnerTimerExpiry()
    {
        using var owner = new HotseatOwnerFixture(); owner.Options.Timer = _ => 2;
        TurnTimerFixture? clock = null;
        owner.Services = owner.Services with
        {
            Handoff = owner.Services.Handoff with
            { StartHumanTimer = () => clock!.Timer.Start(), StopHumanTimer = () => clock!.Timer.Stop() }
        };
        var game = owner.Start()!;
        using var timer = clock = new(owner.Runtime.World);
        PumpHotseatOwner(game, () => game.CanSave);
        Equal(60, timer.Timer.Seconds); Equal(true, timer.Timer.Registered);
        var outgoing = game.Player!;
        var units = outgoing.OwnUnits();
        timer.Clock = 3600; timer.Delivered[0]();
        Equal(false, game.NeedsInput); Equal(false, game.CanSave);
        Equal(false, owner.Runtime.World.PlayerPhaseActive);
        Equal(true, units.Records.SequenceEqual(outgoing.OwnUnits().Records));
        var rejected = outgoing.Submit(new(LocalGameplaySession.EndTurn, new([])));
        Equal(CommandStatus.Rejected, rejected.Status);
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        CheckRevoked(outgoing, AccessFailure.Revoked);
        Equal(60, timer.Timer.Seconds); Equal(true, timer.Timer.Registered);
    }
    private static void HotseatTimerAcceptedReply()
    {
        using var owner = new HotseatOwnerFixture(); owner.Options.Timer = _ => 2;
        TurnTimerFixture? clock = null;
        var load = owner.Services.LoadGameplay;
        owner.Services = owner.Services with
        {
            LoadGameplay = (runtime, starts) =>
            {
                runtime.RegisterCommand(CommandDefinitionFor(_ => DecisionContinuation()));
                return load(runtime, starts);
            },
            Handoff = owner.Services.Handoff with
            { StartHumanTimer = () => clock!.Timer.Start(), StopHumanTimer = () => clock!.Timer.Stop() }
        };
        var game = owner.Start()!;
        using var timer = clock = new(owner.Runtime.World);
        PumpHotseatOwner(game, () => game.CanSave);
        var player = game.Player!; int gold = owner.Runtime.World.Civilizations[1].Gold;
        var command = player.Submit(CommandRequestFor()).Correlation.Command;
        PumpHotseatOwner(game, () => game.Decision?.Interaction is not null);
        Equal(gold - 5, owner.Runtime.World.Civilizations[1].Gold);
        Equal(true, player.Reply(game.Decision!.Interaction!.Id, 4).Accepted);
        timer.Clock = 3600; timer.Delivered[0]();
        // Timer expiry must not revoke the accepted reply or replay its committed prefix.
        PumpHotseatOwner(game, () => RequiredResult(player, command).Status.Terminal());
        Equal(CommandStatus.Completed, RequiredResult(player, command).Status);
        Equal(gold - 1, owner.Runtime.World.Civilizations[1].Gold);
        PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
        CheckRevoked(player, AccessFailure.Revoked);
        Equal(gold - 1, owner.Runtime.World.Civilizations[1].Gold);
    }
}
