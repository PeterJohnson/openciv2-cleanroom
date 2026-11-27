using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Authored component fixture: these are precisely the fields changed by first-input
    // activation and fortification below. This is not a general world checkpoint decoder.
    private static void CopyFirstInputWorld(PlaySessionFixture from, PlaySessionFixture to)
    {
        to.World.Globals = from.World.Globals;
        to.World.PlayerPhaseActive = from.World.PlayerPhaseActive;
        to.World.TurnLoopActive = from.World.TurnLoopActive;
        to.World.UnitMovementActive = from.World.UnitMovementActive;
        from.World.Entities.Units.Storage.CopyTo(to.World.Entities.Units.Storage);
        from.World.Map.Tiles.CopyTo(to.World.Map.Tiles);
        for (int c = 1; c < 8; ++c)
        { from.World.Map.RememberedLayer(c).CopyTo(to.World.Map.RememberedLayer(c)); }
    }

    // F04/U04: a completed player command is consumed once by the restored round,
    // while unanswered input remains unanswered. Both paths use the full Session graph.
    private static void SinglePlayerInputLatch()
    {
        foreach (bool handled in new[] { false, true })
        {
            using var source = new PlaySessionFixture();
            Throws<InvalidOperationException>(() => source.Runtime.CaptureSinglePlayerInput());
            BeginOrders(source);
            if (handled)
            { Equal(CommandStatus.Completed, source.Run(source.UnitRequest(SinglePlayerSession.Fortify)).Status); }
            var saved = source.Runtime.CaptureSinglePlayerInput(); Equal(handled, saved.InputHandled);
            var random = source.Runtime.GameplayRandom.Capture(); var presentation = source.Runtime.PresentationRandom.Capture();
            Equal(saved, source.Runtime.CaptureSinglePlayerInput());
            Equal(random, source.Runtime.GameplayRandom.Capture()); Equal(presentation, source.Runtime.PresentationRandom.Capture());
            Throws<InvalidOperationException>(() => source.Runtime.RestoreSinglePlayerInput(saved));

            using var target = new PlaySessionFixture(); CopyFirstInputWorld(source, target);
            var before = target.Player.ObserveSinglePlayer()!;
            Throws<ArgumentException>(() => target.Runtime.RestoreSinglePlayerInput(saved with
            { Round = saved.Round with { NextCivilization = 9 } }));
            Equal(before, target.Player.ObserveSinglePlayer());
            target.Runtime.RestoreSinglePlayerInput(saved);
            Equal(saved, target.Runtime.CaptureSinglePlayerInput()); Equal(0, target.Views.Count);
            Equal(true, target.Session.NeedsInput); Equal(random, target.Runtime.GameplayRandom.Capture());
            Equal(presentation, target.Runtime.PresentationRandom.Capture());
            foreach (var f in new[] { source, target })
            {
                Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status);
                Equal(handled ? 1L : 0L, f.Session.CompletedRounds);
                if (!handled)
                {
                    Equal(saved, f.Runtime.CaptureSinglePlayerInput());
                    Equal(CommandStatus.Completed, f.Run(f.UnitRequest(SinglePlayerSession.Fortify)).Status);
                    Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status);
                }
                Equal(1L, f.Session.CompletedRounds); Sequence(new[] { 2 }, f.Saved);
                f.Done();
            }
            Equal(source.F.Data.Unit(0), target.F.Data.Unit(0));
            Equal(source.World.Globals, target.World.Globals);
            Equal(source.Runtime.GameplayRandom.Capture(), target.Runtime.GameplayRandom.Capture());
            Equal(source.Runtime.PresentationRandom.Capture(), target.Runtime.PresentationRandom.Capture());
            Equal(0, target.Views.Count); // Restore never ran PrepareHumanView or the initial scan again.
        }
    }

    private static void SinglePlayerInputAdmission()
    {
        using var f = new PlaySessionFixture([], register: runtime => runtime.RegisterCommand(new(
            new(1, "test.input-capture", "Check owner reentry", AccessClass.Player, new([]), new([])),
            (_, _, _) => new(), _ => new TestContinuation((_, _) =>
            {
                Throws<InvalidOperationException>(() => runtime.CaptureSinglePlayerInput());
                return new();
            }))));
        BeginOrders(f); var saved = f.Runtime.CaptureSinglePlayerInput();
        Equal(false, saved.InputHandled);
        Equal(CommandStatus.Completed, f.Run("test.input-capture").Status);
        Equal(saved, f.Runtime.CaptureSinglePlayerInput());
        Equal(CommandStatus.Rejected, f.Run(f.UnitRequest("unknown.command")).Status);
        Equal(saved, f.Runtime.CaptureSinglePlayerInput());
        var queued = f.Player.Submit(f.UnitRequest(SinglePlayerSession.Disband));
        Throws<InvalidOperationException>(() => f.Runtime.CaptureSinglePlayerInput());
        using (var fresh = new PlaySessionFixture([]))
        {
            fresh.Player.Submit(new(SinglePlayerSession.Advance, new([])));
            Throws<InvalidOperationException>(() => fresh.Runtime.RestoreSinglePlayerInput(saved));
        }
        var pending = f.Drive(queued.Correlation.Command); Equal(CommandStatus.AwaitingInteraction, pending.Status);
        Throws<InvalidOperationException>(() => f.Runtime.CaptureSinglePlayerInput());
        Equal(true, f.Player.Reply(RequiredInteraction(f.Player, queued.Correlation.Command), 0).Accepted);
        Throws<InvalidOperationException>(() => f.Runtime.CaptureSinglePlayerInput());
        Equal(CommandStatus.Completed, f.Drive(queued.Correlation.Command).Status);
        Equal(true, f.Runtime.CaptureSinglePlayerInput().InputHandled); // Even a declined handled choice consumes input.
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status);
        var next = f.Runtime.CaptureSinglePlayerInput(); Equal(false, next.InputHandled);
        Equal(saved.Round.Human.Active!.Iteration + 1, next.Round.Human.Active!.Iteration);
        f.Session.Dispose(); Throws<InvalidOperationException>(() => f.Runtime.CaptureSinglePlayerInput()); f.Done();
    }

    private static void SinglePlayerInputWithScenarioChoice()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
        var runtime = f.Candidate!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var saved = runtime.CaptureSinglePlayerInput(); Equal(false, saved.InputHandled);
        var seat = game.Player.Identity.Participant;
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None,
            [SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, game.Player.Identity.Observer)));
        var issued = client.Submit(ScenarioChoiceRequest(seat));
        Equal(saved, runtime.CaptureSinglePlayerInput()); // This value does not contain the queued scenario work.
        Equal(true, game.AdvanceOne());
        var pending = client.Result(issued.Correlation.Command)!;
        Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(saved, runtime.CaptureSinglePlayerInput());
        Equal(true, game.Player.Reply(pending.Interaction!.Id, 0).Accepted);
        Equal(saved, runtime.CaptureSinglePlayerInput());
        Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, client.Result(issued.Correlation.Command)!.Status);
        Equal(saved, runtime.CaptureSinglePlayerInput()); // Scenario recipient replies are not player-turn commands.
    }
}
