using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.App.Map;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void ControlEditing(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool ordinary in new[] { false, true })
            FoundationSuite.WithDesktopUnitCreation(ordinary, false, (game, runtime, point) =>
            {
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "control editor enables through its real owner");
                var presentation = new SinglePlayerDesktopPresentation { Cursor = point };
                using var painter = new MapPainter(atlas, fonts);
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file write"), "", presentation);
                var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                var window = new Window { Width = 1000, Height = 750, Content = view };
                window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate(); Layout();
                var map = view.GetLogicalDescendants().OfType<MapControl>().Single();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                var open = view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "single-player.editor");
                Click(open); ((ComboBox)editor.Controls["scope"]).SelectedIndex = 7;
                var panel = editor.GetLogicalDescendants().OfType<ControlEditorPanel>().Single();
                var action = (ComboBox)editor.Controls["control.action"];
                var choice = (ComboBox)editor.Controls["control.choice"];
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                Require(choice.SelectedIndex == -1 && !editor.Controls["control.apply"].IsEnabled,
                    "Set Human has no implicit selection or enabled Apply");
                choice.SelectedIndex = 0; ClickControl("cancel");
                Require(choice.SelectedIndex == -1 && before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)),
                    "cancelled control draft preserves the world and clears human selection");
                action.SelectedIndex = 1;
                Require(choice.ItemCount == 10 && choice.SelectedIndex == (panel.Inspection!.DefaultRevealAll ? 8 : 9),
                    "Reveal Map offers every slot including barbarians and uses the contract default");
                choice.SelectedIndex = 8;
                window.Width = 840; window.Height = 640; Dispatcher.UIThread.RunJobs(); Layout();
                editor.Controls["control.apply"].BringIntoView(); Dispatcher.UIThread.RunJobs();
                var location = editor.Controls["control.apply"].TranslatePoint(default, view)!.Value;
                Require(location.X >= 0 && location.Y >= 0 && location.X + editor.Controls["control.apply"].Bounds.Width <= 840
                    && location.Y + editor.Controls["control.apply"].Bounds.Height <= 640
                    && before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)),
                    "small-window control drafts remain reachable and resizing has no world effects");
                using (var bitmap = new RenderTargetBitmap(new(840, 640), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, "control-draft-small.png"), PngBitmapEncoderOptions.Default); }
                var old = game.Player; var identity = old.Identity;
                ClickControl("apply");
                Require(game.Player.Identity == identity && map.Scene!.Map.Tiles.All(t => t.Terrain is not null)
                    && old.ObserveMap()!.Tiles.Any(t => t.Terrain is null),
                    "Reveal All reaches the rendered map while ordinary player observations remain filtered");
                action.SelectedIndex = 1; choice.SelectedIndex = 9; ClickControl("apply");
                Require(map.Scene!.Map.Tiles.SequenceEqual(game.Player.ObserveMap()!.Tiles), "Normal View restores filtered terrain");
                action.SelectedIndex = 2; ClickControl("apply");
                Require(runtime.World.Globals.RevealMap != 0 && game.Player.Identity == identity, "reveal toggle retains player authority");
                action.SelectedIndex = 0;
                var humans = panel.Inspection!.Civilizations.Where(c => c.Alive && c.Slot.Value != 0).ToArray();
                int next = Array.FindIndex(humans, c => c.Slot != identity.Observer);
                choice.SelectedIndex = next;
                var staleRevision = panel.Inspection.Revision;
                Require(game.Editor.ApplyControl(new(ControlWorldEditKind.ToggleReveal, staleRevision)).Accepted, "intervening reveal edit publishes a new revision");
                ClickControl("apply");
                Require(game.Player.Identity == identity && panel.Inspection.Revision == staleRevision
                    && ((TextBlock)editor.Controls["control.feedback"]).Text!.Contains("Reload", StringComparison.Ordinal),
                    "stale human draft rejects without rebinding or replacing the draft");
                ClickControl("reload"); choice.SelectedIndex = next;
                var cursor = presentation.Cursor; var round = runtime.CaptureSinglePlayerInput().Round;
                var task = new ControlTaskProbe(); view.BindAutomation(task);
                ClickControl("apply");
                try { _ = old.Identity; throw new InvalidOperationException("Old frontend survived"); } catch (AccessException) { }
                Require(game.Player.Identity.Observer == humans[next].Slot && task.Changes == 1
                    && map.Scene!.Map.Identity == game.Player.Identity && presentation.Cursor == cursor
                    && runtime.CaptureSinglePlayerInput().Round == round,
                    "Set Human rebinds the desktop, releases old task control and preserves cursor and retained round");
                action.SelectedIndex = 1; choice.SelectedIndex = 0; ClickControl("apply");
                Require(map.Scene!.Map.Identity.Observer.Value == 0 && task.Changes == 2,
                    "barbarian view binds desktop controls without changing the retained turn owner");
                action.SelectedIndex = 1; choice.SelectedIndex = 8; ClickControl("apply");
                var state = presentation.Capture();
                if (ordinary)
                {
                    var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
                    FoundationSuite.WithRestoredOrdinaryOwner(saved, (restored, target) => Restored(restored.Game, target));
                }
                else
                {
                    var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                    FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) => Restored(restored.Game, target));
                }
                action.SelectedIndex = 0; choice.SelectedIndex = choice.ItemCount - 1; ClickControl("apply");
                Require(runtime.World.Globals.HumanPlayers.Count == 0 && !runtime.World.PlayerPhaseActive && task.Changes == 3,
                    "No Human clears active input and updates the bound desktop");
                Click((Button)editor.Controls["close"]);
                Require(panel.Inspection is null, "closing the editor clears its control draft");
                for (int i = 0; i < 8 && game.NeedsInput; ++i) { view.Tick(); }
                Require(!game.NeedsInput, "ordinary desktop pumping consumes No Human's accepted input");
                window.Close();

                void Restored(SinglePlayerGame restored, SessionRuntime target)
                {
                    var restoredPresentation = new SinglePlayerDesktopPresentation(); restoredPresentation.Restore(state);
                    using var restoredPainter = new MapPainter(atlas, fonts);
                    using var restoredOwner = new SinglePlayerDesktopGame(restored, () => throw new InvalidOperationException("No file write"), "", restoredPresentation);
                    var savedWorld = NativeWorldCodec.Encode(target.World, target.Process);
                    var restoredView = new SinglePlayerView(restoredOwner, restoredPresentation, restoredPainter, false);
                    var restoredMap = restoredView.GetLogicalDescendants().OfType<MapControl>().Single();
                    Require(restoredMap.Scene!.Map.Identity.Observer.Value == 0 && restoredMap.Scene.Map.Tiles.All(t => t.Terrain is not null)
                        && restored.Player.ObserveMap()!.Tiles.Any(t => t.Terrain is null) && restoredPresentation.Cursor == cursor
                        && savedWorld.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)),
                        "native desktop attachment restores barbarian control and full-map display without executing gameplay");
                }
                void ClickControl(string id) => Click((Button)editor.Controls["control." + id]);
                void Layout() { view.Measure(new(window.Width, window.Height)); view.Arrange(new(0, 0, window.Width, window.Height)); }
                void Click(Button button)
                {
                    Require(button.IsEffectivelyEnabled && button.IsEffectivelyVisible, "control editor action is available: " + button.Content);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); Layout();
                }
            });
        void Require(bool condition, string label) { if (!condition) { throw new InvalidOperationException(label); } checks.Add(label); }
    }
    private sealed class ControlTaskProbe : IDesktopAutomation
    {
        internal int Changes { get; private set; }
        public DesktopAutomationState State => new("Ready", "Control lifecycle test");
        public void Start() { }
        public void TogglePause() { }
        public void Cancel() { }
        public void Tick() { }
        public void Dispose() { }
        public bool Retains(CommandId command) => false;
        public void PlayerControlChanged() => Changes++;
    }
}
