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
using OpenCiv2.ViewModels;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeProductionTextActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeProductionTextOwner((game, runtime, city) =>
        {
            string path = Path.Combine(output, "native-production.oc2owner"); int saves = 0;
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () =>
            { File.WriteAllBytes(path, NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner())); ++saves; return CoreSaveStatus.Success; }, path, presentation);
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show();
            try
            {
                SessionPanel? session = null;
                Dispatcher.UIThread.RunJobs(); view.AttachAutomation((_, current) => { session = current; return null; }); view.Activate();
                var cities = view.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.cities");
                cities.SelectedIndex = 0; Tick(view);
                view.GetLogicalDescendants().OfType<TabItem>().Distinct().Single(t => AutomationProperties.GetAutomationId(t) == "city-management.production-tab").IsSelected = true;
                Dispatcher.UIThread.RunJobs();
                ulong cursor = game.Player.SubmissionCursor; int units = game.Player.OwnUnits().Records.Count;
                int actor = game.Player.Identity.Observer.Value;
                for (int attempt = 0; attempt < 2; ++attempt)
                {
                    if (attempt == 1)
                    {
                        DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player.city.manage")); Tick(view);
                        view.GetLogicalDescendants().OfType<TabItem>().Distinct().Single(t => AutomationProperties.GetAutomationId(t) == "city-management.production-tab").IsSelected = true;
                        Dispatcher.UIThread.RunJobs();
                    }
                    var buy = ButtonIn(view, "city-management.buy");
                    if (!buy.IsEffectivelyEnabled || !buy.IsEffectivelyVisible)
                    {
                        File.WriteAllText(Path.Combine(output, "native-production-unavailable.json"), view.Snapshot());
                        using var debug = new RenderTargetBitmap(new(1100, 850), new(96, 96)); debug.Render(view);
                        debug.Save(Path.Combine(output, "native-production-unavailable.png"), PngBitmapEncoderOptions.Default);
                    }
                    Require(buy.IsEffectivelyEnabled && buy.IsEffectivelyVisible, "city production tab offers Buy: enabled=" + buy.IsEffectivelyEnabled + ", visible=" + buy.IsEffectivelyVisible);
                    buy.BringIntoView(); Dispatcher.UIThread.RunJobs(); Click(buy); Tick(view);
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(dialog.IsVisible && dialog.Prompt == "production.purchase café %STRING0 ^ | name=Native Guard | price=105 | treasury=1000", "purchase shows the selected native quote");
                    Require(dialog.Model!.Spec.Options!.Single(o => o.Value == 1).Label == "production.buy café %STRING0 ^", "native purchase label retains response one");
                    Require(!DesktopMenuInput.Require(view, "single-player.save").IsEnabled && !game.CanCaptureNativeScenarioOwner, "pending purchase remains explicitly unsaveable");
                    var state = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                    for (int i = 0; i < 3; ++i) view.Tick(false);
                    Require(state.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(), "quote repaint cannot repeat calculations or charge gold");
                    if (attempt == 1)
                    {
                        using var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)); bitmap.Render(view);
                        bitmap.Save(Path.Combine(output, "native-production-purchase.png"), PngBitmapEncoderOptions.Default);
                    }
                    Click(dialog.Choices[attempt]); Tick(view);
                    Require(runtime.World.Civilizations[actor].Gold == (attempt == 0 ? 1000 : 895), "cancel keeps gold; accepted purchase charges once");
                    Require(runtime.World.Entities.Cities.At(city.Slot).ShieldBox == (attempt == 0 ? 10 : 40), "accepted purchase fills shields without completing the item");
                }
                Require(game.Player.OwnUnits().Records.Count == units, "buying shields does not prematurely create a unit");
                Require(game.Player.SubmissionCursor == cursor + 3, "two purchases and one explicit city preparation submit once each");
                Require(session!.View.Command!.Committed.Count(e => e.Name == "city.production_bought") == 1, "accepted transaction publishes one purchase effect");
                Require(DesktopMenuInput.Require(view, "single-player.save").IsEnabled, "settled purchase enables Save");
                DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player.save")); Require(saves == 1, "desktop Save writes the purchased state");
                FoundationSuite.WithRestoredNativeOwnerState(NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(path)), (restored, target) =>
                {
                    var nextPresentation = new SinglePlayerDesktopPresentation();
                    using var nextOwner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", nextPresentation);
                    using var nextPainter = new MapPainter(atlas, fonts);
                    var nextView = new SinglePlayerView(nextOwner, nextPresentation, nextPainter, false);
                    var nextWindow = new Window { Width = 1100, Height = 850, Content = nextView }; nextWindow.Show();
                    try
                    {
                        Dispatcher.UIThread.RunJobs(); nextView.Activate();
                        Require(target.World.Civilizations[actor].Gold == 895 && target.World.Entities.Cities.At(city.Slot).ShieldBox == 40, "fresh desktop owner preserves one purchase");
                        Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "fresh desktop owner preserves the full world and both random streams");
                        var notices = game.Player.ObserveNotices()!; var restoredNotices = restored.Game.Player.ObserveNotices()!;
                        Require(notices.Items.SequenceEqual(restoredNotices.Items) && notices.Omitted == restoredNotices.Omitted, "restoration publishes no duplicate notices");
                        var nextCities = nextView.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.cities");
                        nextCities.SelectedIndex = 0; Tick(nextView);
                        nextView.GetLogicalDescendants().OfType<TabItem>().Distinct().Single(t => AutomationProperties.GetAutomationId(t) == "city-management.production-tab").IsSelected = true;
                        nextView.UpdateLayout(); Dispatcher.UIThread.RunJobs();
                        Require(nextView.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Native Guard · 40/40 shields", StringComparison.Ordinal) == true), "restored city production visibly shows the purchased shields");
                        Require(target.World.Civilizations[actor].Gold == 895 && restored.Game.Player.OwnUnits().Records.Count == units, "opening the restored city repeats no charge or premature completion");
                        using var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)); bitmap.Render(nextView);
                        bitmap.Save(Path.Combine(output, "native-production-restored.png"), PngBitmapEncoderOptions.Default);
                    }
                    finally { nextWindow.Close(); }
                });
            }
            finally { window.Close(); }
        });
        return checks;
        static Button ButtonIn(Control root, string id) => root.GetLogicalDescendants().OfType<Button>().Distinct().Single(b => AutomationProperties.GetAutomationId(b) == id);
        static void Tick(SinglePlayerView view) { for (int i = 0; i < 100; ++i) view.Tick(false); Dispatcher.UIThread.RunJobs(); }
    }
}
