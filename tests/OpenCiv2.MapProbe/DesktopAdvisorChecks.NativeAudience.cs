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
    private static int NativeAudienceActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeAudienceTextOwner((game, runtime, other) =>
        {
            string path = Path.Combine(output, "native-audience.oc2owner"); int saves = 0;
            int actor = game.Player.Identity.Observer.Value;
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
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show();
            try
            {
                SessionPanel? session = null;
                Dispatcher.UIThread.RunJobs(); view.AttachAutomation((_, current) => { session = current; return null; }); view.Activate();
                Click(Find(view, "single-player." + SinglePlayerSession.Foreign)); view.Tick(false); Dispatcher.UIThread.RunJobs();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                Require(dialog.IsVisible && dialog.Prompt.StartsWith("foreign-report.heading café", StringComparison.Ordinal), "toolbar opens the selected native Foreign Minister");
                Reply(view, dialog, 16 + other);
                for (int i = 0; i < 100 && !dialog.Prompt.StartsWith("audience.conversation", StringComparison.Ordinal); ++i)
                {
                    Require(dialog.IsVisible, "contact retains a private audience decision");
                    Reply(view, dialog, dialog.Choices.ContainsKey(0) ? 0 : dialog.Choices.Keys.First());
                }
                Require(dialog.Prompt.StartsWith("audience.conversation", StringComparison.Ordinal), "Contact reaches the native conversation");
                Reply(view, dialog, 8); Reply(view, dialog, 2);
                Require(dialog.Prompt.StartsWith("audience.gift-gold", StringComparison.Ordinal)
                    && dialog.Model!.Spec.Options!.Any(o => o.Label.Contains("audience.gold-amount", StringComparison.Ordinal)), "gift choices use native labels and Core amounts");
                var identity = dialog.Model!.Identity; string prompt = dialog.Prompt;
                var options = dialog.Model.Spec.Options;
                Require(!game.Player.Reply(identity.Interaction, int.MaxValue).Accepted, "A gift outside the offered amounts is rejected");
                view.Tick(false);
                Require(dialog.Model?.Identity == identity && runtime.World.Civilizations[actor].Gold == 200 && runtime.World.Civilizations[other].Gold == 300, "Invalid gift retains the private decision and both balances");
                Require(Find(view, "single-player.save").IsEffectivelyEnabled, "native decision admits Save");
                Click(Find(view, "single-player.save")); Require(saves == 1, "Save writes the native private gift boundary");
                var saved = NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(path)); var command = saved.PendingPlayerCommand!.Value;
                FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
                {
                    var resumedPresentation = new SinglePlayerDesktopPresentation();
                    using var resumedOwner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", resumedPresentation) { FollowOnAttach = command };
                    using var resumedPainter = new MapPainter(atlas, fonts);
                    var resumedView = new SinglePlayerView(resumedOwner, resumedPresentation, resumedPainter, false);
                    var resumedWindow = new Window { Width = 1100, Height = 850, Content = resumedView }; resumedWindow.Show();
                    try
                    {
                        SessionPanel? resumedSession = null;
                        Dispatcher.UIThread.RunJobs(); resumedView.AttachAutomation((_, current) => { resumedSession = current; return null; }); resumedView.Activate();
                        var resumedDialog = resumedView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(resumedDialog.IsVisible && resumedDialog.Prompt == prompt && resumedDialog.Model!.Identity == identity && resumedDialog.Model.Spec.Options!.SequenceEqual(options!),
                            "restoration preserves the private gift text, choices and interaction identity");
                        Require(AudienceDisplay.Read(resumedDialog.Model?.Spec) is { Nation: "Cedar Union", Heading: "Offer a gift" }, "restoration identifies the gift recipient");
                        var before = NativeWorldCodec.Encode(target.World, target.Process); var random = target.GameplayRandom.Capture(); var cosmetic = target.PresentationRandom.Capture();
                        for (int i = 0; i < 3; ++i) resumedView.Tick(false);
                        Require(before.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)) && random == target.GameplayRandom.Capture() && cosmetic == target.PresentationRandom.Capture(),
                            "restored audience repaint performs no additional appraisal or event effects");
                        resumedDialog.BringIntoView(); Dispatcher.UIThread.RunJobs();
                        using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
                        { bitmap.Render(resumedView); bitmap.Save(Path.Combine(output, "native-audience.png"), PngBitmapEncoderOptions.Default); }
                        foreach (int value in new[] { 50, 0 }) { Reply(view, dialog, value); Reply(resumedView, resumedDialog, value); }
                        var original = session!.View.Command!; var completed = resumedSession!.View.Command!;
                        Require(original == completed && completed.Status == CommandStatus.Completed, "restored gift matches uninterrupted completion");
                        Require(target.World.Civilizations[actor].Gold == 150 && target.World.Civilizations[other].Gold == 350
                            && !target.World.Diplomacy.MeetingActive && !target.World.Diplomacy.AiMeetingActive, "restored gift transfers 50 gold once and closes the meeting");
                        Require(restored.Game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("audience.gift-notice-accept", StringComparison.Ordinal)) == 1,
                            "restored gift publishes exactly one native acceptance notice");
                        Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                            "restored audience world and both random streams match uninterrupted execution");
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
