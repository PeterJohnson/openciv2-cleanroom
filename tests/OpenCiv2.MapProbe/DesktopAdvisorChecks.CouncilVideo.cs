using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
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
    private sealed class TrackedVideo : IPresentationVideo
    {
        private readonly NativeVideoPlayer player = new(new(Path.Combine(AppContext.BaseDirectory, "video", "ffmpeg"),
            Path.Combine(AppContext.BaseDirectory, "video", "ffprobe")), new SilentMedia());
        internal Func<VideoPixels, CancellationToken, Task>? LastFrame;
        public Task<VideoPlaybackResult> PlayAsync(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame, CancellationToken cancellation = default)
        { LastFrame = frame; return player.PlayAsync(request, frame, cancellation); }
    }
    private static void WaitVideo(Func<bool> done)
    {
        var clock = Stopwatch.StartNew();
        while (!done() && clock.Elapsed < TimeSpan.FromSeconds(15))
        { using var pause = new CancellationTokenSource(20); Dispatcher.UIThread.MainLoop(pause.Token); }
        if (!done()) throw new InvalidOperationException("Council video did not reach the expected boundary");
    }
    private static int VideoCouncilActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        if (Environment.GetEnvironmentVariable("OC2_TEST_COUNCIL_VIDEO") is not { } path) return 0;
        byte[] bytes = File.ReadAllBytes(path); int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeCouncilOwner((game, runtime) =>
        {
            var presentation = new SinglePlayerDesktopPresentation(); var player = new TrackedVideo();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            runtime.World.Civilizations[game.Player.Identity.Observer.Value].Government = Government.Monarchy;
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, videoPlayer: player);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
            Click(Find(view, "single-player." + LocalGameplaySession.Council)); view.Tick(false);
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            var video = view.GetLogicalDescendants().OfType<CouncilVideoView>().Single();
            var world = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.PresentationRandom.Capture();
            WaitVideo(() => video.Frames > 0);
            Dispatcher.UIThread.RunJobs();
            Require(video.HasImage && video.Playing && dialog.IsVisible, "actual council clip renders inside its private decision");
            using (var image = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { image.Render(view); image.Save(Path.Combine(output, "council-video.png"), PngBitmapEncoderOptions.Default); }
            var late = player.LastFrame!;
            Click(video.Skip); Require(!video.Playing && !video.HasImage && dialog.IsVisible, "skip conceals video and leaves the council decision pending");
            int frames = video.Frames;
            var lateTask = late(new(1, 1, [0, 255, 0, 255]), CancellationToken.None); WaitVideo(() => lateTask.IsCompleted);
            Require(video.Frames == frames && !video.HasImage, "late callbacks cannot reveal a skipped private frame");
            Click(video.Replay); WaitVideo(() => !video.Playing);
            Require(video.Status == "Video complete." && video.Frames == 4, "replay finishes the same authored range");
            Require(dialog.IsVisible && world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.PresentationRandom.Capture(),
                "skip, replay and decoding preserve the council command and prepared world/random state");
            FoundationSuite.RestoreCouncilOwner(game, false, new([]), (restored, _, _) =>
            {
                var command = restored.CaptureNativeScenarioOwner().PendingPlayerCommand!.Value;
                var retained = restored.ReadCouncil(command, restored.Player.Result(command)!.Interaction!.Id)!;
                Require(retained.Chapters[0].Clip!.Resource.File.Bytes.SequenceEqual(bytes), "native restore retains exact video bytes without reopening a source");
            });
            Click(dialog.Choices[1]); view.Tick(false); WaitVideo(() => video.Frames > 0);
            Require(dialog.Prompt.Contains("Science", StringComparison.Ordinal), "category change presents the newly retained chapter");
            Click(dialog.Choices[5]); view.Tick(false);
            Require(!video.Playing && !video.HasImage && !dialog.IsVisible, "normal close cancels active playback");
            window.Close();
        }, bytes);
        FoundationSuite.WithTimedCouncilOwner(1, false, saved =>
        {
            using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
            var presentation = new SinglePlayerDesktopPresentation(); var player = new TrackedVideo();
            var state = new HotseatDesktopState(saved, new(saved.View.Cursor, null, null, null, null, false, null, false, false),
                new(2, 0, 30, true, true, true, 100));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create }, presentation,
                "unused", _ => CoreSaveStatus.Success, () => { }, playWave: _ => { }, playMusic: _ => { });
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, videoPlayer: player);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            var video = view.GetLogicalDescendants().OfType<CouncilVideoView>().Single();
            var meeting = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Require(meeting.Council is null && !video.Playing && !video.HasImage, "saved council remains concealed before seat authentication");
            owner.Answer(owner.Access!, true, "Secret"); view.Activate(); owner.MarkInstalled(); view.Tick(false);
            WaitVideo(() => video.Frames > 0); var late = player.LastFrame!;
            WaitVideo(() => !fixture.TargetRuntime.World.PlayerPhaseActive);
            Require(meeting.Council is null && !video.Playing && !video.HasImage && !video.IsVisible, "actual timer expiry conceals portraits, captions and video without gameplay pumping");
            int frames = video.Frames; var lateTask = late(new(1, 1, [255, 0, 0, 255]), CancellationToken.None); WaitVideo(() => lateTask.IsCompleted);
            Require(video.Frames == frames && !video.HasImage, "late timer-era frames cannot cross the privacy barrier");
            window.Close();
        }, bytes);
        return checks;
    }
}
