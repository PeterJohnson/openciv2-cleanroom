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
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void UnitCreationChoices(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool ordinary in new[] { false, true }) FoundationSuite.WithDesktopUnitCreation(ordinary, false, (game, runtime, point) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var human = game.Player.Identity.Observer;
            runtime.Process.Rules.Definitions.Units[0] = runtime.Process.Rules.Definitions.Units[0] with { Prerequisite = AdvanceReference.None, ObsoleteBy = AdvanceReference.Never };
            runtime.Process.Rules.Definitions.Units[1] = runtime.Process.Rules.Definitions.Units[1] with { Prerequisite = AdvanceReference.None, ObsoleteBy = (AdvanceReference)11 };
            runtime.Process.Rules.Definitions.Units[2] = runtime.Process.Rules.Definitions.Units[2] with { Prerequisite = AdvanceReference.Never, ObsoleteBy = AdvanceReference.Never };
            runtime.World.Civilizations[human.Value].Advances = runtime.World.Civilizations[human.Value].Advances.With(11);
            var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation);
            var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
            var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(point);
            ((ComboBox)editor.Controls["scope"]).SelectedIndex = 5;
            var panel = editor.GetLogicalDescendants().OfType<UnitCreationEditorPanel>().Single();
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            Require(panel.Inspection!.Owner == human && panel.Inspection.Owners[0].Slot.Value == 0, "creation starts with local human and offers barbarians");
            Require(panel.Inspection.Types.Any(t => t.Type == 0) && !panel.Inspection.Types.Any(t => t.Type is 1 or 2), "creation filters use actual prerequisite and obsolete knowledge");
            ((CheckBox)editor.Controls["creation.obsolete"]).IsChecked = true;
            Require(panel.Inspection!.Types.Any(t => t.Type == 1) && !panel.Inspection.Types.Any(t => t.Type == 2), "obsolete override is independent");
            ((CheckBox)editor.Controls["creation.prerequisites"]).IsChecked = true;
            ((CheckBox)editor.Controls["creation.veteran"]).IsChecked = true;
            Require(panel.Inspection!.Types.Count == 62, "creation overrides offer every supported type");
            ((ComboBox)editor.Controls["creation.owner"]).SelectedIndex = 0;
            Click("cancel"); for (int i = 0; i < 3; ++i) view.Tick(false);
            Require(panel.Inspection!.Owner.Value == 0 && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(), "creation choices and cancellation change no world or RNG");
            ((ComboBox)editor.Controls["creation.owner"]).SelectedIndex = panel.Inspection.Owners.ToList().FindIndex(c => c.Slot == human);
            ((ComboBox)editor.Controls["creation.type"]).SelectedIndex = panel.Inspection!.Types.ToList().FindIndex(t => t.Type == 0);
            window.Width = 840; window.Height = 640; Dispatcher.UIThread.RunJobs(); Layout(840, 640);
            var create = editor.Controls["creation.create"]; create.BringIntoView(); Dispatcher.UIThread.RunJobs();
            var location = create.TranslatePoint(default, view)!.Value;
            Require(location.X >= 0 && location.Y >= 0 && location.X + create.Bounds.Width <= 840 && location.Y + create.Bounds.Height <= 640,
                "creation controls remain accessible in a small window");
            Snapshot("unit-creation-small-" + ordinary + ".png", 840, 640);
            window.Width = 1000; window.Height = 800; Dispatcher.UIThread.RunJobs(); Layout(1000, 800);
            ulong revision = panel.Inspection.Revision;
            game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, revision, human, 123));
            uint next = runtime.Process.Tokens.NextUnit; Click("create");
            Require(runtime.Process.Tokens.NextUnit == next && ((TextBlock)editor.Controls["creation.feedback"]).Text!.Contains("Reload", StringComparison.Ordinal), "stale creation draft rejects");
            Click("reload"); Click("create");
            Require(!editor.Controls["creation.create"].IsEffectivelyEnabled, "queued creation disables duplicate admission");
            view.Tick(); Dispatcher.UIThread.RunJobs();
            Require(runtime.Process.Tokens.NextUnit == next + 1 && ((TextBlock)editor.Controls["creation.feedback"]).Text == "Unit created.", "creation joins actual lifecycle and reports completion");
            int slot = Enumerable.Range(0, runtime.World.Entities.Units.End).Single(i => runtime.World.Entities.Units.Storage[i].Token.Value == next);
            Require(runtime.World.Entities.Units.Storage[slot].Flags.Veteran && runtime.World.Entities.Units.Storage[slot].Owner == human, "creation applies selected owner and Veteran");
            ((Button)editor.Controls["close"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); editor.Open(point);
            Require(panel.Inspection!.Owner == human && ((CheckBox)editor.Controls["creation.veteran"]).IsChecked == true
                && ((CheckBox)editor.Controls["creation.obsolete"]).IsChecked == true && ((CheckBox)editor.Controls["creation.prerequisites"]).IsChecked == true
                && panel.Inspection.Types[((ComboBox)editor.Controls["creation.type"]).SelectedIndex].Type == 0, "creation preferences survive closing within the game");
            int other = panel.Inspection.Owners.First(c => c.Slot.Value != human.Value).Slot.Value;
            runtime.World.Multiplayer.LocalHuman = other; Click("reload");
            Require(panel.Inspection!.Owner.Value == other, "changed local human invalidates retained creation owner");
            runtime.World.Multiplayer.LocalHuman = human.Value; Click("reload");
            Snapshot("unit-creation-draft-" + ordinary + ".png", 1000, 800);
            // F02 reuses free slots before applying the military-count extension limit.
            runtime.World.Civilizations[human.Value].MilitaryCount = 1949;
            while (Enumerable.Range(0, runtime.World.Entities.Units.End).Any(i => !runtime.World.Entities.Units.Storage[i].Token.Occupied))
            {
                Click("create"); view.Tick();
                Require(((TextBlock)editor.Controls["creation.feedback"]).Text == "Unit created.", "creation fills free slots before capacity failure");
            }
            next = runtime.Process.Tokens.NextUnit; Click("create"); view.Tick();
            Require(runtime.Process.Tokens.NextUnit == next && ((TextBlock)editor.Controls["creation.feedback"]).Text == "No unit was created: unit capacity reached.",
                "creation capacity feedback reports no new unit");
            window.Close();
            void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks.Add(message); }
            void Click(string id) { var button = (Button)editor.Controls["creation." + id]; Require(button.IsEffectivelyEnabled, "enabled creation control: " + id); button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
            void Layout(int w, int h) { view.Measure(new(w, h)); view.Arrange(new(0, 0, w, h)); Dispatcher.UIThread.RunJobs(); }
            void Snapshot(string name, int w, int h) { Layout(w, h); using var bitmap = new RenderTargetBitmap(new(w, h), new(96, 96)); bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default); }
        });
    }
    private static void UnitCreationContact(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool cancel in new[] { false, true }) FoundationSuite.WithDesktopUnitCreation(ordinary, true, (game, runtime, point) =>
            {
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                var presentation = new SinglePlayerDesktopPresentation(); using var painter = new MapPainter(atlas, fonts);
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation);
                var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(point); ((ComboBox)editor.Controls["scope"]).SelectedIndex = 5;
                ((CheckBox)editor.Controls["creation.obsolete"]).IsChecked = true; ((CheckBox)editor.Controls["creation.prerequisites"]).IsChecked = true;
                ((CheckBox)editor.Controls["creation.veteran"]).IsChecked = true;
                ((ComboBox)editor.Controls["creation.type"]).SelectedIndex = 0;
                uint next = runtime.Process.Tokens.NextUnit;
                ((Button)editor.Controls["creation.create"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); view.Tick(); Dispatcher.UIThread.RunJobs();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                Require(dialog.IsVisible && !editor.Controls["scope"].IsEffectivelyEnabled, "creation follows private contact while editor is busy");
                int slot = Enumerable.Range(0, runtime.World.Entities.Units.End).Single(i => runtime.World.Entities.Units.Storage[i].Token.Value == next);
                Require(!runtime.World.Entities.Units.Storage[slot].Flags.Veteran, "creation delays Veteran until contact completes");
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
                        "restored desktop follows exact creation contact prompt");
                    ((Button)editor.Controls["close"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Require(!editor.IsVisible && dialog.IsVisible, "closing creation controls preserves accepted contact");
                    if (cancel) { Click(dialog.Cancel); Click(restoredDialog.Cancel); }
                    else { Click(dialog.Choices[1]); Click(restoredDialog.Choices[1]); }
                    view.Tick(); restoredView.Tick(); Dispatcher.UIThread.RunJobs();
                    Require(!dialog.IsVisible && !restoredDialog.IsVisible && runtime.World.Entities.Units.Storage[slot].Flags.Veteran
                        && target.World.Entities.Units.Storage[slot].Flags.Veteran && target.Process.Tokens.NextUnit == next + 1
                        && NativeWorldCodec.Encode(runtime.World, runtime.Process).AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                        && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                        "desktop creation replies retain one unit and match restored world and RNG");
                    restoredView.Measure(new(1000, 800)); restoredView.Arrange(new(0, 0, 1000, 800)); Dispatcher.UIThread.RunJobs();
                    using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                    { bitmap.Render(restoredView); bitmap.Save(Path.Combine(output, $"unit-creation-restored-{ordinary}-{cancel}.png"), PngBitmapEncoderOptions.Default); }
                    restoredWindow.Close();
                }
                void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks.Add(message); }
                static void Click(Button button) { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
            });
    }
}
