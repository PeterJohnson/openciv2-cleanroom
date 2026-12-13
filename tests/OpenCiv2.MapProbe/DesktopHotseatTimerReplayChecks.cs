using System.Security.Cryptography;
using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopHotseatReplayChecks
{
    private sealed record TimedResult(byte[] Trace, byte[] Expected);
    // N03 §10: exercise the actual native dispatcher and private-window closures,
    // then reproduce their clock/scheduler inputs without starting a native timer.
    private static TimedResult CaptureTimed(string input, string root, MapPainter painter)
    {
        using var recording = new DesktopReplayRecording(ContentIdentity.Sha256("desktop-hotseat-check/1"u8));
        var presentation = new SinglePlayerDesktopPresentation();
        using var owner = recording.StartHotseat(new("", 1, false, LoadPath: input, Hotseat: true), Path.Combine(root, "timed-storage"),
            presentation, _ => Task.FromResult(new SetupReply(0, [], [])), CancellationToken.None, new Producer())!;
        var view = new SinglePlayerView(owner, presentation, painter, pinnedFonts: false, cancelLoad: () => { });
        var window = new Window { Width = 1200, Height = 850, Content = view };
        window.Show(); Dispatcher.UIThread.RunJobs();
        owner.Answer(owner.Access!, true, "Secret"); owner.MarkInstalled(); view.Activate();
        Require(owner.Ready && !owner.Stopped && owner.ReplayTimerState.CallbackPending, "timed owner installs a real countdown");
        owner.Suspend();
        var suspended = owner.ReplayTimerState;
        Require(owner.ReplayTimerSuspended && !suspended.Registered, "suspend cancels native registration");
        RunTimerFor(700);
        Require(owner.ReplayTimerState == suspended, "suspended countdown does not consume wall time");
        owner.Resume();
        Require(!owner.ReplayTimerSuspended && owner.ReplayTimerState.CallbackPending && owner.ReplayTimerState.Seconds == 2,
            "resume retains countdown and schedules a fresh callback");
        // Refresh the resumed menu on the UI thread before invoking City Status.
        view.Tick(false); Dispatcher.UIThread.RunJobs();
        var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
        DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player.advisors"));
        for (int i = 0; i < 100 && report.Report is null; ++i) { view.Tick(); }
        Require(report.IsVisible && report.Report is not null, "timer replay starts with an actual prepared private report");
        var prepared = owner.Player!.ObserveAdvisor(AdvisorKind.CityStatus);
        ulong revision = owner.Player.OwnUnits().Observation.Revision;
        // A countdown-only tick changes host timing, not the game or its reports.
        RunTimerFor(700); view.Activate();
        Require(owner.ReplayTimerState.Seconds > 0 && owner.Player.ObserveAdvisor(AdvisorKind.CityStatus) == prepared
            && owner.Player.OwnUnits().Observation.Revision == revision && report.Report == prepared!.Report,
            "non-expired native countdown preserves prepared report and world revision");
        // No game pump: only native timer callbacks may expire the human turn.
        RunTimerFor(2000);
        Require(!owner.Stopped && owner.ReplayTimerState is { Seconds: 0, Registered: true, CallbackPending: false },
            "native countdown expires and retains its final registration: " + owner.Failure);
        Require(!report.IsVisible && report.Report is null, "expiry clears the private report without a game pump");
        int actor = owner.Player!.Identity.Observer.Value;
        for (int i = 0; i < 200000 && !(owner.Player is not null && owner.Player.Identity.Observer.Value != actor
            && owner.CanCaptureNativeScenarioWithPlayers(OwnedList<ClientIdentity>.Empty)); ++i)
        {
            if (owner.Access is { } access) { owner.Answer(access, true, "Secret"); }
            else if (owner.Handoff is { ReadyForReply: true } handoff) { owner.Answer(handoff, true, "Secret"); }
            else if (owner.Decision is { Status: CommandStatus.AwaitingInteraction, Interaction: { } decision })
            { owner.Player!.Reply(decision.Id, 0); }
            else { Require(owner.AdvanceOne(), "expired owner advances to the next seat: " + owner.Failure); }
        }
        Require(owner.Player is not null && owner.Player.Identity.Observer.Value != actor
            && owner.CanCaptureNativeScenarioWithPlayers(OwnedList<ClientIdentity>.Empty), "expiry completes a normal authenticated handoff");
        Require(owner.ReplayTimerState is { Seconds: 2, Registered: true, CallbackPending: true }, "incoming seat starts its own countdown");
        byte[] finalOwner = NativeHotseatOwnerStateCodec.Encode(owner.CaptureNativeScenario(OwnedList<ClientIdentity>.Empty).Engine);
        var reader = new ByteReader(finalOwner.AsSpan(8));
        byte[] expected = reader.Take(reader.I32()).ToArray();
        owner.Dispose(); window.Close();
        byte[] trace = recording.Capture();
        var stoppedTimer = owner.ReplayTimerState;
        bool lateCallback = false;
        // A callback already delivered to the dispatcher may outlive its owner.
        owner.DispatchReplayTimer(1, () => lateCallback = true);
        Require(!lateCallback && owner.ReplayTimerState == stoppedTimer
            && recording.Capture().AsSpan().SequenceEqual(trace),
            "late native delivery after owner disposal leaves the completed replay unchanged");
        return new(trace, expected);
    }
    private static void RunTimerFor(int milliseconds)
    {
        using var stop = new CancellationTokenSource(milliseconds);
        Dispatcher.UIThread.MainLoop(stop.Token);
    }
    private static void CheckTimed(TimedResult result, string output)
    {
        Require(result.Trace.AsSpan().StartsWith("OC2DHR02"u8), "enabled timer uses the timed envelope");
        var decoded = DesktopHotseatReplayCodec.Decode(result.Trace);
        var frames = DesktopReplayTimerCodec.Frames(decoded.TimerFrames!);
        Require(decoded.Document.Replay.Tape.Frames.Count(f => f.Input is SinglePlayerReplayInput.HotseatTimerControl) == 2,
            "suspend and resume are both recorded");
        int callbacks = decoded.Document.Replay.Tape.Frames.Count(f => f.Input is SinglePlayerReplayInput.HotseatTimerCallback);
        Require(callbacks >= 3, "actual native callbacks are recorded");
        var passwords = new List<string>();
        byte[] actual = DesktopReplayRecording.Replay(result.Trace, hotseat: new((initial, bindings) => initial.Count == 0 && bindings.Count == 0,
            _ => { passwords.Add("Secret"); return "Secret"; }));
        Require(actual.AsSpan().SequenceEqual(result.Expected), "timed replay matches complete world/process after source deletion");
        void RejectFrames(OwnedList<DesktopTimerFrame> changed) => Reject(() => DesktopReplayRecording.Replay(
            DesktopHotseatReplayCodec.Encode(decoded.Document, decoded.Environment, decoded.WorldHash, DesktopReplayTimerCodec.Frames(changed)),
            hotseat: new((_, _) => true, _ => "Secret")));
        int clockFrame = Enumerable.Range(0, frames.Count).First(i => frames[i].Calls.Any(c => c.Kind == 0));
        var changedClock = frames.ToArray();
        changedClock[clockFrame] = changedClock[clockFrame] with
        { Calls = new(changedClock[clockFrame].Calls.Select(c => c.Kind == 0 ? c with { Value = unchecked(c.Value + 120) } : c)) };
        RejectFrames(new(changedClock));
        var missingCall = frames.ToArray();
        missingCall[clockFrame] = missingCall[clockFrame] with { Calls = new(missingCall[clockFrame].Calls.Skip(1)) };
        RejectFrames(new(missingCall));
        var extraCall = frames.ToArray();
        extraCall[0] = extraCall[0] with { Calls = new(extraCall[0].Calls.Append(new(0, 0, 0, false))) };
        RejectFrames(new(extraCall));
        var badState = frames.ToArray();
        badState[^1] = badState[^1] with { After = badState[^1].After with { Suspended = !badState[^1].After.Suspended } };
        RejectFrames(new(badState));
        RejectFrames(new(frames.Skip(1)));
        Reject(() => DesktopReplayRecording.Replay(DesktopHotseatReplayCodec.Encode(decoded.Document, decoded.Environment, decoded.WorldHash),
            hotseat: new((_, _) => true, _ => "Secret")));
        void RejectInput(int index, SinglePlayerReplayInput replacement)
        {
            var inputs = decoded.Document.Replay.Tape.Frames.ToArray();
            inputs[index] = inputs[index] with { Input = replacement };
            var document = decoded.Document with
            {
                Replay = decoded.Document.Replay with
                { Tape = decoded.Document.Replay.Tape with { Frames = new(inputs) } }
            };
            Reject(() => DesktopReplayRecording.Replay(DesktopHotseatReplayCodec.Encode(document, decoded.Environment,
                decoded.WorldHash, decoded.TimerFrames), hotseat: new((_, _) => true, _ => "Secret")));
        }
        var deliveries = decoded.Document.Replay.Tape.Frames.Select((f, i) => (f.Input, Index: i))
            .Where(f => f.Input is SinglePlayerReplayInput.HotseatTimerCallback).ToArray();
        RejectInput(deliveries[0].Index, new SinglePlayerReplayInput.HotseatTimerCallback(ulong.MaxValue));
        RejectInput(deliveries[1].Index, deliveries[0].Input);
        File.WriteAllBytes(Path.Combine(output, "timed-hotseat.replay"), result.Trace);
        File.WriteAllBytes(Path.Combine(output, "timed-expected.world"), result.Expected);
        File.WriteAllText(Path.Combine(output, "timed-credentials.json"), JsonSerializer.Serialize(passwords));
        File.WriteAllText(Path.Combine(output, "timed-hotseat-replay.json"), JsonSerializer.Serialize(new
        {
            passed = true,
            sourceDeleted = true,
            nativeCallbacks = callbacks,
            suspendResume = true,
            nonExpiredReportPreserved = true,
            disposedDeliveryIgnored = true,
            privateReportCleared = true,
            handoffs = 1,
            replayFrames = frames.Count,
            rejectionChecks = 8,
            worldSha256 = Convert.ToHexStringLower(SHA256.HashData(actual))
        }));
    }
}
