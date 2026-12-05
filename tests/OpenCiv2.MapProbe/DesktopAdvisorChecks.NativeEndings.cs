using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeEndingActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeEndingReadyOwner((game, runtime) =>
        {
            NativeScenarioOwnerState? saved = null;
            var live = Run(game, runtime, "live");
            FoundationSuite.WithRestoredNativeOwnerState(saved!, (restored, state) =>
            {
                var resumed = Run(restored.Game, state, "restored");
                Require(live.Prompt == resumed.Prompt && live.World.SequenceEqual(resumed.World)
                    && live.Gameplay == resumed.Gameplay && live.Presentation == resumed.Presentation,
                    "native ending saved before the outcome restores identical completion and both random streams");
            });

            (string Prompt, byte[] World, RandomCheckpoint Gameplay, RandomCheckpoint Presentation) Run(
                SinglePlayerGame current, SessionRuntime state, string profile)
            {
                string file = Path.Combine(output, $"native-ending-{profile}.oc2owner"); int saves = 0;
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(current, () =>
                {
                    File.WriteAllBytes(file, NativeScenarioOwnerStateCodec.Encode(current.CaptureNativeScenarioOwner()));
                    if (profile == "live" && saves == 0) saved = NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(file));
                    ++saves; return CoreSaveStatus.Success;
                }, file, presentation);
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
                Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                Require(Find(view, "single-player.save").IsEnabled, "settled native ending owner exposes Save");
                Click(Find(view, "single-player.save"));
                Require(saves == 1, "desktop Save captures the native ending package before the outcome");
                Click(Find(view, "single-player.end"));
                for (int i = 0; i < 2000 && !dialog.Prompt.StartsWith("Another civilization", StringComparison.Ordinal); ++i)
                {
                    if (dialog.IsVisible) Click(dialog.Choices.First().Value);
                    view.Tick();
                }
                Require(dialog.IsVisible && dialog.Prompt.Contains("Épilogue 終\nNative competing-arrival — %STRING0 ^: 1970 Native after %STRING0 | 40,000 |", StringComparison.Ordinal)
                    && dialog.Prompt.Contains("Launched 1970 Native after %STRING0", StringComparison.Ordinal),
                    "actual V08 ending uses native narrative and calendar labels: " + dialog.Prompt);
                var delivery = current.Player.Result(dialog.Model!.Identity.Command.Command)!.Interaction!;
                Require(delivery.Recipient == current.Player.Identity.Participant && delivery.Observer == current.Player.Identity.Observer,
                    "ending stays private to the local participant and observer");
                Require(!Find(view, "single-player.save").IsEnabled && !current.CanCaptureNativeScenarioOwner,
                    "pending outcome remains explicitly unsavable");
                string prompt = dialog.Prompt; byte[] world = NativeWorldCodec.Encode(state.World, state.Process);
                var gameplay = state.GameplayRandom.Capture(); var cosmetic = state.PresentationRandom.Capture();
                for (int i = 0; i < 3; ++i) view.Tick(false);
                Require(dialog.Prompt == prompt && world.SequenceEqual(NativeWorldCodec.Encode(state.World, state.Process))
                    && gameplay == state.GameplayRandom.Capture() && cosmetic == state.PresentationRandom.Capture(),
                    "repainting retains native prose, world and both random streams");
                view.Width = 1000; view.Height = 800;
                view.Measure(new(1000, 800)); view.Arrange(new(0, 0, 1000, 800)); view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
                Require(dialog.Bounds.Width > 0 && dialog.Bounds.Height > 0, "native ending has a visible rendered layout");
                using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, "native-ending-" + profile + ".png"), PngBitmapEncoderOptions.Default); }
                Click(dialog.Choices[0]); view.Tick();
                Require(dialog.Prompt.StartsWith("Power history", StringComparison.Ordinal), "native narrative continues to history");
                Click(dialog.Choices[0]); view.Tick();
                Require(dialog.Prompt == "Keep playing?", "native outcome retains the V08 continuation");
                Click(dialog.Choices[1]);
                for (int i = 0; i < 2000 && !owner.CanSaveNative; ++i)
                {
                    view.Tick(); if (dialog.IsVisible) Click(dialog.Choices.First().Value);
                }
                Require(Find(view, "single-player.save").IsEnabled, "completed outcome restores Save");
                Click(Find(view, "single-player.save"));
                Require(saves == 2 && NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(file)).PendingPlayerCommand is null,
                    "post-ending desktop Save retains settled completion");
                window.Close();
                return (prompt, NativeWorldCodec.Encode(state.World, state.Process), state.GameplayRandom.Capture(), state.PresentationRandom.Capture());
            }
        });
        return checks;
    }
}
