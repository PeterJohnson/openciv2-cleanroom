using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeRateActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (bool cancel in new[] { false, true })
            FoundationSuite.WithNativeRateTextOwner((game, runtime) =>
            {
                string path = Path.Combine(output, "native-rates-" + cancel + ".oc2owner");
                int saves = 0;
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "host enables the government editor");
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No classic save"), path, presentation);
                owner.ConfigureNativeContentSave(path, state =>
                {
                    File.WriteAllBytes(path, NativeScenarioOwnerStateCodec.Encode(state));
                    ++saves;
                    return CoreSaveStatus.Success;
                });
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
                try
                {
                    SessionPanel? session = null;
                    Dispatcher.UIThread.RunJobs(); view.AttachAutomation((_, current) => { session = current; return null; }); view.Activate();
                    Click(Find(view, "single-player.editor"));
                    var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                    ((ComboBox)editor.Controls["scope"]).SelectedIndex = 1;
                    var panel = editor.GetLogicalDescendants().OfType<CivilizationEditorPanel>().Single();
                    ((ComboBox)editor.Controls["civilization.civilization"]).SelectedIndex = panel.Inspection!.Civilizations.ToList()
                        .FindIndex(c => c.Slot == game.Player.Identity.Observer) + 1;
                    Click((Button)editor.Controls["civilization.government"]); view.Tick(false);
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(dialog.IsVisible && dialog.Prompt == "Polity selection café %STRING0 ^", "government editor opens native government choices");
                    Reply(view, dialog, 5);
                    Require(dialog.Prompt.StartsWith("rates.overview café", StringComparison.Ordinal)
                        && dialog.Model!.Spec.Options![0].Label == "Native rates.apply", "government selection enters the authored rate report");
                    Reply(view, dialog, 5); Reply(view, dialog, 2);
                    Require(dialog.Prompt.Contains("hold=Native rates.science", StringComparison.Ordinal), "native hold labels preserve science hold semantics");
                    Reply(view, dialog, 2);
                    Require(dialog.Prompt.Contains("rate=Native rates.tax", StringComparison.Ordinal)
                        && dialog.Model!.Spec.Options![3].Label.EndsWith("percentage=30", StringComparison.Ordinal), "native percentage labels retain tenths as numeric replies");
                    var identity = dialog.Model!.Identity; string prompt = dialog.Prompt;
                    Require(Find(view, "single-player.save").IsEffectivelyEnabled, "native decision admits Save");
                    Click(Find(view, "single-player.save")); Require(saves == 1, "Save writes the nested rate draft");
                    var saved = NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(path));
                    var command = saved.PendingPlayerCommand!.Value;
                    FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
                    {
                        var resumedPresentation = new SinglePlayerDesktopPresentation();
                        using var resumedOwner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", resumedPresentation)
                        { FollowOnAttach = command };
                        using var resumedPainter = new MapPainter(atlas, fonts);
                        var resumedView = new SinglePlayerView(resumedOwner, resumedPresentation, resumedPainter, false);
                        var resumedWindow = new Window { Width = 1000, Height = 800, Content = resumedView }; resumedWindow.Show();
                        try
                        {
                            SessionPanel? resumedSession = null;
                            Dispatcher.UIThread.RunJobs(); resumedView.AttachAutomation((_, current) => { resumedSession = current; return null; }); resumedView.Activate();
                            var resumedDialog = resumedView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                            Require(resumedDialog.IsVisible && resumedDialog.Prompt == prompt && resumedDialog.Model!.Identity == identity,
                                "restoration retains the exact authored rate draft and private interaction identity");
                            var before = NativeWorldCodec.Encode(target.World, target.Process);
                            var random = target.GameplayRandom.Capture(); var cosmetic = target.PresentationRandom.Capture();
                            for (int i = 0; i < 3; ++i) resumedView.Tick(false);
                            Require(before.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)) && random == target.GameplayRandom.Capture()
                                && cosmetic == target.PresentationRandom.Capture(), "repaint does not repeat rate preview effects or randomness");
                            var rates = RateDisplay.Read(dialog.Model?.Spec);
                            Require(rates is { Menu: 2 } && RateDisplay.Read(resumedDialog.Model?.Spec) == rates,
                                "restored rate graphics retain draft, holds, government and preview");
                            resumedDialog.BringIntoView(); Dispatcher.UIThread.RunJobs();
                            using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                            { bitmap.Render(resumedView); bitmap.Save(Path.Combine(output, "native-rates-" + cancel + ".png"), PngBitmapEncoderOptions.Default); }
                            Reply(view, dialog, 3); Reply(resumedView, resumedDialog, 3);
                            if (cancel) { Click(dialog.Cancel); Click(resumedDialog.Cancel); view.Tick(false); resumedView.Tick(false); }
                            else { Reply(view, dialog, 1); Reply(resumedView, resumedDialog, 1); }
                            // The actual panel retains terminal receipts after the owner retires commands.
                            var original = session!.View.Command!; var completed = resumedSession!.View.Command!;
                            Require(original == completed && completed.Status == CommandStatus.Completed, "the government parent completes after rate Apply or Cancel");
                            Require(completed.Committed.Count(e => e.Name == "civilization.government") == 1
                                && completed.Committed.Count(e => e.Name == "civilization.rates") == (cancel ? 0 : 1), "government and accepted rate effects occur exactly once");
                            Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                                && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                                && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "restored rate completion matches uninterrupted world and both random streams");
                        }
                        finally { resumedWindow.Close(); }
                    });
                }
                finally { window.Close(); }
            });
        return checks;
        static void Reply(SinglePlayerView view, InteractionDialogView dialog, int value)
        { Click(dialog.Choices[value]); view.Tick(false); Dispatcher.UIThread.RunJobs(); }
    }
}
