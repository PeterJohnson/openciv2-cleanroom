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
    private sealed class UnavailableEndingVideo : IPresentationVideo
    {
        public Task<VideoPlaybackResult> PlayAsync(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame,
            CancellationToken cancellation = default) => Task.FromResult(new VideoPlaybackResult(MediaResult.Unavailable, "Authored decoder failure"));
    }
    private static int EndingMovieActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        string? clip = Environment.GetEnvironmentVariable("OC2_TEST_COUNCIL_VIDEO");
        byte[] bytes = clip is not null ? File.ReadAllBytes(clip) : [11, 22, 33];
        string source = Path.Combine(Path.GetFullPath(output), "ending-movie-source");
        Directory.CreateDirectory(Path.Combine(source, "VIDEO"));
        File.WriteAllBytes(Path.Combine(source, "LOSER.AVI"), bytes); File.WriteAllBytes(Path.Combine(source, "VIDEO", "WINWIN.AVI"), bytes);
        var resources = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(
            ClassicGameplayResources.Capture(new(source), new(source, source, source), "GAME", new(), source, source)));
        Directory.Delete(source, true);
        foreach (bool native in new[] { false, true })
            foreach (bool defeat in new[] { false, true })
                FoundationSuite.WithEndingMovieOwner(native, defeat, bytes, (game, runtime) =>
                {
                    string file = Path.Combine(Path.GetFullPath(output), $"ending-movie-{native}-{defeat}.oc2save");
                    byte[]? before = null;
                    var display = new SinglePlayerDesktopPresentation();
                    using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, file, display);
                    DesktopEncyclopedia.Attach(owner, () => resources);
                    if (!native) owner.ConfigureNativeSave(file, engine =>
                    {
                        byte[] image = DesktopSinglePlayerSaveCodec.Encode(new(engine, display.Capture(), resources, false, new([])));
                        before ??= image; File.WriteAllBytes(file, image); return CoreSaveStatus.Success;
                    }, primary: true);
                    else before = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                    Run(owner, display, runtime, "live", new WonderVideo());
                    if (!native)
                    {
                        var resumedDisplay = new SinglePlayerDesktopPresentation();
                        using var restored = DesktopSinglePlayerPersistence.Load(before!, output, resumedDisplay, null, null, default, null, null)!;
                        Run(restored, resumedDisplay, null, "restored", new WonderVideo());
                    }
                    else FoundationSuite.WithRestoredNativeOwnerState(NativeScenarioOwnerStateCodec.Decode(before!), (restored, target) =>
                    {
                        var resumedDisplay = new SinglePlayerDesktopPresentation();
                        using var resumed = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, file, resumedDisplay);
                        DesktopEncyclopedia.Attach(resumed, () => resources);
                        Run(resumed, resumedDisplay, target, "restored", new WonderVideo());
                        Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                            && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "native ending movie completion matches restored world and both random streams");
                    });
                });
        // Real decoder and declared failure both use the actual V08 caller. No stock substitution.
        foreach (bool failed in new[] { false, true })
        {
            if (!failed && clip is null) continue;
            FoundationSuite.WithEndingMovieOwner(true, false, bytes, (game, runtime) =>
            {
                var display = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", display);
                DesktopEncyclopedia.Attach(owner, () => resources);
                Run(owner, display, runtime, failed ? "failed" : "decoded", failed ? new UnavailableEndingVideo() : new TrackedVideo());
            });
        }
        return checks;

        void Run(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation display, SessionRuntime? runtime, string profile, IPresentationVideo player)
        {
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display, painter, false, videoPlayer: player);
            var window = new Window { Width = 1100, Height = 1000, Content = view }; window.Show(); view.AttachAutomation(null); Dispatcher.UIThread.RunJobs(); view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            var video = view.GetLogicalDescendants().OfType<EndingVideoView>().Single();
            if (owner.CanSaveNative) { Click(Find(view, "single-player.save")); Require(owner.CanSaveNative, "Save before ending preserves the settled owner"); }
            Click(Find(view, "single-player.end"));
            for (int i = 0; i < 2000 && !video.IsVisible; ++i)
            {
                if (dialog.IsVisible) Click(dialog.Choices.First().Value);
                view.Tick();
            }
            Require(video.IsVisible && dialog.Model!.Spec.Ending is EndingKind.Defeat or EndingKind.Arrival, "real V08 notice selects its ending movie");
            string prompt = dialog.Prompt; var identity = dialog.Model!.Identity;
            bool defeated = dialog.Model.Spec.Ending == EndingKind.Defeat;
            byte[]? world = runtime is null ? null : NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime?.GameplayRandom.Capture(); var cosmetic = runtime?.PresentationRandom.Capture();
            ulong cursor = owner.Game.Player.SubmissionCursor;
            if (player is WonderVideo held)
            {
                WaitVideo(() => video.HasImage);
                Require(held.Request!.StartFrame == 0 && held.Request.EndFrame is null && held.Request.Encoded.Span.SequenceEqual(bytes), "ending plays the complete captured movie, without an invented range");
                for (int i = 0; i < 3; ++i) view.Tick(false);
                Require(held.Calls == 1 && cursor == owner.Game.Player.SubmissionCursor, "ending repaint does not restart playback or submit a response");
                var late = held.Frame!; Click(video.Skip);
                Require(!video.Playing && !video.HasImage && dialog.Prompt == prompt, "Skip changes only ending playback");
                int frames = video.Frames; var stale = late(new(1, 1, [0, 255, 0, 255]), CancellationToken.None); WaitVideo(() => stale.IsCompleted);
                Require(frames == video.Frames && !video.HasImage, "late skipped frames stay revoked");
                Click(video.Replay); WaitVideo(() => video.HasImage); Require(held.Calls == 2, "Replay uses the same movie without answering V08");
            }
            else
            {
                WaitVideo(() => !video.Playing);
                Require(player is UnavailableEndingVideo ? video.Status.Contains("Authored decoder failure", StringComparison.Ordinal) : video.HasImage && video.Frames == 4,
                    "actual decoding completes four authored frames, or reports the injected failure");
                Require(dialog.Model!.Identity == identity, "completion/failure cannot answer the ending");
            }
            if (runtime is not null)
                Require(world!.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                    && cosmetic == runtime.PresentationRandom.Capture(), "ending playback preserves world and both random streams");
            Require(!owner.Game.CanCaptureNativeOwner && !owner.Game.CanCaptureNativeScenarioOwner, "pending ending remains explicitly unsavable");
            view.Measure(new(1100, 1000)); view.Arrange(new(0, 0, 1100, 1000)); view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
            using (var bitmap = new RenderTargetBitmap(new(1100, 1000), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, $"ending-movie-{dialog.Model!.Spec.Ending}-{profile}.png"), PngBitmapEncoderOptions.Default); }
            Click(dialog.Choices[0]); view.Tick();
            Require(!video.IsVisible && !video.HasImage && dialog.Prompt.StartsWith("Power history", StringComparison.Ordinal), "Continue revokes playback and follows V08 history");
            Click(dialog.Choices[0]); view.Tick();
            if (defeated)
            {
                for (int i = 0; i < 2000 && !owner.Stopped; ++i) view.Tick();
                Require(owner.Stopped && !video.HasImage, "defeat movie follows the actual V08 quit tail");
                window.Close(); return;
            }
            Require(dialog.Prompt == "Keep playing?", "movie path retains the V08 continuation");
            Click(dialog.Choices[1]);
            for (int i = 0; i < 2000 && (owner.Game.Busy || !owner.Game.NeedsInput); ++i)
            { view.Tick(); if (dialog.IsVisible) Click(dialog.Choices.First().Value); }
            Require(!owner.Game.Busy && owner.Game.NeedsInput, "ending returns to settled human input");
            window.Close();
        }
    }
}
