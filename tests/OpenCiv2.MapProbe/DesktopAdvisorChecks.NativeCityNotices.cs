using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeCityNoticeActions(AssetAtlas atlas, PinnedFonts fonts)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeCityNoticeOwner((game, runtime) =>
        {
            // Restore before production to exercise the archived catalog binding.
            var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
            FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
            {
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", presentation);
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Click(Find(view, "single-player.end"));
                    for (int i = 0; i < 2000; ++i)
                    {
                        if (dialog.IsVisible)
                        {
                            var spec = dialog.Model!.Spec;
                            int choice = spec.Options?.FirstOrDefault(o => o.Label == "Close council")?.Value ?? spec.DefaultChoice ?? spec.Choices[0];
                            Click(dialog.Choices[choice]);
                        }
                        view.Tick();
                        if (target.World.Globals.Turn > runtime.World.Globals.Turn && restored.Game.NeedsInput && !dialog.IsVisible) break;
                    }
                    Require(restored.Game.NeedsInput && target.World.Globals.Turn == runtime.World.Globals.Turn + 1,
                        "desktop End turn completes a restored native city pass: " + view.Snapshot());
                    Require(BuildingQueries.HasBuilding(target.World, new(0), BuildingIds.Temple), "native city pass builds the Temple");
                    string expected = "City authored improvement-built café %STRING0 ^ | city="
                        + target.World.Entities.Cities.Storage[0].Name + " | item=Garden Hall";
                    Require(restored.Game.Player.ObserveNotices()!.Items.Count(n => n.Text == expected) == 1,
                        "native production publishes its authored notice exactly once");
                    Require(view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(expected, StringComparison.Ordinal) == true),
                        "desktop Messages panel displays the native production text");
                    var world = NativeWorldCodec.Encode(target.World, target.Process);
                    var random = target.GameplayRandom.Capture(); var cosmetic = target.PresentationRandom.Capture();
                    int count = restored.Game.Player.ObserveNotices()!.Items.Count;
                    for (int i = 0; i < 3; ++i) { view.Tick(false); view.InvalidateVisual(); Dispatcher.UIThread.RunJobs(); }
                    Require(world.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                        && random == target.GameplayRandom.Capture() && cosmetic == target.PresentationRandom.Capture(),
                        "notice repaint preserves world and random streams");
                    Require(count == restored.Game.Player.ObserveNotices()!.Items.Count, "notice repaint publishes nothing twice");
                }
                finally { window.Close(); }
            });
        });
        return checks;
    }
}
