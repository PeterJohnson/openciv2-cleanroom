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
    private static int NativeResearchActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (int answer in new[] { -1, 1 })
            FoundationSuite.WithNativeResearchTextOwner((game, runtime, selected) =>
            {
                string path = Path.Combine(output, "native-research-" + answer + ".oc2owner");
                int saves = 0;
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
                    ((ComboBox)editor.Controls["scope"]).SelectedIndex = 2;
                    ((ComboBox)editor.Controls["technology.civilization"]).SelectedIndex = game.Editor.InspectCivilizations()!.Civilizations.ToList()
                        .FindIndex(c => c.Slot == selected);
                    Click((Button)editor.Controls["technology.research"]); view.Tick(false);
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(dialog.IsVisible && dialog.Prompt.StartsWith("research-navigation.forced-choice café", StringComparison.Ordinal), "research editor opens the selected native prompt");
                    Require(dialog.Choices.ContainsKey(-1) && !dialog.Cancel.IsVisible, "forced research preserves explicit None and required selection");
                    foreach (int value in new[] { 100, 200, 1002 }) Reply(view, dialog, value);
                    Require(dialog.Prompt == "research-navigation.help café %STRING0 ^"
                        && dialog.Model!.Spec.Options!.Select(o => o.Value).SequenceEqual(new[] { 0, 1 }), "native goals reach the retained unit/prerequisite Help choice");
                    Reply(view, dialog, 0);
                    Require(dialog.Prompt.Contains("research-information.combat café %STRING0 ^", StringComparison.Ordinal)
                        && dialog.Prompt.Contains("research-information.requires", StringComparison.Ordinal), "unit Help renders selected native rule facts");
                    var identity = dialog.Model!.Identity; string prompt = dialog.Prompt;
                    Require(Find(view, "single-player.save").IsEffectivelyEnabled, "native decision admits Save");
                    Click(Find(view, "single-player.save")); Require(saves == 1, "Save writes the nested research Help choice");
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
                                "restoration retains the exact native Help prompt and private interaction identity");
                            var before = NativeWorldCodec.Encode(target.World, target.Process);
                            var random = target.GameplayRandom.Capture(); var cosmetic = target.PresentationRandom.Capture();
                            for (int i = 0; i < 3; ++i) resumedView.Tick(false);
                            Require(before.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)) && random == target.GameplayRandom.Capture()
                                && cosmetic == target.PresentationRandom.Capture(), "repaint does not reroll the recommendation or change research state");
                            resumedDialog.BringIntoView(); Dispatcher.UIThread.RunJobs();
                            using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                            { bitmap.Render(resumedView); bitmap.Save(Path.Combine(output, "native-research-" + answer + ".png"), PngBitmapEncoderOptions.Default); }
                            foreach (int value in new[] { 0, 2, 0, answer })
                            { Reply(view, dialog, value); Reply(resumedView, resumedDialog, value); }
                            // The actual panels retain terminal receipts after command retirement.
                            var original = session!.View.Command!; var completed = resumedSession!.View.Command!;
                            Require(original == completed && completed.Status == CommandStatus.Completed, "restored Help navigation finishes the original research command");
                            Require(completed.Committed.Count(e => e.Name == "editor.research.selected") == 1
                                && target.World.Civilizations[selected.Value].Researching == answer
                                && target.World.Civilizations[selected.Value].ResearchProgress == 123,
                                "research or None is applied once without losing accumulated progress");
                            Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                                && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                                && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "restored research completion matches uninterrupted world and both random streams");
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
