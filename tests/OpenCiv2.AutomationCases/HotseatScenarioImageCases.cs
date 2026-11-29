using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void HotseatScenarioImageFlow()
    {
        foreach (bool accepted in new[] { false, true })
        {
            string source = BranchSteps(default, "scenario.identity().recipients[2].participant")
                .Replace("civilization=4", "civilization=2", StringComparison.Ordinal);
            FoundationSuite.WithDeclaredHotseatScenario(source, (game, runtime) =>
            {
                var original = game.Player!.Identity; int gold = runtime.World.Civilizations[2].Gold;
                using var tasks = new HotseatScenarioTasks(game, (text, limits, profile) => new LuaMachine(text, limits, profile));
                var ready = tasks.Capture(null, false); var initial = game.CaptureNativeScenarioOwner();
                var readyBytes = HotseatScenarioCheckpointCodec.Encode(ready, initial);
                Check(!HotseatScenarioCheckpointCodec.Decode(readyBytes, initial).Started);
                for (int i = 0; i < 100 && game.PendingAccess is null; ++i) { game.AdvanceOne(); tasks.Tick(); }
                Check(game.PendingAccess is not null && runtime.World.Civilizations[2].Gold == gold + 5);
                Check(game.AnswerAccess(game.PendingAccess!, true)); tasks.TogglePause();
                if (accepted) { Check(game.Player!.Reply(game.Decision!.Interaction!.Id, 0).Accepted); }
                var engine = game.CaptureNativeScenarioOwner(); var checkpoint = tasks.Capture(null, true);
                byte[] image = HotseatScenarioCheckpointCodec.Encode(checkpoint, engine);
                checkpoint = HotseatScenarioCheckpointCodec.Decode(image, engine);
                Check(image.SequenceEqual(HotseatScenarioCheckpointCodec.Encode(checkpoint, engine)));
                HotseatImageReject(() => HotseatScenarioCheckpointCodec.Encode(checkpoint with { Tasks = new([]) }, engine));
                HotseatImageReject(() => HotseatScenarioCheckpointCodec.Encode(checkpoint with { Started = false }, engine));
                var item = checkpoint.Tasks[0];
                HotseatImageReject(() => HotseatScenarioCheckpointCodec.Encode(checkpoint with { Tasks = new([item with { State = item.State with { StateVersion = 8 } }]) }, engine));
                HotseatImageReject(() => HotseatScenarioCheckpointCodec.Encode(checkpoint with { Tasks = new([item with { State = item.State with { SubmissionCursor = 0 } }]) }, engine));
                FoundationSuite.WithRestoredHotseatScenario(engine, (restored, target) =>
                {
                    Check(restored.AnswerAccess(restored.PendingAccess!, true));
                    int machines = 0;
                    using var resumed = global::HotseatScenarioTasks.Restore(restored, checkpoint, (text, limits, profile) =>
                    { ++machines; return new LuaMachine(text, limits, profile); });
                    resumed.Tick(); Check(machines == 0 && resumed.Paused);
                    if (!accepted) { Check(restored.Player!.Reply(restored.Decision!.Interaction!.Id, 0).Accepted); }
                    PumpHotseatScenarioOwner(restored, () => restored.CanSave && restored.Player!.Identity.Participant == original.Participant);
                    Check(target.World.Civilizations[2].Gold == gold + 5); resumed.TogglePause();
                    for (int i = 0; i < 100 && resumed.Active; ++i) { restored.AdvanceOne(); resumed.Tick(); }
                    Check(resumed.Status == "Completed" && target.World.Civilizations[2].Gold == gold + 18);
                    var complete = resumed.Capture(null, false); var final = restored.CaptureNativeScenarioOwner();
                    HotseatScenarioCheckpointCodec.Decode(HotseatScenarioCheckpointCodec.Encode(complete, final), final);
                    image[^1] ^= 1; HotseatImageReject(() => HotseatScenarioCheckpointCodec.Decode(image, engine));
                });
            }, stateVersion: 7);
        }
    }
    private static void HotseatScenarioImageRates()
    {
        foreach (bool accepted in new[] { false, true })
            FoundationSuite.WithDeclaredHotseatScenario("return function(s) if not s.data.ready then return {next='finish',data={ready=true}} end return {done=true,data={finished=true}} end", (game, _) =>
            {
                using var tasks = new HotseatScenarioTasks(game, (text, limits, profile) => new LuaMachine(text, limits, profile));
                for (int i = 0; i < 20 && (i == 0 || !tasks.AtCheckpoint); ++i) tasks.Tick();
                tasks.TogglePause(); Check(tasks.AtCheckpoint && tasks.Paused, "Expected paused checkpoint: " + tasks.Status);
                var command = game.Player!.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                Check(game.AdvanceOne());
                if (accepted) Check(game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 5).Accepted);
                var engine = game.CaptureNativeScenarioOwner();
                Check(engine.PendingPlayerCommand == command && !engine.HasPendingAutomationCommand);
                var saved = HotseatScenarioCheckpointCodec.Decode(HotseatScenarioCheckpointCodec.Encode(tasks.Capture(null, true), engine), engine);
                Check(saved.Players is null);
                FoundationSuite.WithRestoredHotseatScenario(engine, (restored, _) =>
                {
                    Check(restored.AnswerAccess(restored.PendingAccess!, true));
                    int machines = 0;
                    using var resumed = global::HotseatScenarioTasks.Restore(restored, saved, (text, limits, profile) =>
                    { ++machines; return new LuaMachine(text, limits, profile); });
                    resumed.Tick(); Check(machines == 0 && resumed.Paused);
                    if (accepted) Check(restored.AdvanceOne());
                    Check(restored.Player!.Result(command)!.Interaction is not null);
                    Check(restored.Player.Cancel(command).Accepted && restored.AdvanceOne());
                    Check(restored.Player.Result(command)!.Status == CommandStatus.Cancelled);
                    PumpHotseatScenarioOwner(restored, () => restored.CanSave);
                    resumed.TogglePause();
                    for (int i = 0; i < 20 && resumed.Active; ++i) { restored.AdvanceOne(); resumed.Tick(); }
                    Check(resumed.Status == "Completed" && machines == 1);
                });
            }, stateVersion: 7);
    }
    private static void HotseatScenarioImageLifecycle()
    {
        const string playerSource = "return function(s) return {done=true,data={finished=true}} end";
        FoundationSuite.WithDeclaredHotseatScenario("return function(s) return {done=true,data={finished=true}} end", (game, _) =>
        {
            var player = game.Bind(ControllerKind.Automation);
            using var step = new PlayerStepTask(player, playerSource, 1); step.Pause();
            using var tasks = new HotseatScenarioTasks(game, (text, limits, profile) => new LuaMachine(text, limits, profile));
            var players = new HotseatPlayerCheckpoint(new("player.lua", playerSource, 1), new([SavedSeat(step)]));
            var engine = game.CaptureNativeScenarioOwner(new OwnedList<ClientIdentity>([player.Identity]));
            var ready = tasks.Capture(players, true);
            var bytes = HotseatScenarioCheckpointCodec.Encode(ready, engine);
            var saved = HotseatScenarioCheckpointCodec.Decode(bytes, engine);
            HotseatImageReject(() => HotseatScenarioCheckpointCodec.Encode(saved with { Players = null }, engine));
            HotseatImageReject(() => HotseatScenarioCheckpointCodec.Encode(saved with { Next = 1 }, engine));
            FoundationSuite.WithRestoredHotseatScenario(engine, (restored, _) =>
            {
                Check(restored.AnswerAccess(restored.PendingAccess!, true));
                var client = restored.RestorePlayerBinding(player.Identity);
                using var resumedPlayer = PlayerStepTask.Restore(client, playerSource, 1, saved.Players!.Seats[0].Task!);
                int machines = 0;
                using var resumed = global::HotseatScenarioTasks.Restore(restored, saved, (text, limits, profile) =>
                { ++machines; return new LuaMachine(text, limits, profile); });
                Check(resumed.Status == "Ready" && machines == 0 && resumedPlayer.Status == ScriptStatus.Paused);
                resumed.Tick(); Check(machines == 1 && !resumed.AtCheckpoint);
                HotseatImageReject(() => resumed.Capture(saved.Players, true));
                for (int i = 0; i < 20 && resumed.Active; ++i) { resumed.Tick(); }
                Check(resumed.Status == "Completed" && resumedPlayer.Status == ScriptStatus.Paused);
                var next = restored.CaptureNativeScenarioOwner(new OwnedList<ClientIdentity>([client.Identity]));
                var mixed = resumed.Capture(saved.Players, false);
                HotseatScenarioCheckpointCodec.Decode(HotseatScenarioCheckpointCodec.Encode(mixed, next), next);
                resumedPlayer.Resume(); resumedPlayer.Tick(); resumedPlayer.Tick();
                Check(resumedPlayer.Status == ScriptStatus.Completed);
            });
        }, stateVersion: 7);
        FoundationSuite.WithDeclaredHotseatScenario("scenario.wait()", (game, _) =>
        {
            using var tasks = new HotseatScenarioTasks(game, (text, limits, profile) => new LuaMachine(text, limits, profile));
            tasks.Tick(); Check(!tasks.AtCheckpoint);
            HotseatImageReject(() => tasks.Capture(null, false));
            tasks.Cancel(); Check(tasks.Cancelled);
        });
    }
}
