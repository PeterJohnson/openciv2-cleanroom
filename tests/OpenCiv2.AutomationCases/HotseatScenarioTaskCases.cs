using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void HotseatScenarioOwner()
    {
        foreach (bool accepted in new[] { false, true })
        {
            string source = BranchSteps(default, "scenario.identity().recipients[2].participant")
                .Replace("civilization=4", "civilization=2", StringComparison.Ordinal);
            FoundationSuite.WithDeclaredHotseatScenario(source, (game, runtime) =>
            {
                var original = game.Player!.Identity; var client = game.BindDeclaredScenarioScript("task.main");
                int gold = runtime.World.Civilizations[2].Gold;
                using var task = new ScenarioStepTask(client, source, 7);
                for (int i = 0; i < 100 && game.PendingAccess is null; ++i)
                { game.AdvanceOne(); task.Tick(); Check(task.Status == ScriptStatus.Running, task.Error); }
                Check(game.PendingAccess?.Civilization.Value == 2);
                Check(game.AnswerAccess(game.PendingAccess!, true));
                var prompt = game.Decision!.Interaction!;
                Check(task.AtCheckpoint && runtime.World.Civilizations[2].Gold == gold + 5);
                if (accepted) { Check(game.Player!.Reply(prompt.Id, 0).Accepted); }
                task.Pause();
                var checkpoint = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(task.Detach()));
                var engine = game.CaptureNativeScenarioOwner();
                FoundationSuite.WithRestoredHotseatScenario(engine, (restored, target) =>
                {
                    Check(restored.Player is null && restored.Decision is null && !restored.AdvanceOne());
                    Check(restored.AnswerAccess(restored.PendingAccess!, true));
                    var lease = restored.RestoreDeclaredScenarioScript("task.main");
                    Check(lease.Identity == client.Identity && lease.SubmissionCursor == client.SubmissionCursor);
                    using var resumed = ScenarioStepTask.Restore(lease, source, 7, checkpoint);
                    resumed.Tick(); Check(resumed.Status == ScriptStatus.Paused);
                    if (!accepted) { Check(restored.Player!.Reply(prompt.Id, 0).Accepted); }
                    PumpHotseatScenarioOwner(restored, () => restored.CanSave && restored.Player!.Identity.Participant == original.Participant);
                    Check(target.World.Civilizations[2].Gold == gold + 5);
                    resumed.Resume();
                    for (int i = 0; i < 100 && resumed.Status == ScriptStatus.Running; ++i)
                    { restored.AdvanceOne(); resumed.Tick(); }
                    Check(resumed.Status == ScriptStatus.Completed, resumed.Error);
                    Check(target.World.Civilizations[2].Gold == gold + 18 && resumed.SubmittedCommands.Count == 3);
                    // Compare against uninterrupted execution through the same private return.
                    using var continued = ScenarioStepTask.Restore(client, source, 7, checkpoint);
                    if (!accepted) { Check(game.Player!.Reply(prompt.Id, 0).Accepted); }
                    PumpHotseatScenarioOwner(game, () => game.CanSave && game.Player!.Identity.Participant == original.Participant);
                    continued.Resume();
                    for (int i = 0; i < 100 && continued.Status == ScriptStatus.Running; ++i)
                    { game.AdvanceOne(); continued.Tick(); }
                    Check(continued.Status == ScriptStatus.Completed, continued.Error);
                    Check(continued.SubmittedCommands.Equals(resumed.SubmittedCommands));
                    Check(OpenCiv2.Formats.NativeWorldCodec.Encode(runtime.World, runtime.Process)
                        .SequenceEqual(OpenCiv2.Formats.NativeWorldCodec.Encode(target.World, target.Process)));
                    Check(runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                        && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture());
                    var complete = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(resumed.Detach()));
                    FoundationSuite.WithRestoredHotseatScenario(restored.CaptureNativeScenarioOwner(), (again, final) =>
                    {
                        Check(again.AnswerAccess(again.PendingAccess!, true));
                        using var terminal = ScenarioStepTask.Restore(again.RestoreDeclaredScenarioScript("task.main"), source, 7, complete);
                        terminal.Tick(); Check(terminal.Status == ScriptStatus.Completed && !again.AdvanceOne());
                        Check(final.World.Civilizations[2].Gold == gold + 18);
                    });
                });
            }, stateVersion: 7);
        }
    }

    private static void PumpHotseatScenarioOwner(HotseatGame game, Func<bool> done)
    {
        for (int i = 0; i < 100_000; ++i)
        {
            if (done()) { return; }
            if (game.PendingHandoff is { ReadyForReply: true } handoff)
            { game.AnswerHandoff(handoff, new(true, "")); continue; }
            if (game.PendingAccess is { } access)
            { Check(game.AnswerAccess(access, true, "")); continue; }
            if (game.Decision?.Interaction is { } decision)
            { Check(game.Player!.Reply(decision.Id, decision.Spec.DefaultChoice ?? decision.Spec.Choices[0]).Accepted); }
            Check(game.AdvanceOne(), game.Failure);
        }
        throw new InvalidOperationException("Hotseat scenario owner did not settle");
    }

    private static void HotseatScenarioTasks()
    {
        foreach (bool steps in new[] { false, true })
        {
            string source = steps ? BranchSteps(default, "scenario.identity().recipients[2].participant") : ScenarioPrefix + ScenarioChoice.Replace("recipients[1]", "recipients[2]", StringComparison.Ordinal) + """
                assert(r.outcome=='Accepted' and r.choice=='go')
                money(13)
                """;
            // This authored world has two live players; the single-player fixture's
            // civilization 4 target is absent here.
            source = source.Replace("civilization=4", "civilization=2", StringComparison.Ordinal)
                .Replace("items[5]", "items[3]", StringComparison.Ordinal);
            FoundationSuite.WithDeclaredHotseatScenario(source, (game, runtime) =>
            {
                var original = game.Player!.Identity;
                Check(original.Observer.Value == 1);
                var client = game.BindDeclaredScenarioScript("task.main"); var identity = client.Identity;
                Check(client.Grant.Recipients[1].Civilization.Value == 2);
                int before = runtime.World.Civilizations[2].Gold;
                ScriptTask? coroutine = null; ScenarioStepTask? step = null;
                if (steps) { step = new(client, source, 7); } else { coroutine = new(client, source); }
                ScriptStatus Status() => step?.Status ?? coroutine!.Status;
                void Tick() { if (step is not null) { step.Tick(); } else { coroutine!.Tick(); } }
                try
                {
                    for (int i = 0; i < 100 && game.PendingAccess is null; ++i)
                    { game.AdvanceOne(); Tick(); Check(Status() == ScriptStatus.Running, step?.Error ?? coroutine!.Error); }
                    Check(game.PendingAccess?.Civilization.Value == 2 && game.Player is null && game.Decision is null);
                    Check(runtime.World.Civilizations[2].Gold == before + 5 && client.Identity == identity);
                    step?.Pause(); coroutine?.Pause();
                    if (step is not null)
                    {
                        var saved = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(step.Detach()));
                        step.Dispose(); step = ScenarioStepTask.Restore(client, source, 7, saved);
                    }
                    for (int i = 0; i < 20; ++i) { Tick(); }
                    Check(Status() == ScriptStatus.Paused);
                    Check(game.AnswerAccess(game.PendingAccess!, true));
                    var recipient = game.Player!;
                    Check(recipient.Identity.Observer.Value == 2 && game.Decision!.Committed.Count == 0);
                    Check(recipient.Reply(game.Decision!.Interaction!.Id, 0).Accepted);
                    PumpHotseatScenarioOwner(game, () => game.CanSave && game.Player!.Identity.Observer == original.Observer);
                    Check(Status() == ScriptStatus.Paused && runtime.World.Civilizations[2].Gold == before + 5);
                    _ = game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
                    PumpHotseatScenarioOwner(game, () => game.CanSave && game.Player!.Identity.Observer != original.Observer);
                    Check(client.Identity == identity && !game.CanCaptureNativeOwner);
                    int afterHandoff = runtime.World.Civilizations[2].Gold;
                    step?.Resume(); coroutine?.Resume();
                    for (int i = 0; i < 100 && Status() == ScriptStatus.Running; ++i)
                    { game.AdvanceOne(); Tick(); }
                    Check(Status() == ScriptStatus.Completed, step?.Error ?? coroutine!.Error);
                    Check(runtime.World.Civilizations[2].Gold == afterHandoff + 13);
                    Check((step?.SubmittedCommands.Count ?? coroutine!.SubmittedCommands.Count) == 3);
                }
                finally { step?.Dispose(); coroutine?.Dispose(); }
            }, stateVersion: steps ? 7U : null);
        }
    }
}
