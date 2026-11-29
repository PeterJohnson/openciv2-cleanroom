using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void DestructionChoices(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool ordinary in new[] { false, true }) foreach (bool civilization in new[] { false, true })
            FoundationSuite.WithDesktopDestruction(ordinary, false, civilization, (game, runtime, point, target) =>
            {
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                if (!civilization)
                {
                    point = Enumerable.Range(0, runtime.World.Map.Geometry.Width).Select(x => new MapPoint(x, 8))
                        .First(p => runtime.World.Map.Geometry.Canonical(p) && runtime.World.Map.UnitOwner(p) is null && runtime.World.Map.CityOwner(p) is null);
                    for (int i = 0; i < 2; ++i)
                    {
                        var create = game.Editor.SubmitUnitCreation(new(game.Editor.InspectCivilizations()!.Revision, new(0), 10, point, false, true, true));
                        game.AdvanceOne(); Require(game.Player.Result(create.Correlation.Command)!.Status == CommandStatus.Completed, "destruction fixture creates a real stack");
                    }
                }
                var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation);
                var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(point);
                ((ComboBox)editor.Controls["scope"]).SelectedIndex = 6;
                var panel = editor.GetLogicalDescendants().OfType<DestructionEditorPanel>().Single();
                Require(panel.Inspection!.Civilizations.All(c => c.Slot.Value > 0 && runtime.World.Globals.CivsAlive.Contains(c.Slot.Value)), "destruction offers only alive nonbarbarian civilizations");
                Require(!editor.Controls["destruction.nation"].IsEnabled, "civilization destruction requires an explicit selection");
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                Prepare(); Snapshot("destruction-confirm-" + ordinary + "-" + civilization + ".png", 1000, 800);
                Click("cancel"); Prepare(); ((Button)editor.Controls["close"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); editor.Open(point);
                Require(!editor.Controls["destruction.confirm"].IsEffectivelyVisible, "closing destruction controls discards unsubmitted confirmation");
                Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                    && cosmetic == runtime.PresentationRandom.Capture(), "destruction selection, cancellation, closing and repaint preserve world and RNG");
                Prepare(); window.Width = 840; window.Height = 640; Dispatcher.UIThread.RunJobs(); Layout(840, 640);
                var confirm = editor.Controls["destruction.confirm"]; confirm.BringIntoView(); Dispatcher.UIThread.RunJobs();
                var location = confirm.TranslatePoint(default, view)!.Value;
                Require(location.X >= 0 && location.Y >= 0 && location.X + confirm.Bounds.Width <= 840 && location.Y + confirm.Bounds.Height <= 640,
                    "destruction confirmation remains accessible in a small window");
                Snapshot("destruction-small-" + ordinary + "-" + civilization + ".png", 840, 640);
                game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, panel.Inspection!.Revision, game.Player.Identity.Observer, 123));
                var changed = NativeWorldCodec.Encode(runtime.World, runtime.Process); Click("confirm");
                Require(changed.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                    && ((TextBlock)editor.Controls["destruction.feedback"]).Text!.Contains("Reload", StringComparison.Ordinal), "stale destruction confirmation rejects without removing objects");
                Click("reload"); Prepare(); Click("confirm"); var command = new CommandId(game.Player.SubmissionCursor);
                Require(!editor.Controls["destruction.units"].IsEffectivelyEnabled && !editor.Controls["destruction.nation"].IsEffectivelyEnabled,
                    "accepted destruction disables duplicate submission");
                Require(game.Player.Cancel(command).Accepted, "queued destruction can be cancelled before execution"); view.Tick();
                Require(((TextBlock)editor.Controls["destruction.feedback"]).Text == "Destruction cancelled."
                    && changed.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "queued destruction cancellation preserves the world and reports its result");
                Prepare(); Click("confirm"); command = new(game.Player.SubmissionCursor); view.Tick(); Dispatcher.UIThread.RunJobs();
                Require(((TextBlock)editor.Controls["destruction.feedback"]).Text == "Destruction finished.",
                    "confirmed destruction completes through desktop pumping");
                if (civilization)
                {
                    Require(!runtime.World.Globals.HumanPlayers.Contains(target!.Value.Value) && !runtime.World.Globals.CivsAlive.Contains(target.Value.Value)
                        && !runtime.World.Entities.Cities.Scanned.ToArray().Any(c => c.Token.Occupied && c.Owner == target.Value)
                        && !panel.Inspection!.Civilizations.Any(c => c.Slot == target.Value), "civilization destruction removes cities and human control and refreshes the picker");
                }
                else
                {
                    Require(!runtime.World.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Position == point), "cursor destruction removes the complete actual stack");
                    var empty = NativeWorldCodec.Encode(runtime.World, runtime.Process); Prepare(); Click("confirm"); view.Tick();
                    Require(empty.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "empty cursor destruction remains an accepted no-op");
                }
                window.Close();
                void Prepare()
                {
                    if (civilization) ((ComboBox)editor.Controls["destruction.civilization"]).SelectedIndex = panel.Inspection!.Civilizations.ToList().FindIndex(c => c.Slot == target);
                    Click(civilization ? "nation" : "units");
                }
                void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks.Add(message); }
                void Click(string id) { var button = (Button)editor.Controls["destruction." + id]; if (!button.IsEffectivelyEnabled) throw new InvalidOperationException("Disabled destruction control: " + id); button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
                void Layout(int w, int h) { view.Measure(new(w, h)); view.Arrange(new(0, 0, w, h)); Dispatcher.UIThread.RunJobs(); }
                void Snapshot(string name, int w, int h) { Layout(w, h); using var bitmap = new RenderTargetBitmap(new(w, h), new(96, 96)); bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default); }
            });
    }
    private static void DestructionPrivate(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool ordinary in new[] { false, true }) foreach (bool cancel in new[] { false, true })
            FoundationSuite.WithDesktopDestruction(ordinary, true, false, (game, runtime, point, _) =>
            {
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation);
                var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(point); ((ComboBox)editor.Controls["scope"]).SelectedIndex = 6;
                Click((Button)editor.Controls["destruction.units"]); Click((Button)editor.Controls["destruction.confirm"]); view.Tick();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                Require(dialog.IsVisible && !editor.Controls["scope"].IsEffectivelyEnabled, "destruction follows a private incident while editor controls are busy");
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
                    var restoredPresentation = new SinglePlayerDesktopPresentation(); using var restoredPainter = new MapPainter(atlas, fonts);
                    using var restoredOwner = new SinglePlayerDesktopGame(restored, () => throw new InvalidOperationException(), "", restoredPresentation) { FollowOnAttach = command };
                    var restoredView = new SinglePlayerView(restoredOwner, restoredPresentation, restoredPainter, false) { Background = Brushes.White };
                    restoredView.AttachAutomation(null);
                    var restoredWindow = new Window { Width = 1000, Height = 800, Content = restoredView }; restoredWindow.Show(); Dispatcher.UIThread.RunJobs(); restoredView.Tick(false);
                    var restoredDialog = restoredView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(restoredDialog.IsVisible && restoredDialog.Model!.Identity == dialog.Model!.Identity && restoredDialog.Prompt == dialog.Prompt,
                        "restored desktop follows the exact destruction incident prompt");
                    ((Button)editor.Controls["close"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Require(!editor.IsVisible && dialog.IsVisible, "closing destruction controls preserves the accepted private incident");
                    restoredView.Measure(new(1000, 800)); restoredView.Arrange(new(0, 0, 1000, 800)); Dispatcher.UIThread.RunJobs();
                    using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                    { bitmap.Render(restoredView); bitmap.Save(Path.Combine(output, $"destruction-private-{ordinary}-{cancel}.png"), PngBitmapEncoderOptions.Default); }
                    if (cancel) { Click(dialog.Cancel); Click(restoredDialog.Cancel); }
                    else { Click(dialog.Choices[1]); Click(restoredDialog.Choices[1]); }
                    view.Tick(); restoredView.Tick(); Dispatcher.UIThread.RunJobs();
                    Require(!dialog.IsVisible && !restoredDialog.IsVisible && target.World.PendingEndReason == EndReason.Defeat
                        && NativeWorldCodec.Encode(runtime.World, runtime.Process).AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                        && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                        "desktop destruction replies preserve accepted removal and match restored world and RNG");
                    restoredWindow.Close();
                }
                void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks.Add(message); }
                static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
            });
    }
}
