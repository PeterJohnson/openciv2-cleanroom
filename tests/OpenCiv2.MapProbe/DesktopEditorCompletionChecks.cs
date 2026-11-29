using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S03 §3 / V03 §§5–6,9: normal completion through actual desktop controls and native attachment.
    private static void CompletionDecisions(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        int[] navigation = [100, 200, 1002, 1, 0, 2, 0, 1001, 0, 1, 0];
        foreach (bool ordinary in new[] { false, true })
            foreach (bool initial in new[] { false, true })
                foreach (int boundary in new[] { 0, 3, 10 })
                    FoundationSuite.WithCompletionOwner(ordinary, initial, (game, runtime, selected) =>
                    {
                        var presentation = new SinglePlayerDesktopPresentation();
                        using var painter = new MapPainter(atlas, fonts);
                        using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file save"), "", presentation);
                        var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                        var window = new Window { Width = 1000, Height = 750, Content = view };
                        window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); Layout(view);
                        var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                        var random = runtime.GameplayRandom.Capture(); var presentationRandom = runtime.PresentationRandom.Capture();
                        Click(view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.editor"));
                        var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                        ((ComboBox)editor.Controls["scope"]).SelectedIndex = 2;
                        ((ComboBox)editor.Controls["technology.civilization"]).SelectedIndex =
                            game.Editor.InspectCivilizations()!.Civilizations.ToList().FindIndex(c => c.Slot == selected);
                        var panel = editor.GetLogicalDescendants().OfType<TechnologyEditorPanel>().Single();
                        var complete = (Button)editor.Controls["technology.complete-research"];
                        Require(complete.IsEffectivelyEnabled && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                            && random == runtime.GameplayRandom.Capture() && presentationRandom == runtime.PresentationRandom.Capture(),
                            "opening completion controls is pure, including with no current research");
                        if (boundary == 0)
                        {
                            window.Width = 840; window.Height = 640; Dispatcher.UIThread.RunJobs();
                            view.Measure(new(840, 640)); view.Arrange(new(0, 0, 840, 640));
                            complete.BringIntoView(); Dispatcher.UIThread.RunJobs();
                            var location = complete.TranslatePoint(default, view)!.Value;
                            Require(location.X >= 0 && location.Y >= 0 && location.X + complete.Bounds.Width <= 840
                                && location.Y + complete.Bounds.Height <= 640, "completion button remains accessible in the small editor");
                            using (var bitmap = new RenderTargetBitmap(new(840, 640), new(96, 96)))
                            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "completion-draft-small.png"), PngBitmapEncoderOptions.Default); }
                            window.Width = 1000; window.Height = 750; Dispatcher.UIThread.RunJobs(); Layout(view);
                            ulong revision = panel.Inspection!.Revision;
                            game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, revision, selected, 123));
                            var stale = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                            Click(complete);
                            Require(game.Editor.Status.Available && panel.Inspection.Revision == revision
                                && stale.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                                && random == runtime.GameplayRandom.Capture()
                                && ((TextBlock)editor.Controls["technology.feedback"]).Text!.Contains("Reload", StringComparison.Ordinal),
                                "stale completion draft rejects without applying a grant or refreshing its revision");
                            Click((Button)editor.Controls["technology.reload"]);
                        }
                        Click(complete); view.Tick(); Layout(view);
                        var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(dialog.IsVisible && !dialog.Choices.ContainsKey(-1) && !dialog.Cancel.IsVisible
                            && !panel.IsEffectivelyEnabled && !editor.Controls["scope"].IsEffectivelyEnabled,
                            "completion uses the ordinary noncancellable research chooser and blocks duplicate edits");
                        Require(runtime.World.Civilizations[selected.Value].Advances.Contains(54) == !initial
                            && runtime.World.Civilizations[selected.Value].ResearchProgress == (initial ? 123 : 0),
                            "initial selection precedes the grant while next selection retains completed knowledge and cleared beakers");
                        foreach (int answer in navigation.Take(boundary)) Answer(view, dialog, answer);
                        var decision = dialog.Model!.Identity; string prompt = dialog.Prompt;
                        if (boundary == 3) Require(prompt == "Which subject would you like help with?", "completion enters the retained goal Help page");
                        if (boundary == 10 && !initial) Require(prompt.StartsWith("Begin a revolution", StringComparison.Ordinal),
                            "completion offers government for the completed advance after next research selection");
                        string name = $"completion-{(ordinary ? "ordinary" : "scenario")}-{(initial ? "initial" : "next")}-{boundary}.png";
                        Snapshot(view, name);
                        if (ordinary)
                        {
                            var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
                            FoundationSuite.WithRestoredOrdinaryOwner(saved, (restored, target) => Continue(restored.Game, target, saved.PendingPlayerCommand!.Value));
                        }
                        else
                        {
                            var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                            FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) => Continue(restored.Game, target, saved.PendingPlayerCommand!.Value));
                        }
                        window.Close();

                        void Continue(SinglePlayerGame restored, SessionRuntime target, CommandId command)
                        {
                            var restoredPresentation = new SinglePlayerDesktopPresentation();
                            using var restoredPainter = new MapPainter(atlas, fonts);
                            using var restoredOwner = new SinglePlayerDesktopGame(restored, () => throw new InvalidOperationException("No file save"), "", restoredPresentation)
                            { FollowOnAttach = command };
                            var restoredView = new SinglePlayerView(restoredOwner, restoredPresentation, restoredPainter, false) { Background = Brushes.White };
                            var restoredWindow = new Window { Width = 1000, Height = 750, Content = restoredView };
                            var savedWorld = NativeWorldCodec.Encode(target.World, target.Process);
                            var savedRandom = target.GameplayRandom.Capture(); var savedPresentation = target.PresentationRandom.Capture();
                            restoredView.AttachAutomation(null);
                            restoredWindow.Show(); Dispatcher.UIThread.RunJobs(); restoredView.Activate(); Layout(restoredView);
                            var restoredDialog = restoredView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                            Require(restoredDialog.IsVisible && restoredDialog.Prompt == prompt && restoredDialog.Model!.Identity == decision
                                && savedWorld.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                                && savedRandom == target.GameplayRandom.Capture() && savedPresentation == target.PresentationRandom.Capture(),
                                "native desktop attachment preserves the completion decision and both RNG streams without repeating effects");
                            if (boundary == 3)
                            {
                                Click((Button)editor.Controls["close"]);
                                Require(!editor.IsVisible && panel.Inspection is null && dialog.IsVisible,
                                    "closing the editor discards only the draft during research completion");
                            }
                            foreach (int answer in navigation.Skip(boundary))
                            { Answer(view, dialog, answer); Answer(restoredView, restoredDialog, answer); }
                            Require(!dialog.IsVisible && !restoredDialog.IsVisible && game.Editor.Status.Available && restored.Editor.Status.Available
                                && runtime.World.Civilizations[selected.Value].Advances.Contains(initial ? 1 : 54)
                                && runtime.World.Civilizations[selected.Value].Researching == (initial ? 0 : 1)
                                && runtime.World.Civilizations[selected.Value].ResearchProgress == 0
                                && runtime.World.Civilizations[selected.Value].NumAdvances == 1
                                && NativeWorldCodec.Encode(runtime.World, runtime.Process).AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                                && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                                && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                                "original and restored desktop completion replies produce identical knowledge, next research, world and RNG");
                            if (boundary != 3)
                            {
                                string research = game.Editor.InspectCivilizations()!.Civilizations.Single(c => c.Slot == selected).Research;
                                Require(((TextBlock)editor.Controls["technology.feedback"]).Text == "Research completion applied."
                                    && ((TextBlock)editor.Controls["technology.details"]).Text!.Contains($"Research: {research} · 0/", StringComparison.Ordinal)
                                    && panel.Inspection!.Advances.Single(a => a.Advance == (initial ? 1 : 54)).Known && complete.IsEffectivelyEnabled,
                                    "terminal completion receipt refreshes known advances, research and cleared beakers after command retirement");
                                if (ordinary && !initial && boundary == 0) Snapshot(view, "completion-applied.png");
                            }
                            restoredWindow.Close();
                        }
                    });
        void Require(bool condition, string label)
        {
            if (!condition) { throw new InvalidOperationException(label); }
            checks.Add(label);
        }
        static void Click(Button button)
        {
            if (!button.IsEffectivelyEnabled || !button.IsEffectivelyVisible) { throw new InvalidOperationException("Unavailable button: " + button.Content); }
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
        }
        static void Answer(SinglePlayerView view, InteractionDialogView dialog, int choice)
        { Click(dialog.Choices[choice]); view.Tick(); Layout(view); }
        static void Layout(Control view) { view.Measure(new(1000, 750)); view.Arrange(new(0, 0, 1000, 750)); }
        void Snapshot(Control view, string name)
        {
            Layout(view); Dispatcher.UIThread.RunJobs();
            using var bitmap = new RenderTargetBitmap(new(1000, 750), new(96, 96));
            bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
        }
    }
}
