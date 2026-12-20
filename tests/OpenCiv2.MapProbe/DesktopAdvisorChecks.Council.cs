using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.App.Map;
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
        FoundationSuite.WithInvitedCouncil(true, 0, (game, _) => FoundationSuite.RestoreInvitedCouncil(game, true, (restored, _, pending) =>
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(restored, () => CoreSaveStatus.Success, "unused", presentation) { FollowOnAttach = pending };
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 800, Height = 600, Content = view };
            window.Show(); Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            for (int i = 0; i < 100 && !dialog.IsVisible; i++) view.Tick(false);
            Require(dialog.Prompt.Contains("Consult your advisors?") && dialog.Council is null, "invitation precedes council");
            Click(dialog.Choices[0]);
            for (int i = 0; i < 100 && dialog.Council is null; i++) view.Tick(false);
            Require(dialog.Council is not null && dialog.Choices.Count == 6, "invited audience opens the retained council");
            view.Tick(false);
            Require(!Find(view, "single-player.advisors").IsEnabled, "an invited council stays with its turn until dismissed");
            Click(dialog.Choices[5]);
            for (int i = 0; i < 100 && dialog.Council is not null; i++) view.Tick(false);
            Require(dialog.Council is null, "dismissed meeting releases invited portraits");
            window.Close();
        }));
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
            var bench = dialog.GetLogicalDescendants().OfType<CouncilBench>().Single();
            if (!native)
            {
                foreach (int advisor in new[] { 1, 2, 3, 4, 0 })
                {
                    Click(Find(view, "council.summary." + advisor));
                    Require(bench.Caption.Length > 0 && game.Player.SubmissionCursor == cursor + 1 && dialog.IsVisible, "stock preview stays on the retained report");
                }
            }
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
            var pendingCommand = native ? game.CaptureNativeScenarioOwner().PendingPlayerCommand : game.CaptureNativeOwner().PendingPlayerCommand;
            FoundationSuite.RestoreCouncilOwner(game, !native, new([]), (restored, target, _) =>
            {
                var restoredPresentation = new SinglePlayerDesktopPresentation();
                // DesktopSinglePlayerPersistence attaches this saved command to the new panel.
                using var restoredOwner = new SinglePlayerDesktopGame(restored, () => CoreSaveStatus.Success, "unused", restoredPresentation)
                { FollowOnAttach = pendingCommand };
                var restoredView = new SinglePlayerView(restoredOwner, restoredPresentation, painter, false);
                var restoredWindow = new Window { Width = 1100, Height = 850, Content = restoredView };
                restoredWindow.Show(); Dispatcher.UIThread.RunJobs(); restoredView.AttachAutomation(null); restoredView.Activate();
                var restoredDialog = restoredView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                for (int i = 0; i < 100 && !restoredDialog.IsVisible; ++i) restoredView.Tick(false);
                Require(restoredDialog.IsVisible && restoredDialog.Prompt == dialog.Prompt, "cold restore presents the same pending council");
                Require(restored.Player.SubmissionCursor == game.Player.SubmissionCursor, "restoring the view submits no new council");
                if (native)
                {
                    Click(restoredDialog.Choices[1]); restoredView.Tick(false);
                    Require(restoredDialog.Prompt.Contains("Science", StringComparison.Ordinal), "restored council category replies work");
                }
                Click(restoredDialog.Choices[native ? 5 : 0]); restoredView.Tick(false);
                Require(!restoredDialog.IsVisible, "restored council closes normally");
                Require(state.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)), "restored council retains prepared gameplay effects");
                Require(gameplay == target.GameplayRandom.Capture() && random == target.PresentationRandom.Capture(), "restored council view consumes no extra randomness");
                restoredWindow.Close();
            });
            Click(dialog.Choices[native ? 5 : 0]); view.Tick(false);
            Require(!dialog.IsVisible, "council closes through its normal reply");
            Require(game.Player.SubmissionCursor == cursor + 1, "category replies do not submit competing commands");
            if (!native)
            {
                Click(Find(view, "single-player." + LocalGameplaySession.Council));
                for (int i = 0; i < 100 && !dialog.IsVisible; ++i) view.Tick(false);
                Require(dialog.Council is not null && dialog.Choices.Count == 1, "stock report has a single Continue choice");
                Click(Find(view, "single-player.advisors"));
                var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
                for (int i = 0; i < 100 && report.Report is null; ++i) view.Tick(false);
                Require(!dialog.IsVisible && report.Report?.Kind == AdvisorKind.CityStatus, "stock council switches to City Status");
            }
            if (native)
            {
                runtime.World.Globals.GameOptions.CheatMode = true;
                runtime.World.Globals.Status.Cheated = true;
                var map = view.GetLogicalDescendants().OfType<MapControl>().Single();
                map.Focus();
                map.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.T, KeyModifiers = KeyModifiers.Control | KeyModifiers.Shift });
                map.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.T });
                for (int i = 0; i < 100 && !dialog.IsVisible; i++) view.Tick(false);
                Dispatcher.UIThread.RunJobs();
                Require(dialog.Council is not null, "eligible preview shortcut opens the council");
                var preview = dialog.Council!;
                ComboBox field(string id) => preview.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "council.preview." + id);
                var actual = preview.Caption;
                var saved = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                var draws = runtime.PresentationRandom.Capture();
                field("era").SelectedIndex = 2;
                field("speaker").SelectedIndex = 4;
                field("4").SelectedIndex = 5;
                Require(field("4").ItemCount == 6 && field("0").ItemCount == 7, "opinion limits");
                Click(Find(view, "council.preview.show")); view.Tick(false);
                Require(preview.PreviewContent is not null && preview.Caption != actual, "local opinion override presents another chapter");
                Dispatcher.UIThread.RunJobs();
                using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, "council-preview.png"), PngBitmapEncoderOptions.Default); }
                field("speaker").SelectedIndex = 5;
                Click(Find(view, "council.preview.show")); view.Tick(false);
                Require(preview.PreviewContent?.Chapters.Count == 1, "anarchy preview");
                Click(Find(view, "council.preview.reset")); view.Tick(false);
                Require(preview.PreviewContent is null && preview.Caption == actual && draws == runtime.PresentationRandom.Capture() &&
                    saved.SequenceEqual(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner())), "preview leaves pending save and random streams intact");
                Click(dialog.Choices[5]); view.Tick(false);
                Click(Find(view, "single-player." + LocalGameplaySession.Council)); view.Tick(false);
                Require(dialog.Council is not null && !dialog.Council.GetLogicalDescendants().OfType<ComboBox>().Any(), "preview intent does not carry over");
                Click(dialog.Choices[5]); view.Tick(false);
            }
            window.Close();
        }
    }
}
