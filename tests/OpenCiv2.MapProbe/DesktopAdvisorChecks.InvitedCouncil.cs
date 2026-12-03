using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int InvitedCouncilActions(AssetAtlas atlas, PinnedFonts fonts)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        foreach (bool native in new[] { false, true })
            foreach (int boundary in new[] { 0, 1, 2 })
                FoundationSuite.WithInvitedCouncil(native, boundary, (game, _) =>
                    FoundationSuite.RestoreInvitedCouncil(game, native, (restored, runtime, command) =>
                    {
                        var presentation = new SinglePlayerDesktopPresentation();
                        using var owner = new SinglePlayerDesktopGame(restored, () => CoreSaveStatus.Success, "unused", presentation)
                        { FollowOnAttach = command };
                        using var painter = new MapPainter(atlas, fonts);
                        var view = new SinglePlayerView(owner, presentation, painter, false);
                        var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show();
                        Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                        var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        var pending = restored.Player.Result(command)!;
                        Require(dialog.IsVisible && dialog.Prompt == pending.Interaction!.Spec.Prompt, "restored turn notice is followed by the actual view");
                        ulong cursor = restored.Player.SubmissionCursor;
                        if (boundary == 0)
                        {
                            Require(dialog.Prompt.Contains("Consult your advisors?", StringComparison.Ordinal), "invitation remains a distinct saved choice");
                            Click(dialog.Choices[0]); view.Tick(false);
                            Require(dialog.Prompt.Contains(native ? "Literal ^ %STRING0 世界" : "Treasury:", StringComparison.Ordinal), "accepting restored invitation opens the proper council");
                        }
                        byte[] world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                        var random = runtime.PresentationRandom.Capture();
                        if (native)
                        {
                            Click(dialog.Choices[1]); view.Tick(false);
                            Require(dialog.Prompt.Contains("Science", StringComparison.Ordinal), "invited council retains category navigation after restore");
                        }
                        Require(world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.PresentationRandom.Capture(), "restored navigation does not repeat appraisal");
                        Click(dialog.Choices[native ? 5 : 0]); view.Tick(false);
                        Require(!dialog.IsVisible && restored.NeedsInput, "closing restored invited council reaches human input");
                        Require(cursor == restored.Player.SubmissionCursor, "replies retain the original round command");
                        window.Close();
                    }));
        return checks;
    }
}
