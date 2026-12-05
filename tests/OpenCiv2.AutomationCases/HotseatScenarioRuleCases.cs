using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static string HotseatRuleSteps(bool fail) => $$"""
        assert(game==nil and ui==nil and scenario.command==nil)
        return function(s)
          assert(s.version=='7')
          local function command(next, text, data) return {next=next,command=text,data=data or s.data} end
          if s.phase=='start' then
            local foreign=false
            for _,u in ipairs(scenario.units_page().items) do if u.owner==2 then foreign=true end end
            assert(foreign and scenario.variables_page().items[1].value==false)
            return command('phase','scenario.set-boolean name=campaign.open value=true',{prefix=true})
          end
          assert(s.previous.status=='Completed')
          if s.phase=='phase' then
            return command('radio','scenario.set-integer name=campaign.phase value=2')
          elseif s.phase=='radio' then
            return command('award','scenario.give-technology civilization=1 advance={{AdvanceIds.Radio}}')
          elseif s.phase=='award' then
            return command('choice','scenario.change-money civilization=1 amount=13')
          elseif s.phase=='choice' then
            assert(scenario.variables_page().items[1].value==true and s.data.prefix)
            local recipient=scenario.identity().recipients[2].participant
            local spec=[[{\"version\":1,\"kind\":\"choose\",\"prompt\":\"Rule branch 世界\",\"options\":[{\"id\":\"keep\",\"label\":\"Keep\"},{\"id\":\"revoke\",\"label\":\"Revoke\"}]}]]
            return command('branch','scenario.dialog recipient='..recipient..' spec="'..spec..'"')
          elseif s.phase=='branch' then
            assert(s.previous.result.outcome=='Accepted' and s.data.prefix)
            local keep=s.previous.result.choice=='keep'
            return command('phase-after','scenario.set-boolean name=campaign.open value='..tostring(keep),{keep=keep})
          elseif s.phase=='phase-after' then
            return command('award-after','scenario.set-integer name=campaign.phase value='..(s.data.keep and '2' or '1'))
          elseif s.phase=='award-after' then
            return command('finish','scenario.change-money civilization=1 amount='..(s.data.keep and '5' or '7'))
          end
          assert(s.phase=='finish' and scenario.variables_page().items[1].value==s.data.keep)
          {{(fail ? "error('after committed rule branch')" : "return {done=true,data=s.data}")}}
        end
        """;

    // M5-R02/R03/R04: real Lua steps change the combined rules through a private
    // second-seat choice. Fixture unit creation/founding precedes this fresh task.
    private static void HotseatScenarioRuleSteps()
    {
        foreach (bool accepted in new[] { false, true })
            foreach (int choice in new[] { 0, 1 })
                foreach (bool fail in new[] { false, true })
                {
                    string source = HotseatRuleSteps(fail);
                    FoundationSuite.WithScenarioRuleHotseat((game, runtime, client, city, worker, ship) =>
                    {
                        string engine = new('a', 64), services = new('b', 64);
                        using var recording = game.BeginReplayRecording(engine, services, client.Identity.ScriptSha256);
                        var original = game.Player!; var identity = original.Identity;
                        Check(identity.Observer.Value == 1 && client.SubmissionCursor == 0);
                        int gold = runtime.World.Civilizations[1].Gold;
                        void Rules(HotseatGame owner, bool enabled)
                        {
                            Check(owner.Player!.ObserveProductionChoices(city)!.Options.Any(o => o.Id == -BuildingIds.Bank) == enabled);
                            Check((owner.Player.ObserveTerrainWorkChoices(worker)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress).Rejection is null) == enabled);
                            Check(owner.Player.ObserveSinglePlayer()!.Units.Single(u => u.Unit.Slot == ship.Slot).MovementAllowance == (enabled ? 12 : 6));
                        }
                        Rules(game, false);
                        var foreign = client.Units().Items.Where(u => u.Owner.Value == 2).Select(u => u.Target.Slot).ToArray();
                        Check(foreign.Length > 0 && !original.OwnUnits().Records.Any(u => foreign.Contains(u.Slot)));
                        Check(original.Submit(new(SessionRuntime.ScenarioSetBoolean,
                            new([new("name", new CommandValue.Text("campaign.open")), new("value", new CommandValue.Boolean(true))]))).Code == "command_not_available");
                        using var task = new ScenarioStepTask(client, source, 7);
                        for (int i = 0; i < 500 && game.PendingAccess is null; ++i)
                        { game.AdvanceOne(); task.Tick(); Check(task.Status == ScriptStatus.Running, task.Error); }
                        Check(game.PendingAccess?.Civilization.Value == 2 && task.AtCheckpoint);
                        Check(game.Player is null && game.Decision is null && runtime.World.Civilizations[1].Gold == gold + 13);
                        Check(game.AnswerAccess(game.PendingAccess!, true));
                        var recipient = game.Player!; var prompt = game.Decision!.Interaction!;
                        Check(prompt.Spec.Prompt == "Rule branch 世界" && recipient.ObserveProductionChoices(city) is null
                            && recipient.ObserveTerrainWorkChoices(worker) is null && !recipient.OwnUnits().Records.Any(u => u.Slot == ship.Slot));
                        if (accepted) Check(recipient.Reply(prompt.Id, choice).Accepted);
                        task.Pause();
                        var checkpoint = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(task.Capture()));
                        var saved = NativeHotseatOwnerStateCodec.Decode(NativeHotseatOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                        FoundationSuite.WithRestoredHotseatScenario(saved, (restored, target) =>
                        {
                            Check(restored.Player is null && restored.Decision is null && !restored.AdvanceOne());
                            SameRuleWorld(runtime, target);
                            Check(restored.AnswerAccess(restored.PendingAccess!, true));
                            var lease = restored.RestoreDeclaredScenarioScript("task.rules");
                            int machines = 0;
                            IScriptMachine Machine(string text, ScriptLimits limits)
                            { ++machines; return new LuaMachine(text, limits, ScriptProfile.ScenarioSteps); }
                            StepReject(() => ScenarioStepTask.Restore(lease, source + "\n-- changed", 7, checkpoint, Machine));
                            StepReject(() => ScenarioStepTask.Restore(lease, "", 7, checkpoint, Machine));
                            StepReject(() => ScenarioStepTask.Restore(lease, source, 8, checkpoint, Machine));
                            Check(machines == 0); SameRuleWorld(runtime, target);
                            using var resumed = ScenarioStepTask.Restore(lease, source, 7, checkpoint, Machine);
                            var continued = task;
                            resumed.Tick(); Check(machines == 0 && resumed.Status == ScriptStatus.Paused);
                            foreach (var (owner, step, data) in new[] { (game, continued, runtime), (restored, resumed, target) })
                            {
                                if (!accepted) Check(owner.Player!.Reply(prompt.Id, choice).Accepted);
                                Check(!owner.Player!.Reply(prompt.Id, choice).Accepted);
                                PumpHotseatScenarioOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer == identity.Observer);
                                Check(data.World.Civilizations[1].Gold == gold + 13); Rules(owner, true);
                                step.Resume();
                                for (int i = 0; i < 500 && step.Status == ScriptStatus.Running; ++i)
                                { owner.AdvanceOne(); step.Tick(); }
                                Check(step.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), step.Error);
                                Check(!fail || step.Error.Contains("after committed rule branch", StringComparison.Ordinal));
                                Check(step.SubmittedCommands.Count == 8 && data.World.Civilizations[1].Gold == gold + 13 + (choice == 0 ? 5 : 7));
                                Rules(owner, choice == 0);
                            }
                            Check(machines > 0 && continued.SubmittedCommands.Equals(resumed.SubmittedCommands));
                            SameRuleWorld(runtime, target);
                            for (int seat = 0; seat < 2; ++seat)
                                foreach (var owner in new[] { game, restored })
                                {
                                    var before = owner.Player!.Identity.Observer;
                                    owner.Player.Submit(new(SinglePlayerSession.EndTurn, new([])));
                                    PumpHotseatScenarioOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer != before);
                                    if (owner.Player!.Identity.Observer == identity.Observer) Rules(owner, choice == 0);
                                    else Check(owner.Player.ObserveProductionChoices(city) is null);
                                }
                            SameRuleWorld(runtime, target);
                            var replay = HotseatReplayCodec.Decode(HotseatReplayCodec.Encode(recording.Capture()));
                            int beforeReplay = machines;
                            FoundationSuite.WithRestoredHotseatScenario(NativeHotseatOwnerStateCodec.Decode(replay.Owner.ToArray()), (replayed, replayState) =>
                            {
                                Check(replayed.AnswerAccess(replayed.PendingAccess!, true));
                                var main = replayed.RestoreDeclaredScenarioScript("task.main");
                                var rules = replayed.RestoreDeclaredScenarioScript("task.rules");
                                HotseatReplay.Run(replay, replayed, engine, services, new([main, rules]), new([]), _ => "");
                                SameRuleWorld(runtime, replayState); Rules(replayed, choice == 0);
                                Check(machines == beforeReplay);
                            });
                            var terminal = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(resumed.Detach()));
                            FoundationSuite.WithRestoredHotseatScenario(restored.CaptureNativeScenarioOwner(), (again, final) =>
                            {
                                Check(again.AnswerAccess(again.PendingAccess!, true));
                                int before = machines;
                                using var done = ScenarioStepTask.Restore(again.RestoreDeclaredScenarioScript("task.rules"), source, 7, terminal, Machine);
                                done.Tick(); Check(done.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed) && machines == before);
                                SameRuleWorld(target, final); Rules(again, choice == 0);
                            });
                        });
                    }, source);
                }
    }

    private static void SameRuleWorld(SessionRuntime expected, SessionRuntime actual)
    {
        Check(NativeWorldCodec.Encode(expected.World, expected.Process).SequenceEqual(NativeWorldCodec.Encode(actual.World, actual.Process)));
        Check(expected.GameplayRandom.Capture() == actual.GameplayRandom.Capture()
            && expected.PresentationRandom.Capture() == actual.PresentationRandom.Capture());
    }
}
