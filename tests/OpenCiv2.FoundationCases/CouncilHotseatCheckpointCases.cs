using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void WithHotseatCouncilOwner(int profile, Action<HotseatGame, SessionRuntime> run, byte[]? video = null)
    {
        if (profile == 0) { WithHotseatRateOwner(0, run); return; }
        using var f = new HotseatScenarioFixture(protect: false); var input = new CouncilInput();
        var selection = NativeHotseatSelection(f, [], configure: pack =>
        {
            if (video is not null) AttachCouncilVideo(pack, input, video);
            pack.Manifest["files"]!["council"]!["en"] = pack.Source("council.en.json", input.Document.ToJsonString());
            if (profile == 2) DeclareScenarioTask(pack, ScenarioTaskInput(pack, "scenario.wait()"));
        }) with
        { EnableScripts = profile == 2 };
        var game = StartNativeHotseat(f, selection).Game!;
        PumpHotseatOwner(game, () => game.CanSave);
        if (profile == 2) game.BindDeclaredScenarioScript("task.main");
        run(game, f.Runtime);
    }
    private static void CouncilHotseatCheckpoint()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool automation in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                    WithHotseatCouncilOwner(profile, (game, runtime) =>
                    {
                        int actor = game.Player!.Identity.Observer.Value;
                        runtime.World.Civilizations[actor].Government = Government.Monarchy;
                        runtime.World.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == actor ? "Secret" : ""));
                        var task = automation ? game.Bind(ControllerKind.Automation) : null; var client = task ?? game.Player;
                        OwnedList<ClientIdentity> players = new(task is null ? [] : [task.Identity]);
                        var command = client.Submit(new(LocalGameplaySession.Council, new([]))).Correlation.Command;
                        Equal(true, game.AdvanceOne());
                        if (profile != 0) HotseatRateReply(game, command, 1);
                        if (accepted) Equal(true, client.Reply(game.Decision!.Interaction!.Id, 0).Accepted);
                        var saved = CaptureHotseatRates(game, players); Equal(command, saved.PendingPlayerCommand);
                        Equal(automation, saved.HasPendingAutomationCommand);
                        if (task is not null) saved.ValidatePlayerTask(task.Identity, task.SubmissionCursor, 0, new([command]), command, false);
                        byte[] bytes = NativeHotseatOwnerStateCodec.Encode(saved);
                        Equal("OC2HOT11", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
                        saved = NativeHotseatOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeHotseatOwnerStateCodec.Encode(saved));
                        using var target = new HotseatNativeRestoreFixture();
                        var restored = target.Restore(saved, players, playWave: _ => { }, playMusic: _ => { }, scenarios: saved.ScenarioAuthorizations);
                        Equal(null, restored.Player); Equal(null, restored.Decision); Equal(false, restored.AdvanceOne());
                        Equal(false, restored.AnswerAccess(restored.PendingAccess!, true, "wrong"));
                        Equal(null, restored.Player); Equal(null, restored.Decision);
                        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true, "Secret"));
                        foreach (var player in players) restored.RestorePlayerBinding(player);
                        if (profile == 2) restored.RestoreDeclaredScenarioScript("task.main");
                        Equal(game.Decision, restored.Decision); SameNativeReplayWorld(runtime, target.Runtime);
                        if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                        else { HotseatRateReply(game, command, 0); HotseatRateReply(restored, command, 0); }
                        if (profile != 0) { HotseatRateReply(game, command, 5); HotseatRateReply(restored, command, 5); }
                        Equal(CommandStatus.Completed, restored.Player!.Result(command)!.Status);
                        Equal(game.Player!.Result(command), restored.Player.Result(command)); SameNativeReplayWorld(runtime, target.Runtime);
                    });
    }
    private static void CouncilHotseatQueuedCancel()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (bool started in new[] { false, true })
                WithHotseatCouncilOwner(profile, (game, runtime) =>
                {
                    var id = game.Player!.Submit(new(LocalGameplaySession.Council, new([]))).Correlation.Command;
                    if (started) Equal(true, game.AdvanceOne());
                    Equal(true, game.Player.Cancel(id).Accepted);
                    var bytes = NativeHotseatOwnerStateCodec.Encode(CaptureHotseatRates(game, new([])));
                    var saved = NativeHotseatOwnerStateCodec.Decode(bytes);
                    using var target = new HotseatNativeRestoreFixture();
                    var restored = target.Restore(saved, playWave: _ => { }, playMusic: _ => { }, scenarios: saved.ScenarioAuthorizations);
                    Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                    if (profile == 2) restored.RestoreDeclaredScenarioScript("task.main");
                    Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                    Equal(CommandStatus.Cancelled, restored.Player!.Result(id)!.Status);
                    Equal(game.Player.Result(id), restored.Player.Result(id)); SameNativeReplayWorld(runtime, target.Runtime);
                });
    }
}
