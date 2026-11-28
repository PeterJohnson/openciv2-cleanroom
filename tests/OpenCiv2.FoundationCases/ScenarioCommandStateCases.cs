using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // M5 explicit scenario continuation: durable command/authority state over an independently
    // restored world. It does not claim complete owner/task restoration.
    private static ScenarioCommandState RoundTripScenarioCommands(SessionRuntime runtime)
    {
        var saved = runtime.CaptureScenarioCommands();
        byte[] bytes = ScenarioCommandStateCodec.Encode(saved);
        var decoded = ScenarioCommandStateCodec.Decode(bytes);
        Equal(saved.Authorizations, decoded.Authorizations);
        Sequence(bytes, ScenarioCommandStateCodec.Encode(decoded));
        Array.Clear(bytes); // The decoded state does not borrow input bytes.
        return decoded;
    }
    private static void ClearScenarioCandidateHistory(SinglePlayerGame game, SessionRuntime runtime)
    {
        foreach (var id in game.Player.Updates().Select(u => u.Correlation.Command).Distinct())
        { Equal(true, runtime.RetireCommand(id)); }
    }

    private static void ScenarioCommandStateDecisions()
    {
        for (int phase = 0; phase < 5; ++phase)
        {
            using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
            var seat = game.Player.Identity.Participant;
            var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All,
                [SessionRuntime.ScenarioMoney, SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, game.Player.Identity.Observer)));
            var money = client.Submit(ScenarioMoneyRequest(23)); Equal(true, game.AdvanceOne());
            int gold = runtime.World.Civilizations[4].Gold;
            var request = ScenarioChoiceRequest(seat, timeout: true);
            // A long duration keeps the source's wall clock irrelevant to this deterministic test.
            request = request with
            {
                Arguments = new(request.Arguments.Select(v => v.Name == "spec"
                ? v with { Value = new CommandValue.Text(((CommandValue.Text)v.Value).Value.Replace("100", "60000", StringComparison.Ordinal)) } : v))
            };
            if (phase == 2)
            {
                request = request with
                {
                    Arguments = new(request.Arguments.Select(v => v.Name == "spec"
                    ? v with
                    {
                        Value = new CommandValue.Text(((CommandValue.Text)v.Value).Value.Replace("\"timeout_ms\":60000",
                        "\"text\":{\"label\":\"Branch name\",\"initial\":\"\",\"maximum_length\":32,\"submit\":\"accept\"},\"timeout_ms\":60000", StringComparison.Ordinal))
                    } : v))
                };
            }
            var choice = client.Submit(request);
            if (phase > 0) { Equal(true, game.AdvanceOne()); }
            var interaction = client.Result(choice.Correlation.Command)!.Interaction;
            if (phase == 2) { Equal(true, game.Player.Reply(interaction!.Id, 0, "ветка 世界").Accepted); }
            if (phase == 3) { Equal(1, runtime.ExpireInteractions(interaction!.Spec.Deadline!.Value)); }
            if (phase == 4) { Equal(true, client.Cancel(choice.Correlation.Command).Accepted); }
            Equal("decision_or_command_pending", client.Submit(ScenarioMoneyRequest(1)).Code);
            var snapshot = RoundTripScenarioCommands(runtime);
            ulong cursor = client.SubmissionCursor;
            var savedResult = client.Result(money.Correlation.Command);

            using var next = new LoadedOwnerFixture(); using var restored = StartNativeOwner(next, NativeOwnerSelection(next, [])); var target = next.Candidate!;
            ClearScenarioCandidateHistory(restored, target);
            target.World.Civilizations[4].Gold = gold; // World restoration is a separate component.
            var rng = target.GameplayRandom.Capture();
            var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
            var clients = target.RestoreScenarioCommands(snapshot, snapshot.Authorizations, clock);
            Equal(1, clients.Count); var resumed = clients[0];
            Equal(client.Identity, resumed.Identity); Equal(cursor, resumed.SubmissionCursor);
            Equal(savedResult, resumed.Result(money.Correlation.Command));
            Equal(null, restored.Player.Result(money.Correlation.Command));
            if (phase == 0) { Equal(true, restored.AdvanceOne()); }
            if (phase < 2)
            {
                var prompt = resumed.Result(choice.Correlation.Command)!.Interaction!;
                if (phase == 1) { Equal(interaction!.Id, prompt.Id); }
                Equal(true, restored.Player.Reply(prompt.Id, 0).Accepted);
            }
            else
            {
                Equal(null, restored.Player.Result(choice.Correlation.Command));
                Equal(0, restored.Player.Updates().Count);
                Equal(false, restored.Player.Reply(interaction!.Id, 0).Accepted);
            }
            Equal(true, restored.AdvanceOne()); Equal(false, restored.AdvanceOne());
            var result = resumed.Result(choice.Correlation.Command)!;
            Equal(CommandStatus.Completed, result.Status);
            Equal(new CommandValue.Text(phase == 3 ? "TimedOut" : phase == 4 ? "Cancelled" : "Accepted"), CommandDescriptor.Value(result.Result, "outcome"));
            if (phase != 4)
            { Equal(new CommandValue.Text(phase == 3 ? "decline" : "accept"), CommandDescriptor.Value(result.Result, "choice")); }
            if (phase == 2) { Equal(new CommandValue.Text("ветка 世界"), CommandDescriptor.Value(result.Result, "text")); }
            Equal(gold, target.World.Civilizations[4].Gold); Equal(rng, target.GameplayRandom.Capture());
            var later = resumed.Submit(ScenarioMoneyRequest(7)); Equal(true, later.Correlation.Command.Value > cursor);
            Equal(true, restored.AdvanceOne()); Equal(gold + 7, target.World.Civilizations[4].Gold);
            Equal(false, restored.CanSaveContinuation); // The assembled native owner/task capsule is still required.
        }
    }

    private static void ScenarioCommandStateRevocation()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
            var seat = game.Player.Identity.Participant;
            var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None,
                [SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, game.Player.Identity.Observer)));
            var choice = client.Submit(ScenarioChoiceRequest(seat)); Equal(true, game.AdvanceOne());
            var prompt = client.Result(choice.Correlation.Command)!.Interaction!;
            if (accepted) { Equal(true, game.Player.Reply(prompt.Id, 0).Accepted); }
            game.Revoke(client.Identity);
            var saved = RoundTripScenarioCommands(runtime);
            using var next = new LoadedOwnerFixture(); using var restored = StartNativeOwner(next, NativeOwnerSelection(next, [])); var target = next.Candidate!;
            ClearScenarioCandidateHistory(restored, target);
            Equal(0, target.RestoreScenarioCommands(saved, saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch)).Count);
            Equal(0, restored.Player.Updates().Count); Equal(false, restored.Player.Reply(prompt.Id, 0).Accepted);
            Equal(true, restored.AdvanceOne()); Equal(false, restored.AdvanceOne());
            Equal(true, target.RetireCommand(choice.Correlation.Command));
            Throws<AccessException>(() => client.Commands());
        }
    }

    private sealed class ScenarioRestoreClock(ulong now, Action? read = null) : IPlatformClock
    {
        public ulong Milliseconds { get { read?.Invoke(); return now; } }
        public DateTimeOffset LocalNow => DateTimeOffset.UnixEpoch;
    }

    private static void ScenarioCommandStateAdmission()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
        var seat = game.Player.Identity.Participant;
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None,
            [SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, game.Player.Identity.Observer)));
        var choice = client.Submit(ScenarioChoiceRequest(seat)); Equal(true, game.AdvanceOne());
        var saved = RoundTripScenarioCommands(runtime);
        using var next = new LoadedOwnerFixture(); using var restored = StartNativeOwner(next, NativeOwnerSelection(next, [])); var target = next.Candidate!;
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        ClearScenarioCandidateHistory(restored, target);
        Throws<ArgumentException>(() => target.RestoreScenarioCommands(saved, new([]), clock));
        var changed = saved.Authorizations[0] with { Grant = saved.Authorizations[0].Grant with { Read = ScenarioReadScope.All } };
        Throws<ArgumentException>(() => target.RestoreScenarioCommands(saved, new([changed]), clock));
        Throws<InvalidOperationException>(() => target.RestoreScenarioCommands(saved, saved.Authorizations,
            new ScenarioRestoreClock(0, () => target.Publish())));
        Equal(false, target.HasPendingCommands); Equal(0, restored.Player.Updates().Count);
        var active = target.RestoreScenarioCommands(saved, saved.Authorizations, clock)[0];
        Equal(client.Identity, active.Identity);
        Throws<InvalidOperationException>(() => target.RestoreScenarioCommands(saved, saved.Authorizations, clock));
        // Later activity on the source does not mutate the captured command state or restored lease.
        Equal(true, client.Cancel(choice.Correlation.Command).Accepted); Equal(true, game.AdvanceOne()); game.Revoke(client.Identity);
        Equal(CommandStatus.AwaitingInteraction, active.Result(choice.Correlation.Command)!.Status);
        Equal(true, restored.Player.Reply(active.Result(choice.Correlation.Command)!.Interaction!.Id, 1).Accepted);
        Equal(true, restored.AdvanceOne());
        Equal(new CommandValue.Text("decline"), CommandDescriptor.Value(active.Result(choice.Correlation.Command)!.Result, "choice"));
    }

    private static void ScenarioCommandStateDeadlines()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
        var seat = game.Player.Identity.Participant;
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None,
            [SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, game.Player.Identity.Observer)));
        // Capture before Begin so the first restored execution uses a deterministic clock.
        var choice = client.Submit(ScenarioChoiceRequest(seat, timeout: true)); var saved = RoundTripScenarioCommands(runtime);
        using var next = new LoadedOwnerFixture(); using var restored = StartNativeOwner(next, NativeOwnerSelection(next, [])); var target = next.Candidate!;
        ClearScenarioCandidateHistory(restored, target);
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch); clock.Advance(1000);
        var active = target.RestoreScenarioCommands(saved, saved.Authorizations, clock)[0]; Equal(true, restored.AdvanceOne());
        Equal((ulong?)1100, active.Result(choice.Correlation.Command)!.Interaction!.Spec.Deadline);
        clock.Advance(30); var second = RoundTripScenarioCommands(target);
        using var last = new LoadedOwnerFixture(); using var final = StartNativeOwner(last, NativeOwnerSelection(last, [])); var destination = last.Candidate!;
        ClearScenarioCandidateHistory(final, destination);
        Throws<OverflowException>(() => destination.RestoreScenarioCommands(second, second.Authorizations, new ScenarioRestoreClock(ulong.MaxValue)));
        Equal(false, destination.HasPendingCommands); Equal(0, final.Player.Updates().Count);
        var finalClock = new ManualPlatformClock(DateTimeOffset.UnixEpoch); finalClock.Advance(5000);
        var finalClient = destination.RestoreScenarioCommands(second, second.Authorizations, finalClock)[0];
        Equal((ulong?)5070, finalClient.Result(choice.Correlation.Command)!.Interaction!.Spec.Deadline);
        finalClock.Advance(69); Equal(false, final.AdvanceOne());
        finalClock.Advance(1); Equal(true, final.AdvanceOne()); Equal(false, final.AdvanceOne());
        var result = finalClient.Result(choice.Correlation.Command)!;
        Equal(new CommandValue.Text("TimedOut"), CommandDescriptor.Value(result.Result, "outcome"));
        Equal(new CommandValue.Text("decline"), CommandDescriptor.Value(result.Result, "choice"));
    }
}
