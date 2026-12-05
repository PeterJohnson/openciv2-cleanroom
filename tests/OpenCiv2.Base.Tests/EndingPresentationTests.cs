using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed class EndingMediaPresentationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Actual_ending_media_is_bound_to_the_current_private_notice(bool native, bool defeat)
        => FoundationSuite.WithEndingMovieOwner(native, defeat, [3, 2, 1], (game, runtime) =>
        {
            var command = FoundationSuite.OpenEndingMovie(game);
            var question = game.Player.Result(command)!.Interaction!;
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            var shown = game.ReadEnding(command, question.Id)!;
            Assert.NotNull(shown); Assert.Equal(game.Player.Identity, shown.Observer);
            Assert.Equal(defeat ? EndingKind.Defeat : EndingKind.Arrival, shown.Kind);
            Assert.Equal(native, shown.NativeContent);
            if (native) Assert.Equal(new byte[] { 3, 2, 1 }, shown.NativeVideo!.File.Bytes.ToArray());
            Assert.Equal(shown, game.ReadEnding(command, question.Id));
            Assert.Null(game.ReadEnding(new(command.Value + 999), question.Id));
            Assert.Null(game.ReadEnding(command, new(question.Id.Value + 999)));
            Assert.Equal(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            Assert.Equal(random, runtime.GameplayRandom.Capture()); Assert.Equal(cosmetic, runtime.PresentationRandom.Capture());
            Assert.False(native ? game.CanCaptureNativeScenarioOwner : game.CanCaptureNativeOwner);
            Assert.True(game.Player.Reply(question.Id, 0).Accepted); game.AdvanceOne();
            Assert.Null(game.ReadEnding(command, question.Id));
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Missing_or_wrong_native_video_has_no_classic_fallback(bool wrongKind)
        => FoundationSuite.WithEndingMovieOwner(true, false, wrongKind ? [1] : null, (game, _) =>
        {
            var command = FoundationSuite.OpenEndingMovie(game); var question = game.Player.Result(command)!.Interaction!;
            var shown = game.ReadEnding(command, question.Id)!;
            Assert.True(shown.NativeContent); Assert.Null(shown.NativeVideo);
            Assert.Equal(wrongKind ? "Ending resource is not a video." : null, shown.Diagnostic);
            Assert.Equal(CommandStatus.AwaitingInteraction, game.Player.Result(command)!.Status);
        }, invalidVideoKind: wrongKind);
}
