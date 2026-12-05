using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    internal static void RunEndings(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        int checks = AuthoredEndingActions(atlas, fonts, output) + NativeEndingActions(atlas, fonts, output) + EndingMovieActions(atlas, fonts, output) + EndingFallbackActions(atlas, fonts, output);
        File.WriteAllText(Path.Combine(output, "endings.json"), JsonSerializer.Serialize(new { passed = true, checks }));
        File.WriteAllText(Path.Combine(output, "endings.identity.json"), ApplicationIdentity.Read(typeof(DesktopAdvisorChecks).Assembly, typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        Console.WriteLine("Desktop ending checks passed: " + checks);
    }
    private static int AuthoredEndingActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        string root = Path.Combine(Path.GetTempPath(), "oc2-ending-text-" + Guid.NewGuid().ToString("N"));
        string home = Path.Combine(root, "home"), scenario = Path.Combine(root, "scenario"), saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(home); Directory.CreateDirectory(scenario); Directory.CreateDirectory(saves);
        try
        {
            File.WriteAllText(Path.Combine(scenario, "GAME.FRE"), "@CENTAURI_BEATEN0\nSelected narrative: launched %STRING0, population %STRING1.\n@END\n", Encoding.Latin1);
            File.WriteAllText(Path.Combine(home, "GAME.FRE"), "@CENTAURI_BEATEN4\nHome conclusion: arrival %STRING3, ruler %STRING4.\n@END\n", Encoding.Latin1);
            var resources = ClassicGameplayResources.Capture(new(root), new(root, scenario, home, "FRE"), "GAME", new(), scenario, home);
            Directory.Delete(home, true); Directory.Delete(scenario, true);
            FoundationSuite.WithEndingReadyOwner((game, _) =>
            {
                byte[] image = DesktopSinglePlayerSaveCodec.Encode(new(game.CaptureNativeOwner(), new SinglePlayerDesktopPresentation().Capture(), resources, false, new([])));
                Check(image);
                Check(image); // A fresh owner repeats the result from captured sources only.
            });
        }
        finally { Directory.Delete(root, true); }
        return checks;

        void Check(byte[] image)
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = DesktopSinglePlayerPersistence.Load(image, saves, presentation, null, null, default, null, null)!;
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
            Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Click(Find(view, "single-player.end"));
            for (int i = 0; i < 1000 && !dialog.Prompt.StartsWith("Another civilization", StringComparison.Ordinal); ++i)
            {
                if (dialog.IsVisible) Click(dialog.Choices.TryGetValue(1, out var proceed) ? proceed : dialog.Choices.First().Value);
                view.Tick();
            }
            Require(dialog.IsVisible && dialog.Prompt.Contains("Launched 1970 CE", StringComparison.Ordinal)
                && dialog.Prompt.Contains("Selected narrative: launched 1970 CE, population 40,000.", StringComparison.Ordinal)
                && dialog.Prompt.Contains("Home conclusion: arrival 2001 CE, ruler ", StringComparison.Ordinal),
                "actual restored V08 outcome reads authored scenario/home captions: " + dialog.Prompt);
            string prompt = dialog.Prompt;
            for (int i = 0; i < 3; ++i) view.Tick(false);
            Require(dialog.Prompt == prompt, "repainting retains the prepared narrative");
            Require(!owner.CanSaveNative, "unsupported pending outcome stays explicitly unsavable");
            view.Measure(new(1000, 800)); view.Arrange(new(0, 0, 1000, 800)); view.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Require(dialog.Bounds.Width > 0 && dialog.Bounds.Height > 0, "authored ending has a visible rendered layout");
            using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "authored-ending.png"), PngBitmapEncoderOptions.Default); }
            Click(dialog.Choices[0]); view.Tick();
            Require(dialog.IsVisible && dialog.Prompt.StartsWith("Power history", StringComparison.Ordinal), "authored ending continues to V08 history");
            Click(dialog.Choices[0]); view.Tick();
            Require(dialog.Prompt == "Keep playing?", "the existing scored-outcome tail follows history");
            Click(dialog.Choices[1]);
            for (int i = 0; i < 1000 && !owner.CanSaveNative; ++i)
            {
                view.Tick();
                if (dialog.IsVisible) Click(dialog.Choices.First().Value);
            }
            Require(owner.CanSaveNative && owner.SaveNative() == CoreSaveStatus.Success, "Keep playing completes the real outcome and permits a settled desktop save");
            window.Close();
        }
    }
}
