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
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void ScenarioParameters(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool ordinary in new[] { false, true })
            FoundationSuite.WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
            {
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "scenario editor explicitly enabled");
                var presentation = new SinglePlayerDesktopPresentation();
                using var painter = new MapPainter(atlas, fonts);
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No file write"), "", presentation);
                var view = new SinglePlayerView(owner, presentation, painter, false) { Background = Brushes.White };
                var window = new Window { Width = 1050, Height = 900, Content = view };
                window.Show(); Dispatcher.UIThread.RunJobs();
                DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player.editor"));
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                ((ComboBox)editor.Controls["scope"]).SelectedIndex = 3;
                Require(editor.Controls["scenario.operation"].IsEffectivelyVisible, "scenario parameters use the real editor scope");
                var value = (TextBox)editor.Controls["scenario.value"];
                var choices = (ComboBox)editor.Controls["scenario.operation"];
                void Choose(string label)
                {
                    choices.SelectedIndex = Array.IndexOf(((IEnumerable<string>)choices.ItemsSource!).ToArray(), label);
                    Require(choices.SelectedIndex >= 0, "scenario action offered: " + label);
                }
                void Action(string id) => Click((Button)editor.Controls["scenario." + id]);
                Choose("Scenario name");
                byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var gameplay = runtime.GameplayRandom.Capture(); var presentationRandom = runtime.PresentationRandom.Capture();
                value.Text = "Discard this name";
                for (int i = 0; i < 3; ++i) { view.Tick(false); Layout(); }
                Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "draft edits and repaints are read-only");
                Action("cancel-draft");
                Require(value.Text == runtime.World.Scenario.Name && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "cancel discards unsubmitted scenario text");
                value.Text = "Example Campaign"; Action("apply");
                Require(runtime.World.Scenario.Name == "Example Campaign", "scenario name applied through trusted host");
                value.Text = new('x', 25); Action("apply");
                Require(runtime.World.Scenario.Name == "Example Campaign", "overlong name rejected without partial changes");
                value.Text = "Stale draft";
                var civs = game.Editor.InspectCivilizations()!;
                Require(game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, civs.Revision, game.Player.Identity.Observer, 123)).Accepted, "intervening treasury edit accepted");
                Dispatcher.UIThread.RunJobs();
                Action("apply");
                Require(((TextBlock)editor.Controls["scenario.feedback"]).Text!.Contains("Reload", StringComparison.Ordinal)
                    && runtime.World.Scenario.Name == "Example Campaign", "intervening game changes invalidate scenario drafts");
                Action("reload");
                Choose("Research cost multiplier (tenths)"); value.Text = "20"; Action("apply");
                Require(runtime.World.Scenario.TechnologyParadigm == 20, "raw research paradigm applied");
                Choose("Maximum turns"); value.Text = "32768"; Action("apply");
                Require(runtime.World.Scenario.MaximumTurns == -32768 && value.Text == "-32768", "numeric editor displays the stored signed value");
                Choose("Toggle no pollution"); Action("apply"); Require(runtime.World.Scenario.Flags.NoPollution, "special rule applied");
                Choose("Objective civilization"); var civilization = (ComboBox)editor.Controls["scenario.civilization"];
                Require(civilization.ItemCount == 8, "objective selector includes none and all civilization slots");
                civilization.SelectedIndex = 7; Action("apply"); Require(runtime.World.Scenario.ObjectiveCiv == 7, "objective civilization applied");
                Choose("Reveal map permanently"); Action("apply"); Require(runtime.World.Scenario.Flags.WholeMapReveal, "reveal sets scenario option");
                Choose("Cover map"); Action("apply"); Require(!runtime.World.Scenario.Flags.WholeMapReveal, "cover clears scenario option");
                Require(runtime.GameplayRandom.Capture() == gameplay && runtime.PresentationRandom.Capture() == presentationRandom, "scenario edits draw no RNG");
                foreach (var (label, number) in new[]
                {
                    ("Calendar increment", 2), ("Starting year", 100), ("Maximum turns", 125),
                    ("Decisive victory threshold", 12), ("Marginal victory threshold", 8),
                    ("Marginal defeat threshold", 4), ("Decisive defeat threshold", 2)
                })
                {
                    Choose(label);
                    value.Text = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    Action("apply");
                    Require(value.Text == number.ToString(System.Globalization.CultureInfo.InvariantCulture), "scenario field committed: " + label);
                }
                foreach (var label in new[] { "Toggle revolution restriction", "Toggle objective victory", "Toggle wonders as objectives",
                    "Toggle government lock", "Toggle no conquest technology", "Toggle historical WWII AI" })
                {
                    var flags = game.Editor.InspectScenario()!.Options;
                    var updated = label switch
                    {
                        "Toggle revolution restriction" => flags with { RevolutionRestriction = !flags.RevolutionRestriction },
                        "Toggle objective victory" => flags with { ObjectiveVictory = !flags.ObjectiveVictory },
                        "Toggle wonders as objectives" => flags with { WonderObjectives = !flags.WonderObjectives },
                        "Toggle government lock" => flags with { GovernmentLock = !flags.GovernmentLock },
                        "Toggle no conquest technology" => flags with { NoConquestTechnology = !flags.NoConquestTechnology },
                        "Toggle historical WWII AI" => flags with { HistoricalAi = !flags.HistoricalAi },
                        _ => throw new InvalidOperationException(label)
                    };
                    Choose(label); Action("apply");
                    Require(game.Editor.InspectScenario()!.Options == updated, "scenario toggle committed: " + label);
                }
                if (!ordinary)
                {
                    var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                    var expected = ((TextBlock)editor.Controls["scenario.details"]).Text;
                    FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, _) =>
                    {
                        var restoredPresentation = new SinglePlayerDesktopPresentation();
                        using var restoredOwner = new SinglePlayerDesktopGame(restored.Game, () => throw new InvalidOperationException("No file write"), "", restoredPresentation);
                        var restoredView = new SinglePlayerView(restoredOwner, restoredPresentation, painter, false);
                        var restoredWindow = new Window { Width = 800, Height = 600, Content = restoredView };
                        restoredWindow.Show(); Dispatcher.UIThread.RunJobs();
                        var reopened = restoredView.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                        reopened.Open(restoredPresentation.Cursor, action: DesktopWorldEditorAction.ScenarioParameters);
                        Require(reopened.ScenarioDetails == expected, "restored parameters show the same calendar, objectives and thresholds");
                        restoredWindow.Close();
                    });
                }
                Choose("Scenario name");
                Layout();
                using (var bitmap = new RenderTargetBitmap(new(1050, 900), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, $"scenario-parameters-{ordinary}.png"), PngBitmapEncoderOptions.Default); }
                value.Text = "Closed draft"; Click((Button)editor.Controls["close"]);
                Require(runtime.World.Scenario.Name == "Example Campaign", "closing keeps applied name and discards later draft");
                window.Close(); checks.Add("scenario-parameters-" + ordinary);
                void Layout() { view.Measure(new(1050, 900)); view.Arrange(new(0, 0, 1050, 900)); Dispatcher.UIThread.RunJobs(); }
            });
        static void Require(bool value, string message)
        { if (!value) throw new InvalidOperationException(message); }
        static void Click(Button button)
        { Require(button.IsEffectivelyEnabled, "scenario editor control enabled"); button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
    }
}
