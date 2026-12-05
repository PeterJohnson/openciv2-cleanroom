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
    private static int NativeCityContentActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeCityContentOwner((game, runtime) =>
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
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
            Require(dialog.IsVisible && dialog.TextEditor.Text == "Native Home", "private naming prompt uses the native suggested name");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "native-city-name-prompt.png"), PngBitmapEncoderOptions.Default); }
            Click(dialog.Choices[0]);
            for (int i = 0; i < 100; ++i) view.Tick(false);
            Require(game.Player.SubmissionCursor == cursor + 1, "founding button issues one command");
            Require(game.Player.OwnCities().Records.Single().Name == "Native Home", "founding uses the selected native city-name catalog");
            var cities = view.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.cities");
            cities.SelectedIndex = 0;
            for (int i = 0; i < 100; ++i) view.Tick(false);
            Dispatcher.UIThread.RunJobs();
            File.WriteAllText(Path.Combine(output, "native-city-founding.view.json"), view.Snapshot());
            Require(view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Native Home", StringComparison.Ordinal) == true), "desktop shows the native city name");
            var state = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            for (int i = 0; i < 3; ++i) view.Tick(false);
            Require(state.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture(), "painting does not consume another name or random choice");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "native-city-founding.png"), PngBitmapEncoderOptions.Default); }
            window.Close();
        });
        return checks;
    }
}
