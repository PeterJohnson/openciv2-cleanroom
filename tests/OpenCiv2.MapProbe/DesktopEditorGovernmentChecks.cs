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
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // S03 §3 / V02 §5: actual government/rate dialogs, owned drafts and native desktop attachment.
    private static void GovernmentDecisions(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        int[] navigation = [5, 5, 3, 2, 6, 3, 4, 4, 0, 1];
        foreach (bool ordinary in new[] { false, true })
            foreach (int boundary in new[] { 0, 2, 4, 6, 8 })
                FoundationSuite.WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                {
                    var selected = game.Player.Identity.Observer;
                    Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "government fixture enables editing explicitly");
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var painter = new MapPainter(atlas, fonts);
                    using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file save"), "", presentation);
                    var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                    var window = new Window { Width = 1000, Height = 750, Content = view };
                    window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); Layout(view);
                    var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                    Click(view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.editor"));
                    var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                    ((ComboBox)editor.Controls["scope"]).SelectedIndex = 1;
                    var panel = editor.GetLogicalDescendants().OfType<CivilizationEditorPanel>().Single();
                    var force = (Button)editor.Controls["civilization.government"];
                    Require(!force.IsVisible, "world-date draft does not offer government selection");
                    ((ComboBox)editor.Controls["civilization.civilization"]).SelectedIndex =
                        panel.Inspection!.Civilizations.ToList().FindIndex(c => c.Slot == selected) + 1;
                    string originalGovernment = panel.Inspection.Civilizations.Single(c => c.Slot == selected).Government;
                    Require(force.IsEffectivelyEnabled && ((TextBlock)editor.Controls["civilization.details"]).Text!.Contains($"Government: {originalGovernment} · Human", StringComparison.Ordinal)
                        && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                        && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(),
                        "opening government controls shows owned government/human state without effects or RNG");
                    Click((Button)editor.Controls["civilization.cancel-draft"]);
                    Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "cancelling an unopened government draft is pure");
                    if (boundary == 0)
                    {
                        window.Width = 840; window.Height = 640; Dispatcher.UIThread.RunJobs();
                        view.Measure(new(840, 640)); view.Arrange(new(0, 0, 840, 640));
                        force.BringIntoView(); Dispatcher.UIThread.RunJobs();
                        var location = force.TranslatePoint(default, view)!.Value;
                        Require(location.X >= 0 && location.Y >= 0 && location.X + force.Bounds.Width <= 840 && location.Y + force.Bounds.Height <= 640,
                            "government action stays accessible in a small window");
                        using (var bitmap = new RenderTargetBitmap(new(840, 640), new(96, 96)))
                        { bitmap.Render(view); bitmap.Save(Path.Combine(output, "government-draft-small.png"), PngBitmapEncoderOptions.Default); }
                        window.Width = 1000; window.Height = 750; Dispatcher.UIThread.RunJobs(); Layout(view);
                        ulong revision = panel.Inspection!.Revision;
                        game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, revision, selected, 123));
                        var stale = NativeWorldCodec.Encode(runtime.World, runtime.Process); Click(force);
                        Require(game.Editor.Status.Available && panel.Inspection.Revision == revision
                            && stale.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                            && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture()
                            && ((TextBlock)editor.Controls["civilization.feedback"]).Text!.Contains("Reload", StringComparison.Ordinal),
                            "stale government draft rejects without setter, RNG or silent revision refresh");
                        Click((Button)editor.Controls["civilization.reload"]);
                    }
                    Click(force); view.Tick(); Layout(view);
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(dialog.IsVisible && dialog.Cancel.IsVisible && dialog.Choices.Keys.Order().SequenceEqual(Enumerable.Range(0, 7))
                        && !panel.IsEffectivelyEnabled && !editor.Controls["scope"].IsEffectivelyEnabled,
                        "force government offers all seven identities privately and blocks duplicate editing");
                    foreach (int answer in navigation.Take(boundary)) Answer(view, dialog, answer);
                    var decision = dialog.Model!.Identity; string prompt = dialog.Prompt;
                    Snapshot(view, $"government-{(ordinary ? "ordinary" : "scenario")}-{boundary}.png");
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
                        var savedRandom = target.GameplayRandom.Capture(); var savedCosmetic = target.PresentationRandom.Capture();
                        restoredView.AttachAutomation(null);
                        restoredWindow.Show(); Dispatcher.UIThread.RunJobs(); restoredView.Activate(); Layout(restoredView);
                        var restoredDialog = restoredView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(restoredDialog.IsVisible && restoredDialog.Prompt == prompt && restoredDialog.Model!.Identity == decision
                            && savedWorld.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && savedRandom == target.GameplayRandom.Capture() && savedCosmetic == target.PresentationRandom.Capture(),
                            "native desktop attachment retains government/rate decisions without repeating city effects or RNG");
                        if (boundary == 6)
                        {
                            Click((Button)editor.Controls["close"]);
                            Require(!editor.IsVisible && panel.Inspection is null && dialog.IsVisible,
                                "closing the civilization editor keeps the live government rate decision");
                        }
                        foreach (int answer in navigation.Skip(boundary))
                        { Answer(view, dialog, answer); Answer(restoredView, restoredDialog, answer); }
                        Require(!dialog.IsVisible && !restoredDialog.IsVisible && game.Editor.Status.Available && restored.Editor.Status.Available
                            && runtime.World.Civilizations[selected.Value].Government == Government.Republic
                            && runtime.World.Civilizations[selected.Value].TaxRate == 6 && runtime.World.Civilizations[selected.Value].ScienceRate == 4
                            && runtime.World.Entities.Cities.At(game.Player.OwnCities().Records.Single().Slot).Production == UnitTypeIds.Riflemen
                            && runtime.World.Globals.ShownEventFlags.Government
                            && NativeWorldCodec.Encode(runtime.World, runtime.Process).AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                            "original and restored desktop replies preserve government, Fanatics conversion, rates, tutorial and exact world/RNG");
                        if (boundary != 6)
                        {
                            string governmentName = game.Editor.InspectCivilizations()!.Civilizations.Single(c => c.Slot == selected).Government;
                            Require(((TextBlock)editor.Controls["civilization.feedback"]).Text == "Government selection applied."
                                && ((TextBlock)editor.Controls["civilization.details"]).Text!.Contains($"Government: {governmentName} · Human", StringComparison.Ordinal)
                                && force.IsEffectivelyEnabled, "terminal government receipt refreshes its owned label after command retirement");
                            if (ordinary && boundary == 0) Snapshot(view, "government-applied.png");
                        }
                        restoredWindow.Close();
                    }
                });
        foreach (bool ordinary in new[] { false, true })
            foreach (int mode in Enumerable.Range(0, 6))
                FoundationSuite.WithGovernmentOwner(ordinary, mode == 5, (game, runtime, _) =>
                {
                    var selected = game.Player.Identity.Observer;
                    if (mode == 4)
                    {
                        int ai = Enumerable.Range(1, 7).First(c => !runtime.World.Globals.HumanPlayers.Contains(c));
                        runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(ai); selected = new((byte)ai);
                    }
                    if (mode == 5) runtime.World.Globals.Turn = 4;
                    game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var painter = new MapPainter(atlas, fonts);
                    using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file save"), "", presentation);
                    var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                    var window = new Window { Width = 1000, Height = 750, Content = view };
                    window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); Layout(view);
                    Click(view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.editor"));
                    var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                    ((ComboBox)editor.Controls["scope"]).SelectedIndex = 1;
                    var panel = editor.GetLogicalDescendants().OfType<CivilizationEditorPanel>().Single();
                    ((ComboBox)editor.Controls["civilization.civilization"]).SelectedIndex = panel.Inspection!.Civilizations.ToList().FindIndex(c => c.Slot == selected) + 1;
                    var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
                    var cosmetic = runtime.PresentationRandom.Capture();
                    Click((Button)editor.Controls["civilization.government"]); view.Tick(); Layout(view);
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    if (mode == 0) { Click(dialog.Cancel); view.Tick(); }
                    if (mode is 1 or 2 or 3 or 5)
                    {
                        Answer(view, dialog, mode == 2 ? 0 : mode == 3 ? 6 : 1);
                        if (mode is 1 or 3) { Click(dialog.Cancel); view.Tick(); }
                        if (mode == 5) Answer(view, dialog, 1);
                    }
                    Require(!dialog.IsVisible && game.Editor.Status.Available, "government cancellation, immediate choices and failure settle through desktop controls");
                    string expected = mode == 0 ? "Government selection cancelled." : mode == 4 ? "AI government unchanged."
                        : mode == 5 ? "Government changed, but rate preferences could not be saved. Applied rates are retained." : "Government selection applied.";
                    Require(((TextBlock)editor.Controls["civilization.feedback"]).Text == expected, "government terminal feedback distinguishes cancellation, AI no-op and retained failure");
                    if (mode is 0 or 4)
                        Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                            && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(), "cancelled government choice and AI selection preserve world and RNG");
                    else Require(runtime.World.Civilizations[selected.Value].Government == (mode == 2 ? Government.Anarchy : mode == 3 ? Government.Democracy : Government.Despotism),
                        "cancelling rates or failing preference output retains the accepted government");
                    if (ordinary) { Layout(view); Snapshot(view, $"government-outcome-{mode}.png"); }
                    window.Close();
                });
        void Require(bool condition, string label)
        { if (!condition) throw new InvalidOperationException(label); checks.Add(label); }
        static void Click(Button button)
        {
            if (!button.IsEffectivelyEnabled || !button.IsEffectivelyVisible) throw new InvalidOperationException("Unavailable button: " + button.Content);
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
