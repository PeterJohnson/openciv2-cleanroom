using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void ForeignReportAttitudes()
    {
        WithOrdinaryOwner(Check); WithNativeEncyclopediaOwner(Check);
        void Check(SinglePlayerGame game, SessionRuntime runtime)
        {
            if (!game.NeedsInput) OwnedCommand(game, SinglePlayerSession.Advance);
            var world = runtime.World; int actor = game.Player.Identity.Observer.Value;
            int other = Enumerable.Range(1, 7).First(c => c != actor && world.Globals.CivsAlive.Contains(c));
            world.Civilizations[actor].Treaties[other].Contact = true;
            world.Civilizations[actor].Attitude[other] = 0; world.Civilizations[other].Attitude[actor] = 42;
            var command = game.Player.Submit(new(SinglePlayerSession.Foreign, new([]))).Correlation.Command;
            Equal(true, game.AdvanceOne());
            var chooser = RequiredResult(game.Player, command).Interaction!;
            var before = NativeWorldCodec.Encode(world, runtime.Process); var random = runtime.GameplayRandom.Capture();
            Reply(8 + other);
            var question = RequiredResult(game.Player, command).Interaction!;
            Equal(true, question.Spec.Options.Single(o => o.Value == 0).Label.EndsWith("(current)"));
            Equal(false, game.Player.Reply(question.Id, 9).Accepted);
            Reply(-2);
            Equal(chooser.Spec, RequiredResult(game.Player, command).Interaction!.Spec);
            Sequence(before, NativeWorldCodec.Encode(world, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            int[] values = [0, 5, 17, 31, 50, 68, 82, 95, 100];
            for (int category = 0; category < values.Length; ++category)
            {
                Reply(8 + other); Reply(category);
                Equal((byte)values[category], world.Civilizations[actor].Attitude[other]);
                Equal((byte)42, world.Civilizations[other].Attitude[actor]);
                Equal(category + 1, RequiredResult(game.Player, command).Committed.Count(e => e.Name == "diplomacy.attitude.set"));
                Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Prompt.StartsWith("Foreign Minister"));
            }
            Reply(8 + other);
            Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Options.Single(o => o.Value == 8).Label.EndsWith("(current)"));
            world.Globals.CivsAlive = world.Globals.CivsAlive.With(other, false);
            Reply(0);
            Equal((byte)100, world.Civilizations[actor].Attitude[other]);
            Equal(true, RequiredResult(game.Player, command).Interaction!.Spec.Prompt.Contains("no longer available"));
            Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
            Equal((byte)100, world.Civilizations[actor].Attitude[other]);
            void Reply(int value)
            { Equal(true, game.Player.Reply(RequiredInteraction(game.Player, command), value).Accepted); Equal(true, game.AdvanceOne()); }
        }
    }

    private static void ForeignReportAdvanceLinks()
    {
        WithOrdinaryOwner(Check); WithNativeEncyclopediaOwner(Check);
        void Check(SinglePlayerGame game, SessionRuntime runtime)
        {
            if (!game.NeedsInput) OwnedCommand(game, SinglePlayerSession.Advance);
            var world = runtime.World; int actor = game.Player.Identity.Observer.Value;
            int other = Enumerable.Range(1, 7).First(c => c != actor && world.Globals.CivsAlive.Contains(c));
            world.Civilizations[actor].Treaties[other].Contact = world.Civilizations[actor].Treaties[other].Embassy = true;
            world.Civilizations[other].Advances = default(AdvanceSet).With(1).With(2);
            foreach (int advance in new[] { 1, 2 })
            {
                var rule = runtime.Process.Rules.Definitions.Advances[advance];
                runtime.Process.Rules.Definitions.Advances[advance] = rule with { Identity = rule.Identity with { Name = "Repeated title" } };
            }
            var command = game.Player.Submit(new(SinglePlayerSession.Foreign, new([]))).Correlation.Command;
            Equal(true, game.AdvanceOne()); Reply(other);
            var embassy = RequiredResult(game.Player, command).Interaction!.Spec;
            var before = NativeWorldCodec.Encode(world, runtime.Process); var random = runtime.GameplayRandom.Capture();
            Reply(3);
            var list = RequiredResult(game.Player, command).Interaction!.Spec;
            Sequence(new[] { 101, 102, 0, -1 }, list.Choices);
            Equal("Repeated title", list.Options[0].Label); Equal("Repeated title", list.Options[1].Label);
            Equal(true, list.Options[0].Illustration is { IsValid: true });
            foreach (int advance in new[] { 2, 1 })
            {
                Reply(100 + advance);
                var help = RequiredResult(game.Player, command).Interaction!.Spec;
                Equal(new EncyclopediaSubject(EncyclopediaSubjectKind.Advance, advance), EncyclopediaSubject.FromTarget(help.Target));
                Equal(true, help.Prompt.Contains("Repeated title"));
                Reply(0); Equal(list, RequiredResult(game.Player, command).Interaction!.Spec);
            }
            Reply(0); Equal(embassy, RequiredResult(game.Player, command).Interaction!.Spec);
            Sequence(before, NativeWorldCodec.Encode(world, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            Reply(-1); Equal(CommandStatus.Completed, RequiredResult(game.Player, command).Status);
            void Reply(int value)
            { Equal(true, game.Player.Reply(RequiredInteraction(game.Player, command), value).Accepted); Equal(true, game.AdvanceOne()); }
        }
    }
}
