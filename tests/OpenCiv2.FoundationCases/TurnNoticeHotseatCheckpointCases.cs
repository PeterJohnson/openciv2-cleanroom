using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void TurnNoticeCheckpointHotseat()
    {
        foreach (int profile in new[] { 0, 1, 2 })
            foreach (int boundary in new[] { 0, 1, 2 })
                foreach (bool accepted in new[] { false, true })
                    WithHotseatCouncilOwner(profile, (game, runtime) =>
                    {
                        runtime.World.Multiplayer.Saved.TurnTimeLimit = 2000;
                        runtime.World.Globals.Turn = 51; runtime.World.Globals.GameOptions.Council = true;
                        runtime.World.Globals.GameOptions.Tutorial = false;
                        for (int c = 0; c < 8; ++c) runtime.World.Civilizations[c].Government = Government.Monarchy;
                        game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
                        PumpHotseatOwner(game, () => game.Decision?.Interaction?.Spec.Prompt.Contains("Consult your advisors?", StringComparison.Ordinal) == true);
                        var command = game.Decision!.Correlation.Command;
                        if (boundary > 0) HotseatRateReply(game, command, 0);
                        if (boundary > 1 && profile != 0) HotseatRateReply(game, command, 1);
                        int choice = boundary == 0 ? 0 : profile == 0 ? 0 : 5;
                        var prompt = game.Decision!.Interaction!;
                        if (accepted) Equal(true, game.Player!.Reply(prompt.Id, choice).Accepted);
                        Equal(true, game.ScenarioScriptsEnabled ? game.CanCaptureNativeScenarioOwner : game.CanCaptureNativeOwner);
                        var saved = CaptureHotseatRates(game, new([]));
                        var bytes = NativeHotseatOwnerStateCodec.Encode(saved);
                        Equal("OC2HOT12", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
                        saved = NativeHotseatOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeHotseatOwnerStateCodec.Encode(saved));
                        using var target = new HotseatNativeRestoreFixture();
                        var restored = target.Restore(saved, playWave: _ => { }, playMusic: _ => { }, scenarios: saved.ScenarioAuthorizations);
                        Equal(null, restored.Player); Equal(null, restored.Decision); Equal(false, restored.AdvanceOne());
                        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                        if (profile == 2) restored.RestoreDeclaredScenarioScript("task.main");
                        Equal(game.Decision, restored.Decision); SameNativeReplayWorld(runtime, target.Runtime); Equal(0, target.Starts);
                        if (boundary > 0 && !accepted)
                        {
                            Equal(profile == 0 ? 0 : 1, game.ReadCouncil(command, prompt.Id)!.Chapters.Count);
                            Equal(game.ReadCouncil(command, prompt.Id)!.Chapters, restored.ReadCouncil(command, prompt.Id)!.Chapters);
                        }
                        if (accepted) { game.AdvanceOne(); restored.AdvanceOne(); }
                        else { HotseatRateReply(game, command, choice); HotseatRateReply(restored, command, choice); }
                        Equal(game.Decision, restored.Decision); SameNativeReplayWorld(runtime, target.Runtime);
                        if (boundary == 0) { HotseatRateReply(game, command, profile == 0 ? 0 : 5); HotseatRateReply(restored, command, profile == 0 ? 0 : 5); }
                        PumpHotseatOwner(game, () => game.CanSave); PumpHotseatOwner(restored, () => restored.CanSave);
                        SameNativeReplayWorld(runtime, target.Runtime);
                        Equal(game.Player!.Identity.Observer, restored.Player!.Identity.Observer); Equal(1, target.Starts);
                    });
    }
}
