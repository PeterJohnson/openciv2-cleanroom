using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S03 §3 / V03: private decisions use the ordinary dialog and survive native restoration.
    private static void TechnologyDecisions(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool library in new[] { true, false })
            foreach (bool completion in new[] { false, true })
                FoundationSuite.WithScenarioTechnologyOwner((game, runtime, other) =>
                {
                    runtime.Process.Rules.Definitions.Advances[AdvanceIds.Monarchy] =
                        runtime.Process.Rules.Definitions.Advances[AdvanceIds.Monarchy] with { Enabled = true };
                    if (!game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted) { throw new InvalidOperationException("Enable fixture editor"); }
                    if (completion)
                    {
                        runtime.World.Civilizations[other].Researching = AdvanceIds.Monarchy;
                        runtime.World.Civilizations[other].ResearchProgress = 123;
                    }
                    string action = completion ? "research completion" : "technology edit";
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var painter = new MapPainter(atlas, fonts);
                    using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file save"), "", presentation);
                    var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                    var window = new Window { Width = 1200, Height = 850, Content = view };
                    window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); Layout(view);
                    Click(view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.editor"));
                    var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                    ((ComboBox)editor.Controls["scope"]).SelectedIndex = 2;
                    ((ComboBox)editor.Controls["technology.civilization"]).SelectedIndex =
                        game.Editor.InspectCivilizations()!.Civilizations.ToList().FindIndex(c => c.Slot.Value == other);
                    var panel = editor.GetLogicalDescendants().OfType<TechnologyEditorPanel>().Single();
                    ((ComboBox)editor.Controls["technology.advance"]).SelectedIndex = panel.Inspection!.Advances.ToList().FindIndex(a => a.Advance == AdvanceIds.Monarchy);
                    Click((Button)editor.Controls[completion ? "technology.complete-research" : "technology.apply"]);
                    view.Tick(); Layout(view);
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(dialog.IsVisible && dialog.Model is not null && dialog.Prompt.StartsWith(library ? "Begin a revolution" : "Receive an emissary", StringComparison.Ordinal),
                        action + " follows the real private " + (library ? "Library government" : "emissary") + " decision");
                    Require(!panel.IsEffectivelyEnabled && !editor.Controls["scope"].IsEffectivelyEnabled,
                        "pending grant prevents conflicting editor actions");
                    var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                    string prompt = dialog.Prompt;
                    var decision = dialog.Model!.Identity;
                    Snapshot(view, (completion ? "completion-" : "technology-") + (library ? "government" : "emissary") + ".png");
                    FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
                    {
                        var restoredPresentation = new SinglePlayerDesktopPresentation();
                        using var restoredPainter = new MapPainter(atlas, fonts);
                        using var restoredOwner = new SinglePlayerDesktopGame(restored.Game, () => throw new InvalidOperationException("No file save"), "", restoredPresentation)
                        { FollowOnAttach = saved.PendingPlayerCommand };
                        var restoredView = new SinglePlayerView(restoredOwner, restoredPresentation, restoredPainter, false) { Background = Brushes.White };
                        var restoredWindow = new Window { Width = 1200, Height = 850, Content = restoredView };
                        var before = NativeWorldCodec.Encode(target.World, target.Process);
                        var random = target.GameplayRandom.Capture(); var presentationRandom = target.PresentationRandom.Capture();
                        restoredView.AttachAutomation(null);
                        restoredWindow.Show(); Dispatcher.UIThread.RunJobs(); restoredView.Activate(); Layout(restoredView);
                        var restoredDialog = restoredView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(restoredDialog.IsVisible && restoredDialog.Prompt == prompt && restoredDialog.Model!.Identity == decision
                            && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && random == target.GameplayRandom.Capture() && presentationRandom == target.PresentationRandom.Capture(),
                            action + " native attach restores the same private prompt without reapplying grant effects");
                        Click(restoredDialog.Choices[1]); restoredView.Tick(); Layout(restoredView);
                        Require(!restoredDialog.IsVisible && restored.Game.Editor.Status.Available,
                            action + " restored decision completes through the real desktop reply control");
                        Click((Button)editor.Controls["close"]);
                        Require(!editor.IsVisible && panel.Inspection is null && dialog.IsVisible,
                            "closing the editor clears its draft while preserving the admitted private decision");
                        Click(dialog.Choices[1]); view.Tick(); Layout(view);
                        Require(!dialog.IsVisible && game.Editor.Status.Available
                            && NativeWorldCodec.Encode(runtime.World, runtime.Process).AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                            && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                            action + " original and restored desktop grant replies produce identical worlds and RNG");
                        restoredWindow.Close();
                    });
                    window.Close();
                }, library);

        void Require(bool condition, string label)
        {
            if (!condition) { throw new InvalidOperationException(label); }
            checks.Add(label);
        }
        static void Click(Button button)
        {
            if (!button.IsEffectivelyEnabled || !button.IsEffectivelyVisible) { throw new InvalidOperationException("Unavailable button: " + button.Content); }
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }
        static void Layout(Control view) { view.Measure(new(1200, 850)); view.Arrange(new(0, 0, 1200, 850)); }
        void Snapshot(Control view, string name)
        {
            Layout(view); Dispatcher.UIThread.RunJobs();
            using var bitmap = new RenderTargetBitmap(new(1200, 850), new(96, 96));
            bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
        }
    }
}
