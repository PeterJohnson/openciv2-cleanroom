using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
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
    internal static void RunLaunches(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        int checks = ShipFallback(atlas, fonts, output) + NativeSpaceshipTextActions(atlas, fonts, output) + LaunchMovieActions(atlas, fonts, output);
        File.WriteAllText(Path.Combine(output, "launches.json"), JsonSerializer.Serialize(new { passed = true, checks }));
        File.WriteAllText(Path.Combine(output, "launches.identity.json"), ApplicationIdentity.Read(typeof(DesktopAdvisorChecks).Assembly, typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        Console.WriteLine("Desktop launch checks passed: " + checks);
    }
    private static int LaunchMovieActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        string? clip = Environment.GetEnvironmentVariable("OC2_TEST_COUNCIL_VIDEO");
        byte[] bytes = clip is not null ? File.ReadAllBytes(clip) : [11, 22, 33];
        string source = Path.Combine(Path.GetFullPath(output), "launch-source");
        Directory.CreateDirectory(Path.Combine(source, "VIDEO")); File.WriteAllBytes(Path.Combine(source, "VIDEO", "LAUNCH.AVI"), bytes);
        var resources = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(
            ClassicGameplayResources.Capture(new(source), new(source, source, source), "GAME", new(), source, source)));
        Directory.Delete(source, true);
        foreach (bool native in new[] { false, true })
            FoundationSuite.WithLaunchMovieOwner(native, bytes, (game, runtime) =>
            {
                string path = Path.Combine(Path.GetFullPath(output), "launch-" + native + ".oc2save");
                byte[]? before = null;
                var display = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () =>
                {
                    byte[] image = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                    before ??= image; File.WriteAllBytes(path, image); return CoreSaveStatus.Success;
                }, path, display);
                DesktopEncyclopedia.Attach(owner, () => resources);
                if (!native) owner.ConfigureNativeSave(path, engine =>
                {
                    byte[] image = DesktopSinglePlayerSaveCodec.Encode(new(engine, display.Capture(), resources, false, new([])));
                    before ??= image; File.WriteAllBytes(path, image); return CoreSaveStatus.Success;
                }, primary: true);
                Run(owner, display, runtime, native + "-live", new WonderVideo());
                if (!native)
                {
                    var targetDisplay = new SinglePlayerDesktopPresentation();
                    using var restored = DesktopSinglePlayerPersistence.Load(before!, output, targetDisplay, null, null, default, null, null)!;
                    Run(restored, targetDisplay, null, "ordinary-restored", new WonderVideo());
                }
                else FoundationSuite.WithRestoredNativeOwnerState(NativeScenarioOwnerStateCodec.Decode(before!), (restored, target) =>
                {
                    var targetDisplay = new SinglePlayerDesktopPresentation();
                    using var resumed = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, path, targetDisplay);
                    DesktopEncyclopedia.Attach(resumed, () => resources);
                    Run(resumed, targetDisplay, target, "native-restored", new WonderVideo());
                    Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                        && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                        && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "restored native launch matches world and both RNG streams");
                });
            });
        foreach (bool failed in new[] { false, true })
        {
            if (!failed && clip is null) continue;
            FoundationSuite.WithLaunchMovieOwner(true, bytes, (game, runtime) =>
            {
                var display = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", display);
                DesktopEncyclopedia.Attach(owner, () => resources);
                Run(owner, display, runtime, failed ? "failed" : "decoded", failed ? new UnavailableEndingVideo() : new TrackedVideo());
            });
        }
        FoundationSuite.WithLaunchMovieOwner(true, null, (game, runtime) =>
        {
            var display = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", display);
            DesktopEncyclopedia.Attach(owner, () => resources);
            Run(owner, display, runtime, "missing-native", new WonderVideo(), expectedVideo: false);
        });
        return checks;

        void Run(SinglePlayerDesktopGame owner, SinglePlayerDesktopPresentation display, SessionRuntime? runtime, string profile, IPresentationVideo player, bool expectedVideo = true)
        {
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display, painter, false, videoPlayer: player);
            var window = new Window { Width = 1100, Height = 1000, Content = view }; window.Show(); view.AttachAutomation(null); Dispatcher.UIThread.RunJobs(); view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            var video = view.GetLogicalDescendants().OfType<LaunchVideoView>().Single();
            Click(Find(view, "single-player.save"));
            Click(Find(view, "single-player." + SinglePlayerSession.Spaceship));
            bool graphical = profile == "ordinary-restored";
            for (int stage = 0; stage < (graphical ? 2 : 3); ++stage)
            {
                for (int i = 0; i < 2000 && !dialog.IsVisible; ++i) view.Tick();
                Require(dialog.IsVisible, "ship selection/report/confirmation reaches actual desktop controls");
                if (stage == 1) Require((dialog.Ship is not null) == graphical, "desktop restoration installs the graphical window factory");
                Click(dialog.Choices[stage == 0 ? owner.Player!.Identity.Observer.Value : 1]); view.Tick();
            }
            for (int i = 0; i < 2000 && !video.IsVisible; ++i) view.Tick();
            Require(video.IsVisible, "accepted launch opens its private movie stage");
            var identity = dialog.Model!.Identity; int actor = owner.Player!.Identity.Observer.Value;
            byte[]? world = runtime is null ? null : NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime?.GameplayRandom.Capture(); var cosmetic = runtime?.PresentationRandom.Capture();
            if (runtime is not null) Require(!runtime.World.Civilizations[actor].SpaceshipFlags.Launched, "launch waits for its accepted presentation continuation");
            if (!expectedVideo)
            { Require(!video.Playing && !video.HasImage && video.Status.Contains("unavailable", StringComparison.OrdinalIgnoreCase), "missing native launch video does not select the available classic movie"); }
            else if (player is WonderVideo held)
            {
                WaitVideo(() => video.HasImage);
                Require(held.Request!.StartFrame == 0 && held.Request.EndFrame is null && held.Request.Encoded.Span.SequenceEqual(bytes), "captured launch plays whole movie");
                for (int i = 0; i < 3; ++i) view.Tick(false);
                Require(held.Calls == 1, "repaint does not restart launch playback");
                var late = held.Frame!; Click(video.Skip);
                Require(!video.Playing && !video.HasImage && dialog.Model!.Identity == identity, "Skip revokes frames without submitting a second launch");
                int frames = video.Frames; var stale = late(new(1, 1, [0, 255, 0, 255]), CancellationToken.None); WaitVideo(() => stale.IsCompleted);
                Require(frames == video.Frames && !video.HasImage, "late frames stay revoked");
                Click(video.Replay); WaitVideo(() => video.HasImage);
                Require(held.Calls == 2, "Replay uses captured media without repeating the accepted decision");
            }
            else
            {
                WaitVideo(() => !video.Playing);
                Require(player is UnavailableEndingVideo ? video.Status.Contains("Authored decoder failure", StringComparison.Ordinal) : video.HasImage && video.Frames == 4,
                    "real decoder completes or reports its explicit failure");
            }
            if (runtime is not null) Require(world!.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(), "playback and repaint do not mutate world or RNG");
            Require(!owner.Game.CanCaptureNativeOwner && !owner.Game.CanCaptureNativeScenarioOwner, "pending launch remains unsavable");
            view.Measure(new(1100, 1000)); view.Arrange(new(0, 0, 1100, 1000)); view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
            using (var bitmap = new RenderTargetBitmap(new(1100, 1000), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "launch-" + profile + ".png"), PngBitmapEncoderOptions.Default); }
            Click(dialog.Choices[0]);
            if (graphical)
            {
                for (int i = 0; i < 2000 && dialog.Ship is null; ++i) view.Tick(false);
                Require(dialog.Ship?.Ship.Launched == true && !dialog.Choices.ContainsKey(1), "graphical launch returns to an in-flight report");
                Click(dialog.Choices[0]);
            }
            // The fixture spent its last settler before launch. Stop at V07 before F04 continues.
            for (int i = 0; i < 2000 && owner.Game.Busy; ++i) view.Tick(false);
            Require(!owner.Game.Busy && !video.IsVisible && !video.HasImage, "Continue revokes media and completes V07");
            Require(!owner.Player.Reply(identity.Interaction, 0).Accepted, "completed launch rejects a repeated stale reply");
            if (runtime is not null) Require(runtime.World.Civilizations[actor].SpaceshipFlags.Launched, "ship enters launched state");
            Require(owner.CanSave, "settled launched game can save"); Click(Find(view, "single-player.save"));
            window.Close();
        }
    }
}
