using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private sealed class WonderVideo : IPresentationVideo
    {
        internal bool FailNext;
        internal int Calls;
        internal Func<VideoPixels, CancellationToken, Task>? Frame;
        internal VideoRequest? Request;
        public async Task<VideoPlaybackResult> PlayAsync(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame, CancellationToken cancellation = default)
        {
            ++Calls; Frame = frame; Request = request;
            if (FailNext)
            {
                FailNext = false;
                throw new InvalidDataException("Test decoder rejected herald");
            }
            await frame(new(1, 1, [0, 128, 255, 255]), cancellation);
            await Task.Delay(Timeout.Infinite, cancellation);
            return new(MediaResult.Completed);
        }
    }
    private static int WonderActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        var presentation = new SinglePlayerDesktopPresentation();
        FoundationSuite.WithDesktopWonderOwner(presentation.Create, (game, runtime) =>
        {
            var player = new WonderVideo();
            var media = new WonderMovieMedia("authored-wonder", new([1, 2, 3]), null);
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            owner.ConfigureWonderMovies(index => index == 0 ? media : throw new InvalidOperationException("Wrong wonder requested"));
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, videoPlayer: player);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
            var video = view.GetLogicalDescendants().OfType<WonderMovieView>().Single();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Click(Find(view, "single-player.end"));
            for (int i = 0; i < 2000 && !video.IsVisible; ++i)
            {
                view.Tick();
                if (dialog.IsVisible)
                {
                    var spec = dialog.Model!.Spec;
                    int choice = spec.Options?.FirstOrDefault(o => o.Label == "Close council")?.Value ?? spec.DefaultChoice ?? spec.Choices[0];
                    Click(dialog.Choices[choice]);
                }
            }
            Require(video.IsVisible && runtime.World.Globals.WonderCity[0] >= 0, "real C06 completion publishes the wonder before opening its movie");
            WaitVideo(() => video.HasImage);
            Require(player.Calls == 1 && player.Request!.Encoded.Span.SequenceEqual(media.Video.ToArray()), "automatic caller selects its exact retained media once");
            Require(video.Notice!.Name == runtime.Process.Rules.Definitions.Improvements[39].Identity.Name, "wonder title uses installed rules");
            var world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            ulong cursor = game.Player.SubmissionCursor;
            for (int i = 0; i < 3; ++i) view.Tick();
            Require(world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                && cosmetic == runtime.PresentationRandom.Capture() && cursor == game.Player.SubmissionCursor,
                "visible wonder holds caller continuation without extra commands or random draws");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "wonder-completion.png"), PngBitmapEncoderOptions.Default); }
            var late = player.Frame!; Click(video.Skip);
            Require(!video.Playing && !video.HasImage && video.IsVisible, "Skip releases video but retains completion information");
            int frames = video.Frames; var pending = late(new(1, 1, [0, 255, 0, 255]), CancellationToken.None); WaitVideo(() => pending.IsCompleted);
            Require(video.Frames == frames && !video.HasImage, "stale movie frames cannot return after Skip");
            Click(video.Continue);
            Require(!video.IsVisible && view.GetLogicalDescendants().OfType<EncyclopediaView>().Single().IsVisible,
                "Continue opens caller-requested wonder improvement help");
            Require(world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "playback and help do not undo or duplicate construction");
            Click(Find(view, "encyclopedia.close"));
            for (int i = 0; i < 2000; ++i)
            {
                view.Tick();
                if (dialog.IsVisible)
                {
                    var spec = dialog.Model!.Spec;
                    int choice = spec.Options?.FirstOrDefault(o => o.Label == "Close council")?.Value ?? spec.DefaultChoice ?? spec.Choices[0];
                    Click(dialog.Choices[choice]);
                }
                if (!game.Busy && game.Player.ObserveSinglePlayer()!.CanAct) break;
            }
            Require(!game.Busy && game.Player.ObserveSinglePlayer()!.CanAct && player.Calls == 1,
                "caller resumes to human input exactly once after completion help closes");
            Require(runtime.World.Globals.WonderCity[0] >= 0 && game.CanCaptureNativeOwner,
                "completed wonder survives and the normal native save boundary returns");
            var resources = ClassicGameplayResources.WithoutClassicFiles(output, new(output, output, output), "GAME", output, output);
            var movies = resources.WonderVideos.Movies.ToArray(); movies[0] = new(media.Identity, media.Video, null);
            resources = new(resources.Working, resources.Context, resources.ScenarioDirectory, resources.MediaHome,
                resources.Text, resources.Waves, resources.Graphics, resources.CouncilVideos, new(movies));
            string saved = Path.Combine(output, "wonder-completed.oc2save");
            File.WriteAllBytes(saved, DesktopSinglePlayerSaveCodec.Encode(new(game.CaptureNativeOwner(), presentation.Capture(), resources, true, new([]))));
            var display = new SinglePlayerDesktopPresentation();
            using var restored = DesktopSinglePlayerPersistence.Load(File.ReadAllBytes(saved), output, display, null, null, CancellationToken.None, null, null)!;
            Require(restored.ReadWonderMovie(0)!.Video.SequenceEqual(media.Video) && !display.HasWonderMovie,
                "source-free desktop restore retains selected bytes without replaying an already completed movie");
            window.Close();
            Require(!video.IsVisible && !presentation.HasWonderMovie, "detach clears active and queued movie presentation");
        });
        FoundationSuite.WithTimedCouncilOwner(1, false, saved =>
        {
            using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
            var display = new SinglePlayerDesktopPresentation(); var player = new WonderVideo();
            var state = new HotseatDesktopState(saved, new(saved.View.Cursor, null, null, null, null, false, null, false, false),
                new(2, 0, 30, true, true, true, 100));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = display.Create }, display,
                "unused", _ => CoreSaveStatus.Success, () => { }, playWave: _ => { }, playMusic: _ => { });
            owner.ConfigureWonderMovies(_ => new("private", new([1]), null));
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display, painter, false, videoPlayer: player);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            Require(owner.ReadWonderMovie(0) is null, "concealed seat cannot read movie resources");
            owner.Answer(owner.Access!, true, "Secret"); view.Activate(); owner.MarkInstalled(); view.Tick(false);
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Click(dialog.Choices[5]); view.Tick(false);
            var callbacks = display.Create(fixture.TargetRuntime, () => throw new InvalidOperationException("No gameplay callback"),
                _ => throw new InvalidOperationException("No recipient lookup"), () => throw new InvalidOperationException("No gameplay service"));
            callbacks.Cities.WonderMovie(0); view.Tick(false);
            var video = view.GetLogicalDescendants().OfType<WonderMovieView>().Single();
            WaitVideo(() => video.HasImage);
            var late = player.Frame!;
            WaitVideo(() => !fixture.TargetRuntime.World.PlayerPhaseActive);
            Require(!video.IsVisible && !video.HasImage && !display.HasWonderMovie,
                "independent hotseat timer conceals active and queued movie presentation without gameplay pumping");
            int frames = video.Frames; var stale = late(new(1, 1, [0, 255, 0, 255]), CancellationToken.None); WaitVideo(() => stale.IsCompleted);
            Require(video.Frames == frames && !video.HasImage, "late movie frames cannot cross hotseat timeout");
            callbacks.Gameplay.Effects.SuppressWonders(); callbacks.Cities.WonderMovie(0);
            Require(!display.HasWonderMovie && display.SuppressWonders, "scenario suppression rejects future movie requests");
            window.Close();
        });
        return checks;
    }
}
