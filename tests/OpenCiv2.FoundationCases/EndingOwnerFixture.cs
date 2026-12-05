using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>P10/V08 authored context, independent of original-game observations.</summary>
    public static void WithEndingContext(Action<OperationContext> run) => run(OutcomeContext(WorkingFixture()));

    public static void WithEndingReadyOwner(Action<SinglePlayerGame, SessionRuntime> run)
        => WithThroneReadyOwner((game, runtime) =>
        {
            PrepareEndingOwner(runtime);
            run(game, runtime);
        });
    public static void WithEndingMovieOwner(bool native, bool defeat, byte[]? video, Action<SinglePlayerGame, SessionRuntime> run,
        bool invalidVideoKind = false)
    {
        void Prepare(SinglePlayerGame game, SessionRuntime runtime)
        {
            PrepareEndingOwner(runtime);
            int actor = runtime.World.Multiplayer.LocalHuman;
            runtime.World.PendingEndReason = defeat ? EndReason.Defeat : EndReason.LocalSpace;
            runtime.World.SpaceshipWinner = actor;
            ref var civ = ref runtime.World.Civilizations[actor];
            civ.Advances = default(AdvanceSet).With(0);
            civ.SpaceshipLaunchYear = 1970; civ.SpaceshipArrivalYear = 2001; civ.SpaceshipPopulation = 4;
            run(game, runtime);
        }
        if (!native) { WithEndingReadyOwner(Prepare); return; }
        WithNativeThroneOwner(Prepare, AddNativeEndings, pack =>
        {
            if (video is null) return;
            var resource = pack.Source("ending.avi", video);
            resource["id"] = defeat ? "ending.defeat-video" : "ending.arrival-video";
            resource["kind"] = invalidVideoKind ? "audio" : "video";
            pack.Manifest["resources"] ??= new JsonArray(); pack.Manifest["resources"]!.AsArray().Add(resource);
        });
    }
    public static CommandId OpenEndingMovie(SinglePlayerGame game)
    {
        var command = game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Correlation.Command;
        for (int i = 0; i < 2000; ++i)
        {
            var result = game.Player.Result(command)!;
            if (result.Interaction is { } next)
            {
                if (next.Spec.Ending is not null) return command;
                Equal(true, game.Player.Reply(next.Id, next.Spec.Choices[0]).Accepted);
            }
            else if (result.Status.Terminal())
            {
                Equal(CommandStatus.Completed, result.Status);
                command = game.Player.Submit(new(SinglePlayerSession.Advance, new([]))).Correlation.Command;
            }
            game.AdvanceOne();
        }
        throw new InvalidOperationException("Ending notice did not arrive");
    }
    private static void PrepareEndingOwner(SessionRuntime runtime)
    {
        var world = runtime.World;
        world.Globals.Status.Scored = true;
        world.Globals.GameOptions.Throne = false;
        world.PendingEndReason = EndReason.OtherSpace;
        int other = Enumerable.Range(1, 7).First(c => c != world.Multiplayer.LocalHuman && world.Globals.CivsAlive.Contains(c));
        world.SpaceshipWinner = other;
        world.Civilizations[other].SpaceshipLaunchYear = 1970;
        world.Civilizations[other].SpaceshipArrivalYear = 2001;
        world.Civilizations[other].SpaceshipPopulation = 4;
        runtime.Process.Rules.Labels.Entries.Clear();
        runtime.Process.Rules.Labels.Entries.AddRange(["BCE", "CE"]);
    }
}
