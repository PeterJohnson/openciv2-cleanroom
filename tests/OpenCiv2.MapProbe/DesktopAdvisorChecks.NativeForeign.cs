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
    private static int NativeForeignActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (bool veto in new[] { false, true }) FoundationSuite.WithNativeForeignTextOwner((game, runtime, other) =>
        {
            string path = Path.Combine(output, "native-foreign-" + veto + ".oc2owner"); int saves = 0;
            int actor = game.Player.Identity.Observer.Value, gold = runtime.World.Civilizations[actor].Gold;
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
                Reply(view, dialog, veto ? 16 + other : other);
                Require(dialog.Prompt.StartsWith(veto ? "foreign-report.negotiation-denied" : "foreign-report.intelligence-heading", StringComparison.Ordinal), "native intelligence or scenario veto uses the selected text");
                var identity = dialog.Model!.Identity; string prompt = dialog.Prompt;
                var options = dialog.Model.Spec.Options;
                Require(Find(view, "single-player.save").IsEffectivelyEnabled, "native decision admits Save");
                Click(Find(view, "single-player.save")); Require(saves == 1, "Save writes the native private report boundary");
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
                            "restoration preserves the private report text, choices and interaction identity");
                        Require(veto || resumedDialog.EmbassyCities is not null || ForeignDisplay.Read(resumedDialog.Model?.Spec)?.Cities is { Count: 0 }, "restored embassy retains its presentation without reappraisal");
                        var before = NativeWorldCodec.Encode(target.World, target.Process); var random = target.GameplayRandom.Capture(); var cosmetic = target.PresentationRandom.Capture();
                        for (int i = 0; i < 3; ++i) resumedView.Tick(false);
                        Require(before.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)) && random == target.GameplayRandom.Capture() && cosmetic == target.PresentationRandom.Capture(),
                            "restored report repaint performs no additional appraisal or event effects");
                        resumedDialog.BringIntoView(); Dispatcher.UIThread.RunJobs();
                        using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
                        { bitmap.Render(resumedView); bitmap.Save(Path.Combine(output, "native-foreign-" + veto + ".png"), PngBitmapEncoderOptions.Default); }
                        int[] choices = veto ? [0] : [3, 101, 0, 0, 0, 8 + other, 6, -1];
                        foreach (int value in choices) { Reply(view, dialog, value); Reply(resumedView, resumedDialog, value); }
                        var original = session!.View.Command!; var completed = resumedSession!.View.Command!;
                        Require(original == completed && completed.Status == CommandStatus.Completed, "restored report navigation matches uninterrupted completion");
                        if (veto)
                            Require(target.World.Civilizations[actor].Gold == gold + 11 && !target.World.Civilizations[actor].Treaties[other].Contact && !target.World.Diplomacy.MeetingActive,
                                "the veto retains one event credit and starts no contact or meeting");
                        else
                            Require(target.World.Civilizations[actor].Attitude[other] == 82 && completed.Committed.Count(e => e.Name == "diplomacy.attitude.set") == 1,
                                "native report navigation applies the selected attitude once");
                        Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                            "restored report world and both random streams match uninterrupted execution");
                    }
                    finally { resumedWindow.Close(); }
                });
            }
            finally { window.Close(); }
        }, negotiationVeto: veto);
        return checks;
        static void Reply(SinglePlayerView view, InteractionDialogView dialog, int value)
        { Click(dialog.Choices[value]); view.Tick(false); Dispatcher.UIThread.RunJobs(); }
    }
}
