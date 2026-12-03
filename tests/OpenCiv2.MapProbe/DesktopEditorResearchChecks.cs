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
    // S03 §6 / V03 §§5–6: actual desktop forced choices and native attachment.
    private static void ResearchDecisions(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool nested in new[] { false, true })
                FoundationSuite.WithResearchOwner(ordinary, !ordinary, (game, runtime, selected) =>
                {
                    var rules = runtime.Process.Rules.Definitions;
                    rules.Units[2] = rules.Units[2] with
                    {
                        Attack = 7,
                        Defense = 4,
                        HitPoints = 30,
                        Firepower = 2,
                        Movement = 7,
                        CostRows = 12
                    };
                    rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 9 };
                    if (!ordinary)
                    {
                        if (!game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.PrepareNames,
                            game.Editor.InspectCivilizations()!.Revision, selected)).Accepted
                            || !game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Names,
                                game.Editor.InspectCivilizations()!.Revision, selected,
                                Names: new("Ada", "Arcadians", "Arcadian"))).Accepted)
                        { throw new InvalidOperationException("Name the authored AI civilization"); }
                    }
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var painter = new MapPainter(atlas, fonts);
                    using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file save"), "", presentation);
                    var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                    var window = new Window { Width = 1000, Height = 750, Content = view };
                    window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); Layout(view);
                    var initial = NativeWorldCodec.Encode(runtime.World, runtime.Process); var initialRandom = runtime.GameplayRandom.Capture();
                    Click(view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.editor"));
                    var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                    ((ComboBox)editor.Controls["scope"]).SelectedIndex = 2;
                    ((ComboBox)editor.Controls["technology.civilization"]).SelectedIndex =
                        game.Editor.InspectCivilizations()!.Civilizations.ToList().FindIndex(c => c.Slot == selected);
                    var panel = editor.GetLogicalDescendants().OfType<TechnologyEditorPanel>().Single();
                    string adjective = game.Editor.InspectCivilizations()!.Civilizations.Single(c => c.Slot == selected).Adjective;
                    Require(initial.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                        && initialRandom == runtime.GameplayRandom.Capture(), "opening research editor and selecting a civilization is pure");
                    if (!nested)
                    {
                        ulong revision = panel.Inspection!.Revision;
                        game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, revision, selected, 123));
                        Click((Button)editor.Controls["technology.research"]);
                        Require(game.Editor.Status.Available && runtime.World.Civilizations[selected.Value].Researching == 73
                            && runtime.GameplayRandom.Capture() == initialRandom && panel.Inspection.Revision == revision
                            && ((TextBlock)editor.Controls["technology.feedback"]).Text!.Contains("Reload", StringComparison.Ordinal),
                            "stale research draft rejects without changing research or refreshing its revision");
                        Click((Button)editor.Controls["technology.reload"]);
                    }
                    Click((Button)editor.Controls["technology.research"]);
                    view.Tick(); Layout(view);
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(dialog.IsVisible && dialog.Prompt == $"Choose research for the {adjective} civilization."
                        && dialog.Choices.ContainsKey(-1) && !dialog.Cancel.IsVisible && !panel.IsEffectivelyEnabled
                        && !editor.Controls["scope"].IsEffectivelyEnabled,
                        "research action opens the actual private chooser and blocks repeat editor actions");
                    ulong draws = runtime.GameplayRandom.Draws;
                    if (nested)
                        foreach (int choice in new[] { 100, 200, 1002 }) { Answer(view, dialog, choice); }
                    if (nested) Require(dialog.Prompt == "Which subject would you like help with?", "research goal navigation reaches captured unit Help");
                    var decision = dialog.Model!.Identity; string prompt = dialog.Prompt;
                    Snapshot(view, $"research-{(ordinary ? "ordinary" : "scenario")}-{(nested ? "help" : "choice")}.png");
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
                        var before = NativeWorldCodec.Encode(target.World, target.Process);
                        restoredView.AttachAutomation(null);
                        restoredWindow.Show(); Dispatcher.UIThread.RunJobs(); restoredView.Activate(); Layout(restoredView);
                        var restoredDialog = restoredView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(restoredDialog.IsVisible && restoredDialog.Prompt == prompt && restoredDialog.Model!.Identity == decision
                            && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && target.GameplayRandom.Draws == draws, "native desktop attachment preserves the research decision, world and recommendation");
                        if (nested)
                        {
                            Answer(view, dialog, 0); Answer(restoredView, restoredDialog, 0);
                            Require(dialog.Prompt == restoredDialog.Prompt
                                && dialog.Prompt.Contains("Cost: 120 shields.", StringComparison.Ordinal)
                                && dialog.Prompt.Contains("Attack: 7 · Defense: 4 · Hit points: 3 · Firepower: 2.", StringComparison.Ordinal)
                                && dialog.Prompt.Contains("Movement: 2.", StringComparison.Ordinal)
                                && draws == runtime.GameplayRandom.Draws && draws == target.GameplayRandom.Draws,
                                "original and restored research Help shows P08 unit statistics without consuming RNG");
                            Snapshot(view, $"research-{(ordinary ? "ordinary" : "scenario")}-facts.png");
                            Answer(view, dialog, 0); Answer(restoredView, restoredDialog, 0);
                            Answer(view, dialog, 1002); Answer(restoredView, restoredDialog, 1002);
                            Click((Button)editor.Controls["close"]);
                            Require(!editor.IsVisible && panel.Inspection is null && dialog.IsVisible,
                                "closing the editor discards its draft but preserves the admitted research dialog");
                            foreach (int choice in new[] { 1, 0, 2, 0, 1001, 0, 1 })
                            { Answer(view, dialog, choice); Answer(restoredView, restoredDialog, choice); }
                        }
                        else
                        {
                            Answer(view, dialog, 100); Answer(restoredView, restoredDialog, 100);
                            Click(dialog.Cancel); view.Tick(); Layout(view);
                            Click(restoredDialog.Cancel); restoredView.Tick(); Layout(restoredView);
                            Require(dialog.IsVisible && !dialog.Cancel.IsVisible && runtime.World.Civilizations[selected.Value].Researching == 73,
                                "cancelling research goals returns to the outer chooser without clearing research");
                            Answer(view, dialog, -1); Answer(restoredView, restoredDialog, -1);
                            Require(((TextBlock)editor.Controls["technology.feedback"]).Text == "Research choice applied."
                                && ((TextBlock)editor.Controls["technology.details"]).Text!.Contains("Research: None", StringComparison.Ordinal),
                                "terminal research receipt refreshes the editor after the command is retired");
                        }
                        Require(!dialog.IsVisible && !restoredDialog.IsVisible && game.Editor.Status.Available && restored.Editor.Status.Available
                            && runtime.World.Civilizations[selected.Value].Researching == (nested ? 1 : -1)
                            && runtime.World.Civilizations[selected.Value].ResearchProgress == 123
                            && runtime.World.Civilizations[selected.Value].Advances == default
                            && draws == runtime.GameplayRandom.Draws && draws == target.GameplayRandom.Draws
                            && NativeWorldCodec.Encode(runtime.World, runtime.Process).AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)),
                            "original and restored desktop research replies preserve knowledge, beakers and RNG and produce identical worlds");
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
