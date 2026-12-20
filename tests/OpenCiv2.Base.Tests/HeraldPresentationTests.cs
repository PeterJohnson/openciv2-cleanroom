using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed class HeraldPresentationTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Actual_audience_snapshot_is_private_pure_and_bound_to_the_current_interaction(bool ordinary)
    {
        FoundationSuite.WithDesktopHeraldOwner(ordinary, (game, runtime, command) =>
        {
            var question = game.Player.Result(command)!.Interaction!;
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            var shown = game.ReadHerald(command, question.Id)!;
            Assert.NotNull(shown); Assert.Equal(7, shown.Tribe); Assert.Equal(game.Player.Identity, shown.Observer);
            Assert.Equal(question.Id, shown.Interaction); Assert.NotEmpty(shown.Caption);
            Assert.Equal(shown, game.ReadHerald(command, question.Id));
            Assert.Null(game.ReadHerald(new(command.Value + 999), question.Id));
            Assert.Null(game.ReadHerald(command, new(question.Id.Value + 999)));
            Assert.Equal(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            Assert.Equal(random, runtime.GameplayRandom.Capture()); Assert.Equal(cosmetic, runtime.PresentationRandom.Capture());
            if (ordinary)
                FoundationSuite.WithRestoredOrdinaryOwner(NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())),
                    (restored, _) => Assert.Equal(shown, restored.Game.ReadHerald(command, question.Id)));
            else
                FoundationSuite.WithRestoredNativeOwnerState(NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner())),
                    (restored, _) => Assert.Equal(shown, restored.Game.ReadHerald(command, question.Id)));
            runtime.World.Globals.GameOptions.Heralds = false; Assert.Null(game.ReadHerald(command, question.Id));
            Assert.Equal(shown, game.ReadHerald(command, question.Id, alwaysAnimate: true));
            runtime.World.Globals.GameOptions.Heralds = true; runtime.World.Globals.GameOptions.Diplomacy = false;
            Assert.Null(game.ReadHerald(command, question.Id, alwaysAnimate: true));
            Assert.Null(game.ReadHerald(command, question.Id)); runtime.World.Globals.GameOptions.Diplomacy = true;
            Assert.True(game.Player.Reply(question.Id, 0).Accepted); game.AdvanceOne();
            Assert.Null(game.ReadHerald(command, question.Id));
            Assert.False(runtime.World.Diplomacy.AiMeetingActive);
        });
    }
}
