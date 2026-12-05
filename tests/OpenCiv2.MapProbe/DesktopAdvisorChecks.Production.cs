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
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int ProductionAdviceActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeAdviceOwner((game, runtime) =>
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            view.Activate();
            var cities = view.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.cities");
            cities.SelectedIndex = 0; view.Tick(false);
            Click(Find(view, "city-management.close")); view.Tick(false);
            var button = Find(view, "single-player." + SinglePlayerSession.ProductionAdvice);
            Require(button.IsEnabled, "production advice is available for the selected own city");
            button.BringIntoView(); Dispatcher.UIThread.RunJobs();
            ulong cursor = game.Player.SubmissionCursor;
            Click(button);
            for (int i = 0; i < 100; ++i) view.Tick(false);
            Require(game.Player.SubmissionCursor == cursor + 1, "advice button submits exactly one command");
            var notice = game.Player.ObserveNotices()!.Items.First(n => n.Text.StartsWith("Military counsel", StringComparison.Ordinal) || n.Text.StartsWith("Domestic counsel", StringComparison.Ordinal));
            Require(view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(notice.Text, StringComparison.Ordinal) == true), "Messages panel displays authored advice");
            var messages = view.GetLogicalDescendants().OfType<TextBlock>().Single(t => t.Text?.Contains(notice.Text, StringComparison.Ordinal) == true);
            messages.BringIntoView(); Dispatcher.UIThread.RunJobs();
            var state = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            int count = game.Player.ObserveNotices()!.Items.Count;
            for (int i = 0; i < 3; ++i) { view.Tick(false); view.InvalidateVisual(); Dispatcher.UIThread.RunJobs(); }
            Require(state.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                && cosmetic == runtime.PresentationRandom.Capture(), "repainting advice preserves world and both random streams");
            Require(count == game.Player.ObserveNotices()!.Items.Count && game.Player.SubmissionCursor == cursor + 1, "repainting advice publishes no duplicate notices or commands");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "native-production-advice.png"), PngBitmapEncoderOptions.Default); }
            window.Close();
        });
        return checks;
    }
}
