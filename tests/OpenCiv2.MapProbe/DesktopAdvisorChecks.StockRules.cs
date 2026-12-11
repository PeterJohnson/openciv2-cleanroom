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
    private static int StockRulesActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        FoundationSuite.WithStockNativeGeneratedOwner((game, runtime) =>
        {
            string path = Path.Combine(output, "stock-rules.oc2owner"); int saves = 0;
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => { File.WriteAllBytes(path, NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner())); ++saves; return CoreSaveStatus.Success; }, path, presentation);
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
            var units = view.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.units");
            units.SelectedIndex = game.Player.OwnUnits().Records.ToList().FindIndex(u => u.Type.Value == 0);
            for (int i = 0; i < 10; ++i) view.Tick(false);
            var button = Find(view, "single-player." + SinglePlayerSession.Found);
            Require(button.IsEnabled, "native scenario settler offers founding");
            button.BringIntoView(); Dispatcher.UIThread.RunJobs();
            ulong cursor = game.Player.SubmissionCursor; Click(button);
            for (int i = 0; i < 100; ++i) view.Tick(false);
            view.Tick(false); Dispatcher.UIThread.RunJobs();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Require(dialog.IsVisible && dialog.TextEditor.Text == "Rome", "private naming prompt uses the stock Roman name");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "stock-rules-name-prompt.png"), PngBitmapEncoderOptions.Default); }
            Require(dialog.Prompt == "Name the new city", "naming prompt uses native text");
            Require(dialog.Model!.Spec.Options!.Single().Label == "Found city", "naming button uses native text with reply zero");
            Require(!game.CanCaptureNativeScenarioOwner, "pending naming remains outside admitted checkpoint support");
            Require(!Find(view, "single-player.save").IsEnabled, "Save rejects unsupported pending founding");
            Click(dialog.Choices[0]);
            for (int i = 0; i < 100; ++i) view.Tick(false);
            Require(game.Player.SubmissionCursor == cursor + 1, "founding button issues one command");
            Require(game.Player.OwnCities().Records.Single().Name == "Rome", "founding uses the selected stock city-name catalog");
            Require(runtime.Process.Rules.Leaders[0].CityNameIndex == 1, "founding advances the stock name cursor once");
            var cities = view.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.cities");
            cities.SelectedIndex = 0;
            for (int i = 0; i < 100; ++i) view.Tick(false);
            Dispatcher.UIThread.RunJobs();
            File.WriteAllText(Path.Combine(output, "stock-rules-founding.view.json"), view.Snapshot());
            Require(view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Rome", StringComparison.Ordinal) == true), "desktop shows the native city name");
            var state = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            for (int i = 0; i < 3; ++i) view.Tick(false);
            Require(state.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture(), "painting does not consume another name or random choice");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "stock-rules-founding.png"), PngBitmapEncoderOptions.Default); }
            Require(game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("Founded Rome in year ", StringComparison.Ordinal)) == 1, "founding publishes one native notice");
            Require(dialog.IsVisible && dialog.Prompt == "City: Rome", "founding retains its required city report");
            Click(dialog.Choices[0]);
            for (int i = 0; i < 100; ++i) view.Tick(false);
            Dispatcher.UIThread.RunJobs();
            Require(Find(view, "single-player.save").IsEnabled, "settled founding enables Save");
            Click(Find(view, "single-player.save")); Require(saves == 1, "desktop Save writes the settled native owner");
            var saved = NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(path));
            FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
            {
                var nextPresentation = new SinglePlayerDesktopPresentation();
                using var nextOwner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", nextPresentation);
                using var nextPainter = new MapPainter(atlas, fonts);
                var nextView = new SinglePlayerView(nextOwner, nextPresentation, nextPainter, false);
                var nextWindow = new Window { Width = 1100, Height = 850, Content = nextView }; nextWindow.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs(); nextView.Activate();
                    var nextCities = nextView.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.cities");
                    nextCities.SelectedIndex = 0;
                    for (int i = 0; i < 100; ++i) nextView.Tick(false);
                    Dispatcher.UIThread.RunJobs();
                    Require(restored.Game.Player.OwnCities().Records.Single().Name == "Rome", "fresh desktop owner preserves the stock city name");
                    Require(target.Process.Rules.Leaders[0].CityNameIndex == 1 && target.Process.Rules.Definitions.Units[0].Movement == 3, "restored names and movement are not applied twice");
                    var originalNotices = game.Player.ObserveNotices()!; var restoredNotices = restored.Game.Player.ObserveNotices()!;
                    Require(originalNotices.Items.SequenceEqual(restoredNotices.Items) && originalNotices.Omitted == restoredNotices.Omitted, "fresh owner retains notices without duplicate founding");
                    Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                        && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "fresh desktop owner preserves the full world and both random streams");
                    using var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)); bitmap.Render(nextView);
                    bitmap.Save(Path.Combine(output, "stock-rules-restored.png"), PngBitmapEncoderOptions.Default);
                }
                finally { nextWindow.Close(); }
            });
            window.Close();
        });
        return checks;
    }
}
