using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed class LaunchMediaPresentationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Accepted_launch_media_is_private_read_only_and_continues_exactly_once(bool native)
        => FoundationSuite.WithLaunchMovieOwner(native, [3, 2, 1], (game, runtime) =>
        {
            var command = FoundationSuite.OpenLaunchMovie(game);
            var question = game.Player.Result(command)!.Interaction!;
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            var shown = game.ReadLaunch(command, question.Id)!;
            Assert.Equal(game.Player.Identity, shown.Observer);
            Assert.Equal(game.Player.Identity.Observer, shown.Civilization);
            Assert.Equal(native, shown.NativeContent);
            if (native) Assert.Equal(new byte[] { 3, 2, 1 }, shown.NativeVideo!.File.Bytes.ToArray());
            Assert.Equal(shown, game.ReadLaunch(command, question.Id));
            Assert.Null(game.ReadLaunch(new(command.Value + 999), question.Id));
            Assert.Null(game.ReadLaunch(command, new(question.Id.Value + 999)));
            Assert.False(runtime.World.Civilizations[shown.Civilization.Value].SpaceshipFlags.Launched);
            Assert.Equal(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            Assert.Equal(random, runtime.GameplayRandom.Capture()); Assert.Equal(cosmetic, runtime.PresentationRandom.Capture());
            Assert.False(native ? game.CanCaptureNativeScenarioOwner : game.CanCaptureNativeOwner);
            Assert.True(game.Player.Reply(question.Id, 0).Accepted);
            for (int i = 0; i < 1000 && !game.Player.Result(command)!.Status.Terminal(); ++i) game.AdvanceOne();
            Assert.True(runtime.World.Civilizations[shown.Civilization.Value].SpaceshipFlags.Launched);
            Assert.Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            Assert.Single(game.Player.Result(command)!.Committed, e => e.Name == "spaceship.launched");
            Assert.Null(game.ReadLaunch(command, question.Id));
            Assert.False(game.Player.Reply(question.Id, 0).Accepted);
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Missing_or_invalid_native_launch_video_never_selects_classic_content(bool wrongKind)
        => FoundationSuite.WithLaunchMovieOwner(true, wrongKind ? [1] : null, (game, _) =>
        {
            var command = FoundationSuite.OpenLaunchMovie(game); var question = game.Player.Result(command)!.Interaction!;
            var shown = game.ReadLaunch(command, question.Id)!;
            Assert.True(shown.NativeContent); Assert.Null(shown.NativeVideo);
            Assert.Equal(wrongKind ? "Launch resource is not a video." : null, shown.Diagnostic);
        }, wrongKind);

    [Fact]
    public void Hotseat_launch_query_belongs_to_current_private_interaction()
        => FoundationSuite.WithLaunchHotseatOwner((game, runtime) =>
        {
            var command = FoundationSuite.OpenLaunchMovie(game); var question = game.Player!.Result(command)!.Interaction!;
            var shown = game.ReadLaunch(command, question.Id)!;
            Assert.Equal(game.Player.Identity, shown.Observer); Assert.True(shown.NativeContent);
            Assert.Null(game.ReadLaunch(command, new(question.Id.Value + 1)));
            Assert.False(game.CanSave);
            Assert.True(game.Player.Reply(question.Id, 0).Accepted);
            for (int i = 0; i < 1000 && !game.Player.Result(command)!.Status.Terminal(); ++i) game.AdvanceOne();
            Assert.True(runtime.World.Civilizations[shown.Civilization.Value].SpaceshipFlags.Launched);
            Assert.Null(game.ReadLaunch(command, question.Id));
        });
}
