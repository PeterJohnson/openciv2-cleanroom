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
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int CouncilActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        FoundationSuite.WithOrdinaryOwner((game, runtime) => Check(game, runtime, false));
        FoundationSuite.WithNativeCouncilOwner((game, runtime) => Check(game, runtime, true));
        return checks;

        void Check(SinglePlayerGame game, SessionRuntime runtime, bool native)
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            runtime.World.Civilizations[game.Player.Identity.Observer.Value].Government = Government.Monarchy;
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            ulong cursor = game.Player.SubmissionCursor;
            Click(Find(view, "single-player." + LocalGameplaySession.Council));
            for (int i = 0; i < 100 && !dialog.IsVisible; ++i) view.Tick(false);
            Require(dialog.IsVisible && dialog.Prompt.StartsWith("High Council", StringComparison.Ordinal), "council button opens its admitted private interaction");
            Require(game.Player.SubmissionCursor == cursor + 1, "one opening submits one council command");
            Require(dialog.Prompt.Contains(native ? "Literal ^ %STRING0 世界" : "Treasury:", StringComparison.Ordinal), "selected native content or stock summary is displayed");
            var state = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var gameplay = runtime.GameplayRandom.Capture(); var random = runtime.PresentationRandom.Capture();
            if (native)
            {
                var staleClose = dialog.Choices[5];
                foreach (int advisor in new[] { 1, 2, 3, 4, 0 })
                {
                    Click(dialog.Choices[advisor]); view.Tick(false);
                    Require(dialog.IsVisible && dialog.Choices.Count == 6, "all five council categories remain available");
                }
                Click(staleClose); view.Tick(false);
                Require(dialog.IsVisible, "stale council reply cannot close the current interaction");
            }
            for (int i = 0; i < 5; ++i) { view.Tick(false); view.InvalidateVisual(); Dispatcher.UIThread.RunJobs(); }
            Require(state.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "navigation and painting do not recalculate advice");
            Require(gameplay == runtime.GameplayRandom.Capture() && random == runtime.PresentationRandom.Capture(), "navigation and painting retain random states");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, native ? "native-council.png" : "stock-council.png"), PngBitmapEncoderOptions.Default); }
            Click(dialog.Choices[native ? 5 : 0]); view.Tick(false);
            Require(!dialog.IsVisible, "council closes through its normal reply");
            Require(game.Player.SubmissionCursor == cursor + 1, "category replies do not submit competing commands");
            window.Close();
        }
    }
}
