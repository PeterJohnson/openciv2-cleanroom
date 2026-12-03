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
    private static int TimedCouncilActions(AssetAtlas atlas, PinnedFonts fonts)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (int profile in new[] { 0, 1 })
            foreach (bool accepted in new[] { false, true })
                FoundationSuite.WithTimedCouncilOwner(profile, false, saved =>
                {
                    using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
                    var presentation = new SinglePlayerDesktopPresentation();
                    var state = new HotseatDesktopState(saved, new(saved.View.Cursor, null, null, null, null, false, null, false, false),
                        new(2, 0, 30, true, true, true, 100));
                    using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create },
                        presentation, "unused", _ => CoreSaveStatus.Success, () => { }, playWave: _ => { }, playMusic: _ => { });
                    using var painter = new MapPainter(atlas, fonts);
                    var view = new SinglePlayerView(owner, presentation, painter, false);
                    var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(owner.Player is null && !dialog.IsVisible, "restored timed council remains private before authentication");
                    owner.Answer(owner.Access!, true, "Secret"); view.Activate(); owner.MarkInstalled(); view.Tick(false);
                    var player = owner.Player!; int actor = player.Identity.Observer.Value;
                    var command = saved.PendingPlayerCommand!.Value; var pending = player.Result(command)!;
                    Require(dialog.IsVisible && pending.Interaction is not null, "authenticated timed council is restored before its deadline");
                    var stale = dialog.Choices[0]; var interaction = pending.Interaction!;
                    if (accepted)
                    {
                        Require(player.Reply(interaction.Id, profile == 0 ? 0 : 1).Accepted, "reply is accepted before expiry");
                        view.Activate(); // Refresh only; preserve the accepted reply in the queue.
                    }
                    var runtime = fixture.TargetRuntime;
                    var gameplay = runtime.GameplayRandom.Capture(); var random = runtime.PresentationRandom.Capture();
                    runtime.World.PlayerPhaseActive = false;
                    var expected = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    runtime.World.PlayerPhaseActive = true;
                    // Only Avalonia's actual timer runs here; no gameplay pump or explicit timer tick.
                    using (var stop = new CancellationTokenSource(1800)) Dispatcher.UIThread.MainLoop(stop.Token);
                    Require(!runtime.World.PlayerPhaseActive && !dialog.IsVisible, "native expiry ends the phase and withdraws council without a game pump");
                    Require(player.Result(command)!.Status == CommandStatus.Pending && player.Result(command)!.Interaction is null,
                        "expiry preserves one pending reply or cancellation");
                    Click(stale);
                    Require(!player.Reply(interaction.Id, interaction.Spec.Choices[0]).Accepted && !dialog.IsVisible, "expired council controls cannot submit another reply");
                    Require(expected.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                        && gameplay == runtime.GameplayRandom.Capture() && random == runtime.PresentationRandom.Capture(),
                        "expiry retains appraisal effects and consumes no gameplay or presentation choices");
                    var checkpoint = owner.CaptureNative();
                    Require(checkpoint.Timer.Seconds == 0 && !checkpoint.Timer.CallbackPending && checkpoint.Engine.PendingPlayerCommand == command,
                        "expired council remains a valid native checkpoint before pumping");
                    for (int i = 0; i < 8 && !player.Result(command)!.Status.Terminal(); ++i)
                        Require(owner.AdvanceOne(), "expired council continuation advances");
                    Require(player.Result(command)!.Status == (accepted && profile == 0 ? CommandStatus.Completed : CommandStatus.Cancelled),
                        "accepted Close completes; unanswered or re-opened category closes after expiry");
                    Require(player.Result(command)!.Committed.Equals(pending.Committed), "expiry does not repeat or roll back accepted appraisal effects");
                    for (int i = 0; i < 10000 && !(owner.CanCaptureNative && owner.Player!.Identity.Observer.Value != actor); ++i)
                    {
                        if (owner.Handoff is { ReadyForReply: true } handoff) owner.Answer(handoff, true, "");
                        else if (owner.Access is { } access) owner.Answer(access, true, "");
                        else Require(owner.AdvanceOne(), "expired council releases the next hotseat handoff");
                    }
                    Require(owner.Player is not null && owner.Player.Identity.Observer.Value != actor && !dialog.IsVisible,
                        "incoming human receives no outgoing council");
                    window.Close();
                });
        return checks;
    }
}
