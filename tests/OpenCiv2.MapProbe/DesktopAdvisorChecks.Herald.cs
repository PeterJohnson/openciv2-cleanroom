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
    internal static void RunHerald(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        int checks = HeraldActions(atlas, fonts, output);
        File.WriteAllText(Path.Combine(output, "herald.json"), JsonSerializer.Serialize(new { passed = true, checks }));
        File.WriteAllText(Path.Combine(output, "herald.identity.json"), ApplicationIdentity.Read(typeof(DesktopAdvisorChecks).Assembly, typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        Console.WriteLine("Desktop herald checks passed: " + checks);
    }
    private static int HeraldActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        string source = Path.Combine(Path.GetFullPath(output), "herald-source");
        Directory.CreateDirectory(Path.Combine(source, "KINGS"));
        File.WriteAllBytes(Path.Combine(source, "KINGS", "HRLDRUS.AVI"), [11, 22, 33]);
        var resources = ClassicGameplayResources.Capture(new(source), new(source, source, source), "GAME", new(), source, source);
        Directory.Delete(source, true);
        foreach (bool ordinary in new[] { true, false })
            FoundationSuite.WithDesktopHeraldOwner(ordinary, (game, runtime, command) =>
            {
                var display = new SinglePlayerDesktopPresentation(); var player = new WonderVideo();
                string path = Path.Combine(Path.GetFullPath(output), "herald-pending.oc2save");
                using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, path, display) { FollowOnAttach = command };
                DesktopEncyclopedia.Attach(owner, () => resources);
                if (ordinary)
                    owner.ConfigureNativeSave(path, engine =>
                    {
                        File.WriteAllBytes(path, DesktopSinglePlayerSaveCodec.Encode(new(engine, display.Capture(), resources, false, new([]))));
                        return CoreSaveStatus.Success;
                    }, primary: true);
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, display, painter, false, videoPlayer: player);
                var window = new Window { Width = 1100, Height = 950, Content = view }; window.Show(); view.AttachAutomation(null); Dispatcher.UIThread.RunJobs(); view.Activate();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                var video = view.GetLogicalDescendants().OfType<HeraldVideoView>().Single();
                WaitVideo(() => video.HasImage);
                Require(dialog.IsVisible && video.Playing && player.Request!.StartFrame == 0 && player.Request.EndFrame == 29,
                    "actual V05 audience opens only the selected original greeting range");
                Require(player.Request!.Encoded.Span.SequenceEqual(new byte[] { 11, 22, 33 }), "herald bytes survive source deletion");
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                ulong cursor = game.Player.SubmissionCursor; string prompt = dialog.Prompt;
                var identity = dialog.Model!.Identity;
                for (int i = 0; i < 3; ++i) view.Tick(false);
                Require(player.Calls == 1 && dialog.Model!.Identity == identity && cursor == game.Player.SubmissionCursor,
                    "herald repaint neither restarts media nor replaces the private decision");
                Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                    && cosmetic == runtime.PresentationRandom.Capture(), "herald reads and redraws preserve both random streams and gameplay");
                var late = player.Frame!; Click(video.Skip);
                Require(!video.Playing && !video.HasImage && dialog.Prompt == prompt, "Skip affects only the herald video");
                int frames = video.Frames; var stale = late(new(1, 1, [0, 255, 0, 255]), CancellationToken.None); WaitVideo(() => stale.IsCompleted);
                Require(video.Frames == frames && !video.HasImage, "late herald frames cannot return after Skip");
                Click(video.Replay); WaitVideo(() => video.HasImage);
                Require(player.Calls == 2, "Replay requests the same captured range without answering diplomacy");
                if (ordinary)
                {
                    Require(Find(view, "single-player.save").IsEnabled, "existing native audience checkpoint enables desktop Save during playback");
                    Click(Find(view, "single-player.save"));
                    var nextDisplay = new SinglePlayerDesktopPresentation();
                    using var restored = DesktopSinglePlayerPersistence.Load(File.ReadAllBytes(path), output, nextDisplay, null, null, CancellationToken.None, null, null)!;
                    using var nextPainter = new MapPainter(atlas, fonts); var nextPlayer = new WonderVideo();
                    var nextView = new SinglePlayerView(restored, nextDisplay, nextPainter, false, videoPlayer: nextPlayer);
                    var nextWindow = new Window { Width = 1100, Height = 950, Content = nextView }; nextWindow.Show(); nextView.AttachAutomation(null); nextView.Activate();
                    var nextDialog = nextView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    var nextVideo = nextView.GetLogicalDescendants().OfType<HeraldVideoView>().Single();
                    WaitVideo(() => nextVideo.HasImage);
                    Require(nextDialog.Prompt == prompt && nextPlayer.Request!.Encoded.Span.SequenceEqual(new byte[] { 11, 22, 33 }),
                        "actual source-free desktop restore reconstructs audience presentation and its exact media");
                    Click(nextDialog.Choices[0]); nextView.Tick(false);
                    Require(!nextVideo.IsVisible && !nextVideo.HasImage && !restored.Game.Busy, "restored diplomatic answer completes and revokes video");
                    nextWindow.Close();
                }
                using (var bitmap = new RenderTargetBitmap(new(1100, 950), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, "herald-audience-" + ordinary + ".png"), PngBitmapEncoderOptions.Default); }
                Click(video.Skip);
                player.FailNext = true;
                Click(video.Replay);
                WaitVideo(() => !video.Playing && video.Status.Contains("Test decoder rejected herald", StringComparison.Ordinal));
                Require(dialog.Model?.Identity == identity && dialog.Prompt == prompt && dialog.Choices[0].IsEffectivelyEnabled
                    && game.Player.SubmissionCursor == cursor && video.Replay.IsEnabled,
                    "A decoder failure retains the exact private decision and its usable replies");
                Click(video.Replay);
                WaitVideo(() => video.HasImage);
                Require(player.Calls == 4 && player.Request?.StartFrame == 0, "Replay recovers the original herald after failure");
                Click(dialog.Choices[0]); view.Tick(false);
                Require(!video.IsVisible && !video.HasImage && !runtime.World.Diplomacy.AiMeetingActive,
                    "normal audience completion revokes playback and follows actual V05 cleanup");
                window.Close();
            });
        FoundationSuite.WithDesktopHeraldHotseatOwner(saved =>
        {
            using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
            var display = new SinglePlayerDesktopPresentation(); var player = new WonderVideo();
            var state = new HotseatDesktopState(saved, new(saved.View.Cursor, null, null, null, null, false, null, false, false),
                new(2, 0, 30, true, true, true, 100));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = display.Create }, display,
                "unused", _ => CoreSaveStatus.Success, () => { }, playWave: _ => { }, playMusic: _ => { });
            DesktopEncyclopedia.Attach(owner, () => resources);
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display, painter, false, videoPlayer: player);
            var window = new Window { Width = 1100, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            var video = view.GetLogicalDescendants().OfType<HeraldVideoView>().Single();
            Require(!video.IsVisible && !video.HasImage && player.Calls == 0, "saved audience herald is concealed before authentication");
            owner.Answer(owner.Access!, true, "Secret"); view.Activate(); owner.MarkInstalled(); view.Tick(false);
            WaitVideo(() => video.HasImage); var late = player.Frame!;
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            string prompt = dialog.Prompt;
            WaitVideo(() => !fixture.TargetRuntime.World.PlayerPhaseActive);
            Require(!video.IsVisible && !video.HasImage && dialog.Prompt == prompt, "timer stops herald media without answering a required diplomatic choice");
            view.Tick(false); Require(!video.IsVisible, "expired timer suppresses automatic restart on repaint");
            int frames = video.Frames; var stale = late(new(1, 1, [0, 255, 0, 255]), CancellationToken.None); WaitVideo(() => stale.IsCompleted);
            Require(frames == video.Frames && !video.HasImage, "late callbacks cannot cross the timeout boundary");
            window.Close();
        });
        return checks;
    }
}
