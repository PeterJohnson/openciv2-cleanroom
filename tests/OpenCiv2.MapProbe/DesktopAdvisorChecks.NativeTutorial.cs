using Avalonia.Controls;
using Avalonia.LogicalTree;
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
    private static int NativeTutorialActions(AssetAtlas atlas, PinnedFonts fonts)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeTutorialOwner((game, runtime, command) =>
        {
            var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
            FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
            {
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", presentation)
                { FollowOnAttach = saved.PendingPlayerCommand };
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(dialog.IsVisible && dialog.Prompt == "Guide: first-help\nAuthored café %STRING0 ^",
                        "restored desktop tutorial displays authored literal text");
                    var random = target.GameplayRandom.Capture();
                    for (int i = 0; i < 3; ++i) view.Tick(false);
                    Require(dialog.IsVisible && random == target.GameplayRandom.Capture(), "repaint does not advance tutorial gameplay");
                    Click(dialog.Choices[0]);
                    for (int i = 0; i < 2000 && (!restored.Game.NeedsInput || dialog.IsVisible); ++i)
                    {
                        view.Tick();
                        if (dialog.IsVisible) Click(dialog.Choices.First().Value);
                    }
                    Require(restored.Game.NeedsInput && !dialog.IsVisible,
                        "desktop Continue completes the restored tutorial command");
                }
                finally { window.Close(); }
            });
        });
        return checks;
    }
}
