using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static void WithTimedCouncilOwner(int profile, bool accepted, Action<NativeHotseatOwnerState> run, byte[]? video = null)
        => WithHotseatCouncilOwner(profile, (game, runtime) =>
        {
            int actor = game.Player!.Identity.Observer.Value;
            runtime.World.Civilizations[actor].Government = Government.Monarchy;
            runtime.World.Multiplayer.Saved.TurnTimeLimit = 2000;
            runtime.World.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == actor ? "Secret" : ""));
            var command = game.Player.Submit(new(LocalGameplaySession.Council, new([]))).Correlation.Command;
            Equal(true, game.AdvanceOne());
            if (accepted) Equal(true, game.Player.Reply(game.Decision!.Interaction!.Id, profile == 0 ? 0 : 1).Accepted);
            run(CaptureHotseatRates(game, new([])));
        }, video);

    private static void CouncilTurnExpiry()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool accepted in new[] { false, true })
                WithTimedCouncilOwner(profile, accepted, saved =>
                {
                    using var fixture = new HotseatNativeRestoreFixture();
                    var game = fixture.Restore(saved, playWave: _ => { }, playMusic: _ => { }, scenarios: saved.ScenarioAuthorizations);
                    Equal(false, game.CloseExpiredCouncil());
                    Equal(true, game.AnswerAccess(game.PendingAccess!, true, "Secret"));
                    if (profile == 2) game.RestoreDeclaredScenarioScript("task.main");
                    var player = game.Player!; var command = saved.PendingPlayerCommand!.Value;
                    Equal(false, game.CloseExpiredCouncil());
                    fixture.Runtime.World.PlayerPhaseActive = false;
                    var committed = player.Result(command)!.Committed;
                    if (accepted)
                    {
                        Equal(false, game.CloseExpiredCouncil()); // Keep the accepted reply ahead of expiry.
                        Equal(true, game.AdvanceOne());
                        if (profile == 0)
                        { Equal(CommandStatus.Completed, player.Result(command)!.Status); Equal(false, game.CloseExpiredCouncil()); return; }
                        Equal(true, player.Result(command)!.Interaction!.Spec.Prompt.Contains("Science", StringComparison.Ordinal));
                    }
                    var stale = player.Result(command)!.Interaction!;
                    var world = NativeWorldCodec.Encode(fixture.Runtime.World, fixture.Runtime.Process);
                    var gameplay = fixture.Runtime.GameplayRandom.Capture(); var presentation = fixture.Runtime.PresentationRandom.Capture();
                    Equal(true, game.CloseExpiredCouncil()); Equal(false, game.CloseExpiredCouncil());
                    Equal(CommandStatus.Pending, player.Result(command)!.Status); Equal(null, player.Result(command)!.Interaction);
                    Equal(false, player.Reply(stale.Id, stale.Spec.Choices[0]).Accepted);
                    var checkpoint = NativeHotseatOwnerStateCodec.Decode(NativeHotseatOwnerStateCodec.Encode(CaptureHotseatRates(game, new([]))));
                    using var target = new HotseatNativeRestoreFixture();
                    var resumed = target.Restore(checkpoint, playWave: _ => { }, playMusic: _ => { }, scenarios: checkpoint.ScenarioAuthorizations);
                    Equal(null, resumed.Player); Equal(false, resumed.CloseExpiredCouncil());
                    Equal(true, resumed.AnswerAccess(resumed.PendingAccess!, true, "Secret"));
                    if (profile == 2) resumed.RestoreDeclaredScenarioScript("task.main");
                    Equal(true, game.AdvanceOne()); Equal(true, resumed.AdvanceOne());
                    Equal(CommandStatus.Cancelled, player.Result(command)!.Status);
                    Equal(player.Result(command), resumed.Player!.Result(command)); Equal(committed, player.Result(command)!.Committed);
                    BytesEqual(world, NativeWorldCodec.Encode(fixture.Runtime.World, fixture.Runtime.Process));
                    Equal(gameplay, fixture.Runtime.GameplayRandom.Capture()); Equal(presentation, fixture.Runtime.PresentationRandom.Capture());
                    SameNativeReplayWorld(fixture.Runtime, target.Runtime);
                });
    }
}
