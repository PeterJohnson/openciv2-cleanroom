using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeResearchCompletionActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeResearchCompletionTextOwner((game, runtime, selected) =>
        {
            var rules = runtime.Process.Rules.Definitions;
            rules.Units[UnitTypeIds.Engineers] = rules.Units[UnitTypeIds.Engineers] with { Prerequisite = (AdvanceReference)54 };
            rules.Units[2] = rules.Units[2] with { ObsoleteBy = (AdvanceReference)54 };
            string path = Path.Combine(output, "native-research-completion.oc2owner"); int saves = 0;
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No classic save"), path, presentation);
            owner.ConfigureNativeContentSave(path, state =>
            {
                File.WriteAllBytes(path, NativeScenarioOwnerStateCodec.Encode(state));
                ++saves;
                return CoreSaveStatus.Success;
            });
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, iconAtlas: atlas);
            var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
            try
            {
                SessionPanel? session = null;
                Dispatcher.UIThread.RunJobs(); view.AttachAutomation((_, current) => { session = current; return null; }); view.Activate();
                Click(Find(view, "single-player.editor"));
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                ((ComboBox)editor.Controls["scope"]).SelectedIndex = 2;
                ((ComboBox)editor.Controls["technology.civilization"]).SelectedIndex = game.Editor.InspectCivilizations()!.Civilizations.ToList().FindIndex(c => c.Slot == selected);
                Click((Button)editor.Controls["technology.complete-research"]); view.Tick(false); Dispatcher.UIThread.RunJobs();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                Require(dialog.IsVisible && dialog.Prompt == "Choose the next advance.", "completion reaches its next-research choice");
                string expected = game.Player.ObserveNotices()!.Items.Single(n => n.Text.StartsWith("research-information.completed", StringComparison.Ordinal)).Text;
                Require(view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(expected, StringComparison.Ordinal) == true), "Messages displays the authored completion notice");
                Require(game.Player.ObserveNotices()!.Items.Any(n => n.Text.StartsWith("research-information.advice", StringComparison.Ordinal)), "the retained recommendation uses native advice");
                var messages = game.Player.ObserveNotices()!.Items.Select(AdvanceDisplay.Read).OfType<AdvanceDisplay>().ToArray();
                Require(messages.Any(m => m is { Subject: "Research completed", Advance: 54, Art: not null }) &&
                    messages.Any(m => m is { Subject: "New ability", Advance: 54 }), "completion and terrain transformation share the discovered topic");
                var card = dialog.GetLogicalDescendants().OfType<AdvanceCard>().Single();
                Click(card.Help); Dispatcher.UIThread.RunJobs();
                Require(card.Details.IsVisible && card.Info.Reference.Contains("Makes obsolete: ", StringComparison.Ordinal)
                    && card.Info.Reference.Contains(RuleText.Display(rules.Units[UnitTypeIds.Engineers].Identity.Name), StringComparison.Ordinal),
                    "discovery Help shows unlocks and obsolete units");
                using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, "discovery.png"), PngBitmapEncoderOptions.Default); }
                Click(card.Help);
                Require(!card.Details.IsVisible && dialog.Prompt == "Choose the next advance.", "Help returns to the original decision");
                var identity = dialog.Model!.Identity; string prompt = dialog.Prompt;
                Require(Find(view, "single-player.save").IsEffectivelyEnabled, "native decision admits Save");
                Click(Find(view, "single-player.save")); Require(saves == 1, "Save retains completed research and its next choice");
                var saved = NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(path)); var command = saved.PendingPlayerCommand!.Value;
                FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
                {
                    var resumedPresentation = new SinglePlayerDesktopPresentation();
                    using var resumedOwner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", resumedPresentation) { FollowOnAttach = command };
                    using var resumedPainter = new MapPainter(atlas, fonts);
                    var resumedView = new SinglePlayerView(resumedOwner, resumedPresentation, resumedPainter, false, iconAtlas: atlas);
                    var resumedWindow = new Window { Width = 1000, Height = 800, Content = resumedView }; resumedWindow.Show();
                    try
                    {
                        SessionPanel? resumedSession = null;
                        Dispatcher.UIThread.RunJobs(); resumedView.AttachAutomation((_, current) => { resumedSession = current; return null; }); resumedView.Activate();
                        var resumedDialog = resumedView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(resumedDialog.IsVisible && resumedDialog.Prompt == prompt && resumedDialog.Model!.Identity == identity, "restored completion retains its exact next-research choice");
                        Require(restored.Game.Player.ObserveNotices() == game.Player.ObserveNotices(), "restoration retains completion and advice once");
                        Require(resumedView.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(expected, StringComparison.Ordinal) == true), "restored Messages displays the saved authored completion");
                        var before = NativeWorldCodec.Encode(target.World, target.Process); var random = target.GameplayRandom.Capture(); var cosmetic = target.PresentationRandom.Capture();
                        for (int i = 0; i < 3; ++i) resumedView.Tick(false);
                        Require(before.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)) && random == target.GameplayRandom.Capture()
                            && cosmetic == target.PresentationRandom.Capture(), "restored notice repaint changes neither state nor random streams");
                        resumedDialog.BringIntoView(); Dispatcher.UIThread.RunJobs();
                        using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                        { bitmap.Render(resumedView); bitmap.Save(Path.Combine(output, "native-research-completion.png"), PngBitmapEncoderOptions.Default); }
                        for (int i = 0; i < 8 && resumedDialog.IsVisible; ++i)
                        {
                            int value = resumedDialog.Model!.Spec.Choices.First(c => c < 100);
                            Click(dialog.Choices[value]); view.Tick(false); Click(resumedDialog.Choices[value]); resumedView.Tick(false); Dispatcher.UIThread.RunJobs();
                        }
                        var original = session!.View.Command!; var completed = resumedSession!.View.Command!;
                        Require(original == completed && completed.Status == CommandStatus.Completed, "restored completion matches uninterrupted command result");
                        Require(target.World.Civilizations[selected.Value].Advances.Contains(54) && target.World.Civilizations[selected.Value].NumAdvances == 1
                            && completed.Committed.Count(e => e.Name == "editor.research.completed") == 1, "the discovery and terminal completion occur once");
                        Require(restored.Game.Player.ObserveNotices() == game.Player.ObserveNotices()
                            && restored.Game.Player.ObserveNotices()!.Items.Count(n => n.Text == expected) == 1, "completion never duplicates saved notices");
                        Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                            "restored research completion matches uninterrupted world and both random streams");
                    }
                    finally { resumedWindow.Close(); }
                });
            }
            finally { window.Close(); }
        });
        return checks;
    }
}
