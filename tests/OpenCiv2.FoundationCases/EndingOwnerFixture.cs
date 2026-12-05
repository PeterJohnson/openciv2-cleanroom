using OpenCiv2.Core.State;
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
