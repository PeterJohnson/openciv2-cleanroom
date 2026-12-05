using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeThroneActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (bool decline in new[] { false, true })
            FoundationSuite.WithNativeThroneReadyOwner((game, runtime) =>
            {
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
                Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                Click(Find(view, "single-player.end"));
                for (int i = 0; i < 1000 && !dialog.Prompt.StartsWith("Throne room", StringComparison.Ordinal); ++i)
                {
                    if (dialog.IsVisible) Click(dialog.Choices.First().Value);
                    view.Tick();
                }
                Require(dialog.IsVisible && dialog.Prompt.Contains("A room for your achievements\nNative honors, literally %STRING0 ^.", StringComparison.Ordinal),
                    "native package supplies actual global-turn throne fragments: " + view.Snapshot());
                var room = game.ReadThrone()!.Room;
                string prompt = dialog.Prompt;
                var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                for (int i = 0; i < 3; ++i) view.Tick(false);
                Require(dialog.Prompt == prompt && game.ReadThrone()!.Room == room, "repainting retains authored text and awarded progress");
                FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
                {
                    var resumedPresentation = new SinglePlayerDesktopPresentation();
                    using var resumedOwner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", resumedPresentation)
                    { FollowOnAttach = saved.PendingPlayerCommand };
                    using var resumedPainter = new MapPainter(atlas, fonts);
                    var resumedView = new SinglePlayerView(resumedOwner, resumedPresentation, resumedPainter, false);
                    var resumedWindow = new Window { Width = 1000, Height = 800, Content = resumedView }; resumedWindow.Show();
                    Dispatcher.UIThread.RunJobs(); resumedView.AttachAutomation(null); resumedView.Activate();
                    var resumedDialog = resumedView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(resumedDialog.IsVisible && resumedDialog.Prompt == prompt, "native owner attachment restores the exact authored prompt");
                    Require(game.ReadThrone()!.Room == restored.Game.ReadThrone()!.Room, "restoration preserves progress before the reply");
                    resumedView.Width = 1000; resumedView.Height = 800;
                    resumedView.Measure(new(1000, 800)); resumedView.Arrange(new(0, 0, 1000, 800));
                    resumedView.UpdateLayout(); Dispatcher.UIThread.RunJobs();
                    Require(resumedDialog.Bounds.Width > 0 && resumedDialog.Bounds.Height > 0, "restored native throne dialog has a rendered layout");
                    dialog.Choices[decline ? -1 : 0].BringIntoView();
                    resumedDialog.Choices[decline ? -1 : 0].BringIntoView(); Dispatcher.UIThread.RunJobs();
                    // A newly attached window can still have an unpainted compositor
                    // frame after layout. Pump presentation while the reply stays pending.
                    for (int i = 0; i < 10; ++i)
                    {
                        resumedView.Tick(false); resumedView.InvalidateVisual(); Dispatcher.UIThread.RunJobs();
                        Thread.Sleep(25);
                    }
                    using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                    { bitmap.Render(resumedView); bitmap.Save(Path.Combine(output, decline ? "native-throne-decline.png" : "native-throne-upgrade.png"), PngBitmapEncoderOptions.Default); }
                    Click(dialog.Choices[decline ? -1 : 0]); Click(resumedDialog.Choices[decline ? -1 : 0]);
                    void Finish(SinglePlayerView panel, InteractionDialogView question, SinglePlayerGame current)
                    {
                        for (int i = 0; i < 1000; ++i)
                        {
                            panel.Tick();
                            if (question.IsVisible) Click(question.Choices.First().Value);
                            if (!question.IsVisible && current.NeedsInput) break;
                        }
                    }
                    Finish(view, dialog, game); Finish(resumedView, resumedDialog, restored.Game);
                    Require(!dialog.IsVisible && !resumedDialog.IsVisible, "both native upgrade dialogs finish through their controls");
                    Require(game.ReadThrone()!.Room.Progress == room.Progress && game.ReadThrone()!.Room.Pieces[0] == room.Pieces[0] + (decline ? 0 : 1),
                        "native decline retains progress; accepted upgrade applies once");
                    Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                        && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                        && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "restored native upgrade matches uninterrupted world and random state");
                    resumedWindow.Close();
                });
                window.Close();
            });
        return checks;
    }
}
