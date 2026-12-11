using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeSpaceshipTextActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeSpaceshipTextOwner((game, runtime) =>
        {
            string path = Path.Combine(output, "native-spaceship.oc2owner"); int saves = 0;
            var display = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () =>
            { File.WriteAllBytes(path, NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner())); ++saves; return CoreSaveStatus.Success; }, path, display);
            DesktopEncyclopedia.Attach(owner, () => ClassicGameplayResources.WithoutClassicFiles("", new("", "", ""), "GAME", "", ""));
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display, painter, false, videoPlayer: new WonderVideo());
            var window = new Window { Width = 1100, Height = 1000, Content = view }; window.Show();
            try
            {
                Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                int actor = game.Player.Identity.Observer.Value; ulong cursor = game.Player.SubmissionCursor;
                for (int attempt = 0; attempt < 2; ++attempt)
                {
                    Click(Find(view, "single-player." + SinglePlayerSession.Spaceship)); Tick(view);
                    Require(dialog.IsVisible && dialog.Prompt == "spaceship.select café %STRING0 ^", "actual ship selector uses native text");
                    Click(dialog.Choices[actor]); Tick(view);
                    Require(dialog.IsVisible && dialog.Prompt.StartsWith("spaceship.heading café", StringComparison.Ordinal)
                        && dialog.Prompt.Contains("spaceship.population café %STRING0 ^ | number=40000", StringComparison.Ordinal), "native ship report shows calculated values");
                    Require(dialog.Model!.Spec.Options!.Single(o => o.Value == 1).Label == "spaceship.launch-spaceship café %STRING0 ^", "report preserves native label and launch response");
                    Require(!Find(view, "single-player.save").IsEnabled && !game.CanCaptureNativeScenarioOwner, "pending native ship report remains unsaveable");
                    byte[] report = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                    Tick(view);
                    Require(report.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                        && cosmetic == runtime.PresentationRandom.Capture(), "report repaint does not recalculate or consume randomness");
                    Click(dialog.Choices[1]); Tick(view);
                    Require(dialog.Prompt.StartsWith("spaceship.confirm café %STRING0 ^ | number=", StringComparison.Ordinal), "launch confirmation uses selected native text");
                    Click(dialog.Choices[attempt]); Tick(view);
                    Require(!runtime.World.Civilizations[actor].SpaceshipFlags.Launched, "cancel and accepted presentation entry do not prematurely launch");
                    if (attempt == 0) Require(!dialog.IsVisible, "declining confirmation closes without launching");
                }
                var launch = view.GetLogicalDescendants().OfType<LaunchVideoView>().Single();
                Require(dialog.IsVisible && dialog.Prompt == "spaceship.launching café %STRING0 ^ | adjective=Launch", "native launch caption reaches actual private dialog");
                Require(launch.IsVisible && launch.Status.Contains("unavailable", StringComparison.OrdinalIgnoreCase), "missing native launch movie is explicit");
                Require(!Find(view, "single-player.save").IsEnabled && !game.CanCaptureNativeScenarioOwner, "accepted pending launch remains unsaveable");
                var accepted = dialog.Model!.Identity; var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                Tick(view);
                Require(accepted == dialog.Model!.Identity && before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "waiting at launch presentation preserves accepted command and effects");
                Screenshot(view, "native-spaceship-launch.png");
                Click(dialog.Choices[0]); Tick(view);
                Require(!dialog.IsVisible && runtime.World.Civilizations[actor].SpaceshipFlags.Launched, "Continue completes the existing V07 launch");
                Require(game.Player.SubmissionCursor == cursor + 2, "cancelled and completed launch flows submit one command each");
                Require(Find(view, "single-player.save").IsEnabled, "completed launch enables actual Save");
                Click(Find(view, "single-player.save")); Require(saves == 1, "desktop Save writes settled launched owner");
                FoundationSuite.WithRestoredNativeOwnerState(NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(path)), (restored, target) =>
                {
                    var nextDisplay = new SinglePlayerDesktopPresentation();
                    using var nextOwner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", nextDisplay);
                    using var nextPainter = new MapPainter(atlas, fonts);
                    var nextView = new SinglePlayerView(nextOwner, nextDisplay, nextPainter, false);
                    var nextWindow = new Window { Width = 1100, Height = 1000, Content = nextView }; nextWindow.Show();
                    try
                    {
                        Dispatcher.UIThread.RunJobs(); nextView.AttachAutomation(null); nextView.Activate();
                        Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "fresh owner preserves the launched world and both RNG streams");
                        var notices = game.Player.ObserveNotices()!; var restoredNotices = restored.Game.Player.ObserveNotices()!;
                        Require(notices.Items.SequenceEqual(restoredNotices.Items) && notices.Omitted == restoredNotices.Omitted, "restoration does not repeat launch notices");
                        short firstLaunch = target.World.Globals.FirstLaunchTurn;
                        Click(Find(nextView, "single-player." + SinglePlayerSession.Spaceship)); Tick(nextView);
                        var nextDialog = nextView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Click(nextDialog.Choices[actor]); Tick(nextView);
                        Require(nextDialog.IsVisible && nextDialog.Prompt.Contains("spaceship.in-flight café %STRING0 ^ | date=", StringComparison.Ordinal)
                            && nextDialog.Prompt.Contains(target.World.Civilizations[actor].SpaceshipArrivalYear < 0 ? "Native before %STRING0" : "Native after %STRING0", StringComparison.Ordinal), "fresh desktop report uses archived native arrival date labels");
                        Require(nextDialog.Model!.Spec.Choices.SequenceEqual(new[] { 0 }), "launched report cannot offer another launch");
                        Screenshot(nextView, "native-spaceship-restored.png");
                        Click(nextDialog.Choices[0]); Tick(nextView);
                        Require(target.World.Globals.FirstLaunchTurn == firstLaunch && target.World.Civilizations[actor].SpaceshipFlags.Launched, "viewing restored ship leaves launch marker intact");
                    }
                    finally { nextWindow.Close(); }
                });
            }
            finally { window.Close(); }
        });
        return checks;
        static void Tick(SinglePlayerView view) { for (int i = 0; i < 100; ++i) view.Tick(false); Dispatcher.UIThread.RunJobs(); }
        void Screenshot(Control view, string file)
        {
            using var bitmap = new RenderTargetBitmap(new(1100, 1000), new(96, 96)); bitmap.Render(view);
            bitmap.Save(Path.Combine(output, file), PngBitmapEncoderOptions.Default);
        }
    }
}
