using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P07 §9/§10 through real ordinary and native session command owners.
    private static void ForeignReportSession()
    {
        WithOrdinaryOwner(Check);
        WithNativeEncyclopediaOwner(Check);
        void Check(SinglePlayerGame game, SessionRuntime runtime)
        {
            if (!game.NeedsInput) OwnedCommand(game, SinglePlayerSession.Advance);
            var world = runtime.World;
            int actor = game.Player.Identity.Observer.Value;
            int other = Enumerable.Range(1, 7).First(c => c != actor && world.Globals.CivsAlive.Contains(c));
            CustomCivilizationNames(world, runtime.Process.Rules, other);
            world.Names[other].Tribe = "Foreign test nation";
            world.Civilizations[actor].Treaties[other].Contact = true;
            world.Civilizations[actor].Treaties[other].Embassy = true;
            world.Civilizations[other].Gold = 4321;
            world.Civilizations[other].UnitsActive[UnitTypeIds.NuclearMissile] = 1;
            var command = game.Player.Submit(new(SinglePlayerSession.Foreign, new([]))).Correlation.Command;
            Equal(true, game.AdvanceOne());
            var chooser = RequiredResult(game.Player, command).Interaction!;
            Equal(true, chooser.Spec.Prompt.Contains("Foreign test nation"));
            Equal(true, chooser.Spec.Prompt.Contains("4321"));
            Equal(true, world.Civilizations[other].Treaties[actor].NuclearThreat);
            Equal(false, game.CanSaveContinuation);
            var second = SessionClient(runtime, (byte)other);
            Equal(null, second.Result(command)); Equal(false, second.Reply(chooser.Id, other).Accepted);
            Equal(false, game.Player.Reply(chooser.Id, 99).Accepted);
            world.Civilizations[other].Gold = 5432;
            world.Civilizations[other].AggressionCounter[actor] = 10;
            byte[] before = NativeWorldCodec.Encode(world, runtime.Process);
            var random = runtime.GameplayRandom.Capture();
            for (int i = 0; i < 3; ++i)
            {
                Equal(false, runtime.AdvanceOne());
                Equal(chooser, RequiredResult(game.Player, command).Interaction);
            }
            Sequence(before, NativeWorldCodec.Encode(world, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            Reply(other);
            var intelligence = RequiredResult(game.Player, command).Interaction!;
            Equal(true, intelligence.Spec.Prompt.StartsWith("Intelligence:"));
            Equal(true, intelligence.Spec.Prompt.Contains("5432"));
            world.Civilizations[other].Gold = 6543;
            world.Civilizations[other].AggressionCounter[actor] = 10;
            Reply(0);
            Equal(chooser.Spec, RequiredResult(game.Player, command).Interaction!.Spec);
            Equal((byte)10, world.Civilizations[other].AggressionCounter[actor]);
            Reply(0);
            Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Prompt.Contains("6543"));
            Reply(other);
            world.Civilizations[other].Gold = 7654;
            Reply(-2);
            Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Prompt.Contains("7654"));
            world.Civilizations[actor].Treaties[other].Embassy = false;
            Reply(-2);
            var refused = RequiredResult(game.Player, command).Interaction!;
            Equal(true, refused.Spec.Prompt.Contains("No intelligence"));
            Equal(false, refused.Spec.Choices.Contains(-2));
            Reply(0);
            world.Globals.CivsAlive = world.Globals.CivsAlive.With(other, false);
            Reply(other);
            Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Prompt.Contains("no longer available"));
            Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
            Equal(true, RequiredResult(game.Player, command).Status.Terminal());
            Equal(true, world.Civilizations[other].Treaties[actor].NuclearThreat);
            void Reply(int choice)
            {
                Equal(true, game.Player.Reply(RequiredInteraction(game.Player, command), choice).Accepted);
                Equal(true, game.AdvanceOne());
            }
        }
    }

    private static void ForeignReportEmptyAndCancellation()
    {
        WithOrdinaryOwner((game, runtime) =>
        {
            if (!game.NeedsInput) OwnedCommand(game, SinglePlayerSession.Advance);
            int actor = game.Player.Identity.Observer.Value;
            runtime.World.Globals.CivsAlive = CivilizationSet.Only(actor);
            var command = game.Player.Submit(new(SinglePlayerSession.Foreign, new([]))).Correlation.Command;
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture();
            Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Cancelled, RequiredResult(game.Player, command).Status);
            Sequence(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            command = game.Player.Submit(new(SinglePlayerSession.Foreign, new([]))).Correlation.Command;
            Equal(true, game.AdvanceOne());
            var question = RequiredResult(game.Player, command).Interaction!;
            Equal(true, question.Spec.Prompt.Contains("No known foreign civilizations"));
            Sequence(new[] { 0, -1 }, question.Spec.Choices);
            Equal(true, game.Player.Reply(question.Id, -1).Accepted); Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Completed, RequiredResult(game.Player, command).Status);
        });
    }
}
