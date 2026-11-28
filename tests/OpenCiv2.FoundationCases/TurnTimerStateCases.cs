using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // N03 arithmetic at the native paused-owner boundary. Authentication/offline
    // time is excluded, while elapsed fractions and the next callback delay survive.
    private static void TurnTimerNativeResume()
    {
        foreach (uint blink in new uint[] { 0, 1, 2 })
            foreach (uint elapsed in new uint[] { 29, 30, 89, 90 })
            {
                using var source = new TurnTimerFixture(); source.Clock = uint.MaxValue - 70;
                source.Timer.Start(); source.Timer.Seconds = 10; source.Timer.Blink = blink; source.Timer.Shown = true;
                source.Clock = unchecked(source.Clock + elapsed);
                var saved = source.Timer.Capture(125);
                using var target = new TurnTimerFixture { Clock = 50000, ExpectedDelay = 125 };
                target.Timer.Restore(saved);
                Equal("clock,schedule", string.Join(',', target.Log));
                Equal(saved, target.Timer.Capture(125));
                target.ExpectedDelay = 500;
                for (int i = 0; i < 4; ++i)
                {
                    uint delta = i == 0 ? 8u : 30u;
                    source.Clock = unchecked(source.Clock + delta); target.Clock += delta;
                    source.Delivered[^1](); target.Delivered[^1]();
                    Equal(source.Timer.Seconds, target.Timer.Seconds); Equal(source.Timer.Blink, target.Timer.Blink);
                    Equal(source.World.PlayerPhaseActive, target.World.PlayerPhaseActive);
                    Equal(source.Timer.Capture(500), target.Timer.Capture(500));
                }
            }
    }
    private static void TurnTimerNativeAdmission()
    {
        using var source = new TurnTimerFixture(); source.Timer.Start(); source.Clock = 3600; source.Delivered[0]();
        var expired = source.Timer.Capture(99);
        Equal((true, false, 0, 0), (expired.Registered, expired.CallbackPending, expired.Seconds, expired.RemainingMilliseconds));
        using var target = new TurnTimerFixture { Clock = 12345 }; target.World.PlayerPhaseActive = false;
        target.Timer.Restore(expired); Equal("clock", string.Join(',', target.Log));
        Equal(true, target.Timer.Registered); Equal(0, target.Delivered.Count);
        Equal(expired, target.Timer.Capture(0));
        Throws<InvalidOperationException>(() => target.Timer.Restore(expired));
        target.Timer.Stop(); Equal(false, target.Timer.Registered);
        source.Timer.Stop(); var stopped = source.Timer.Capture(500);
        target.Timer.Restore(stopped); Equal(false, target.Timer.Registered);
        Equal(stopped, target.Timer.Capture(0));
        Throws<ArgumentException>(() => TurnTimer.Validate(expired with { CallbackPending = true, Registered = false }));
        Throws<ArgumentException>(() => TurnTimer.Validate(expired with { RemainingMilliseconds = 1 }));
        Throws<ArgumentException>(() => TurnTimer.Validate(expired with { CallbackPending = true, RemainingMilliseconds = 501 }));
        using var failing = new TurnTimerFixture { FailSchedule = true };
        Throws<InvalidOperationException>(() => failing.Timer.Restore(expired with { CallbackPending = true, RemainingMilliseconds = 500 }));
        Equal(false, failing.Timer.Registered);
        failing.Timer.Start(); var unscheduled = failing.Timer.Capture(0);
        target.Timer.Restore(unscheduled); Equal(false, target.Timer.Registered);
    }
}
