using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private sealed class RetryEndingVideo : IPresentationVideo
    {
        public int Calls;
        public Task<VideoPlaybackResult> PlayAsync(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame,
            CancellationToken cancellation = default) => Task.FromResult(new VideoPlaybackResult(
                ++Calls == 1 ? MediaResult.Unavailable : MediaResult.Completed, Calls == 1 ? "Authored failure" : null));
    }
    // Explicit prepared text isolates player fallback/retry lifetime from the P10 slot mapping.
    private static int EndingFallbackActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (bool missing in new[] { true, false })
            FoundationSuite.WithEndingMovieOwner(false, false, null, (game, runtime) =>
            {
                const string text = "Authored arrival notice\nThe colonists arrive at Alpha Centauri.";
                var display = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", display);
                owner.ConfigureEndingMovies(ending => new(ending, "authored", missing ? null : new([1]), UnavailableText: text));
                var player = new RetryEndingVideo();
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, display, painter, false, videoPlayer: player);
                var window = new Window { Width = 1100, Height = 1000, Content = view }; window.Show(); view.AttachAutomation(null);
                Dispatcher.UIThread.RunJobs(); view.Activate();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                var video = view.GetLogicalDescendants().OfType<EndingVideoView>().Single();
                Click(Find(view, "single-player.end"));
                for (int i = 0; i < 2000 && !video.IsVisible; ++i)
                { if (dialog.IsVisible) Click(dialog.Choices.First().Value); view.Tick(); }
                WaitVideo(() => !video.Playing);
                Require(video.IsVisible && video.UnavailableText == text, "missing/failed ending video exposes the prepared arrival notice");
                var world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                var identity = dialog.Model!.Identity; ulong cursor = game.Player.SubmissionCursor;
                for (int i = 0; i < 3; ++i) view.Tick(false);
                Require(video.UnavailableText == text && dialog.Model.Identity == identity && cursor == game.Player.SubmissionCursor,
                    "unavailable text repaint retains its private decision without submitting anything");
                view.Measure(new(1100, 1000)); view.Arrange(new(0, 0, 1100, 1000)); view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
                using (var bitmap = new RenderTargetBitmap(new(1100, 1000), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, $"ending-fallback-{missing}.png"), PngBitmapEncoderOptions.Default); }
                if (!missing)
                {
                    Click(video.Replay); WaitVideo(() => !video.Playing);
                    Require(player.Calls == 2 && video.UnavailableText is null && video.Status == "Video complete.",
                        "successful retry clears only the unavailable-media text");
                }
                Require(world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                    && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(),
                    "fallback and retry preserve world and both random streams");
                Click(dialog.Choices[0]); view.Tick();
                Require(!video.IsVisible && video.UnavailableText is null && dialog.Prompt.StartsWith("Power history", StringComparison.Ordinal),
                    "accepted Continue clears fallback text and follows the actual outcome tail");
                Click(dialog.Choices[0]); view.Tick(); Require(dialog.Prompt == "Keep playing?", "fallback retains Keep playing");
                Click(dialog.Choices[1]);
                for (int i = 0; i < 2000 && (game.Busy || !game.NeedsInput); ++i)
                { view.Tick(); if (dialog.IsVisible) Click(dialog.Choices.First().Value); }
                Require(!game.Busy && game.NeedsInput, "fallback returns to settled input");
                window.Close();
            });
        return checks;
    }
}
