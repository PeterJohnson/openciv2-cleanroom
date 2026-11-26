using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private const string ReplayInitialization = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string ReplayScript = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string ReplayMessage = """{"version":1,"kind":"message","prompt":"Replay choice","options":[{"id":"ack","label":"OK"}],"timeout_ms":10,"default":"ack"}""";

    private static void GeneratedOwnerInputReplay()
    {
        using var source = new GeneratedOwnerFixture(4); using var game = source.Start()!;
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, clock);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var first = game.Bind(ControllerKind.Automation); var second = game.Bind(ControllerKind.Automation);
        var pending = first.Submit(PlayerDialog.Request(ReplayMessage)); game.AdvanceOne();
        var question = first.Result(pending.Correlation.Command)!.Interaction!;
        Equal(false, second.Reply(question.Id, 0).Accepted);
        clock.Advance(10); Equal(true, game.AdvanceOne());
        Equal("TimedOut", ((CommandValue.Text)CommandDescriptor.Value(first.Result(pending.Correlation.Command)!.Result, "outcome")).Value);
        game.Revoke(first.Identity);
        var settler = second.OwnUnits().Records.First(u => u.Type.Value == 0);
        var founded = DriveOwnedGame(game, second, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
        Equal(CommandStatus.Completed, founded.Status); Equal(true, founded.Committed.Count > 0);
        foreach (var client in new[] { game.Player, second }) client.Updates();
        Equal(true, game.RetireCommand(founded.Correlation.Command));
        Equal(CoreSaveStatus.Success, game.SaveClassic("before-turn.SAV", source.Storage));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(CoreSaveStatus.Success, game.SaveClassic("after-turn.SAV", source.Storage));
        game.Revoke(second.Identity); game.RequestStop(); OwnedCommand(game, SinglePlayerSession.Advance);
        var tape = RoundTripOwnerTape(recording.Capture()); Equal(true, tape.Frames.Count > 10);
        using var target = new GeneratedOwnerFixture(4); using var replayed = target.Start(999)!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage);
        foreach (var (name, bytes) in source.Files) { Equal(true, target.Files.ContainsKey(name)); BytesEqual(bytes, target.Files[name]); }
        Equal(true, replayed.Stopped); Equal(game.CompletedRounds, replayed.CompletedRounds);
        Equal(source.Loaded!.GameplayRandom.Capture(), target.Loaded!.GameplayRandom.Capture());
        Equal(source.Loaded.PresentationRandom.Capture(), target.Loaded.PresentationRandom.Capture());
    }

    private static void LoadedOwnerInputReplay()
    {
        using var source = new LoadedOwnerFixture(); source.Scenario(); using var game = source.Load().Game!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript);
        Equal(false, game.Ready);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.Ready);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var automation = game.Bind(ControllerKind.Automation);
        var command = automation.Submit(PlayerDialog.Request(ReplayMessage)); game.AdvanceOne();
        // Revocation withdraws the prompt, but the queued cancellation still settles.
        game.Revoke(automation.Identity); game.AdvanceOne();
        Equal(CommandStatus.Completed, game.Player.Result(command.Correlation.Command)!.Status);
        Equal(CoreSaveStatus.Success, game.SaveClassic("loaded-replay.SAV", source.Source.Storage));
        var tape = RoundTripOwnerTape(recording.Capture());
        using var target = new LoadedOwnerFixture(); target.Scenario(); using var replayed = target.Load(999).Game!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Source.Storage);
        BytesEqual(source.Source.Files["loaded-replay.SAV"], target.Source.Files["loaded-replay.SAV"]);
        Equal(source.Candidate!.GameplayRandom.Capture(), target.Candidate!.GameplayRandom.Capture());
        Equal(source.Candidate.PresentationRandom.Capture(), target.Candidate.PresentationRandom.Capture());
        Equal(1, target.Music); Equal(1, target.Parses);
    }

    private static void SinglePlayerReplayRejectionsAndBounds()
    {
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript);
        Throws<InvalidOperationException>(() => game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript));
        OwnedCommand(game, SinglePlayerSession.Advance);
        var a = game.Bind(ControllerKind.Automation);
        var pending = a.Submit(PlayerDialog.Request(ReplayMessage)); game.AdvanceOne();
        Throws<InvalidOperationException>(() => recorder.Capture());
        game.Player.Cancel(pending.Correlation.Command); game.AdvanceOne();
        Equal(CoreSaveStatus.Success, game.SaveClassic("verified.SAV", source.Storage));
        var tape = RoundTripOwnerTape(recorder.Capture());
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start()!)
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape, replayed, ReplayScript, _ => target.Storage));
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start()!)
        {
            _ = target.Loaded!.GameplayRandom.PrimaryCode("test-different-position");
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage));
        }
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start()!)
        {
            var changed = tape with
            {
                Frames = new(tape.Frames.Select((frame, index) => index == 0
                ? frame with { After = frame.After with { CommandsSha256 = ReplayScript } } : frame))
            };
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(changed, replayed, ReplayOwnerInitialization, _ => target.Storage));
        }
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start()!)
        {
            var bounded = replayed.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, maximumFrames: 1);
            Equal(CommandStatus.Completed, OwnedCommand(replayed, SinglePlayerSession.Advance).Status);
            Throws<InvalidOperationException>(() => bounded.Capture());
            Equal(true, replayed.NeedsInput); // Logging failure did not stop gameplay.
        }
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start()!)
        {
            var auxiliary = replayed.Bind(ControllerKind.Automation);
            Throws<InvalidOperationException>(() => replayed.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript));
            replayed.Revoke(auxiliary.Identity);
            Throws<InvalidOperationException>(() => replayed.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript));
        }
    }

    private static void SinglePlayerReplaySaveFailures()
    {
        foreach (bool save in new[] { false, true })
        {
            using var late = new GeneratedOwnerFixture(); using var owner = late.Start()!;
            if (save) Equal(CoreSaveStatus.Success, owner.SaveClassic("before-recording.SAV", late.Storage));
            else owner.RequestStop();
            Throws<InvalidOperationException>(() => owner.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript));
        }
        using var source = new GeneratedOwnerFixture(); using var game = source.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript);
        OwnedCommand(game, SinglePlayerSession.Advance);
        var unavailable = new CallbackStorage { ReplaceFile = _ => null };
        Equal(CoreSaveStatus.Output, game.SaveClassic("failed.SAV", unavailable));
        var tape = RoundTripOwnerTape(recorder.Capture());
        using var target = new GeneratedOwnerFixture(); using var replayed = target.Start()!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => unavailable);
        // A failure cannot be silently replayed as a successful save.
        using var wrong = new GeneratedOwnerFixture(); using var wrongGame = wrong.Start()!;
        Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape, wrongGame, ReplayOwnerInitialization, _ => wrong.Storage));
        source.FailStorage = true;
        Throws<IOException>(() => game.SaveClassic("throw.SAV", source.Storage));
        Throws<InvalidOperationException>(() => recorder.Capture());
    }
}
