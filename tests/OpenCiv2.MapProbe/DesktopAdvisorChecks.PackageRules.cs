using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int PackageRuleActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativePackageRuleOwner((game, runtime) =>
        {
            NativeScenarioOwnerState? saved = null;
            Run(game, "live");
            FoundationSuite.WithRestoredNativeOwnerState(saved!, (restored, _) => Run(restored.Game, "restored"));
            void Run(SinglePlayerGame current, string profile)
            {
                string file = Path.Combine(output, "package-rules-" + profile + ".oc2owner");
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(current, () =>
                {
                    File.WriteAllBytes(file, NativeScenarioOwnerStateCodec.Encode(current.CaptureNativeScenarioOwner()));
                    return CoreSaveStatus.Success;
                }, file, presentation);
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
                Dispatcher.UIThread.RunJobs(); view.Activate();
                var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
                Click(Find(view, "single-player.advisors")); Complete();
                ((ComboBox)report.Controls["category"]).SelectedIndex = (int)AdvisorKind.Military; Complete();
                Require(report.Report is MilitaryReport military && military.Units.Any(u => u.Name == "Package settlers" && u.Movement == 2),
                    "desktop military report uses installed package names and normalized movement");
                Require(report.VisibleRows.Any(row => row.Name == "Package settlers"), "package rule name is visible in actual advisor rows");
                Click((Button)report.Controls["close"]);
                Require(Find(view, "single-player.save").IsEnabled, "settled package-rule owner permits desktop Save");
                Click(Find(view, "single-player.save"));
                var decoded = NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(file));
                Require(decoded.ReadContent().Load().Scenarios.Single().RuleSource == ScenarioRuleSource.Package,
                    "desktop Save archives the explicit package rule source");
                if (profile == "live") saved = decoded;
                Click(Find(view, "single-player.advisors")); Complete();
                ((ComboBox)report.Controls["category"]).SelectedIndex = (int)AdvisorKind.Military; Complete();
                view.Width = 1000; view.Height = 800; view.Measure(new(1000, 800)); view.Arrange(new(0, 0, 1000, 800));
                view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
                // Let the newly attached window paint its first compositor frame.
                for (int i = 0; i < 10; ++i)
                { view.Tick(false); view.InvalidateVisual(); Dispatcher.UIThread.RunJobs(); Thread.Sleep(25); }
                using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, "package-rules-" + profile + ".png"), PngBitmapEncoderOptions.Default); }
                window.Close();
                void Complete()
                {
                    for (int i = 0; i < 1000 && current.Busy; ++i) { view.Tick(false); Dispatcher.UIThread.RunJobs(); }
                    Require(report.Report is not null, "package-rule advisor preparation completes");
                }
            }
        });
        return checks;
    }
}
