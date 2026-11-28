using OpenCiv2.App;
using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void ScenarioVariableStepFlow()
    {
        string source = DeclaredStepSource.Replace("scenario.change-money civilization=4 amount=5", "scenario.set-boolean name=campaign.open value=true", StringComparison.Ordinal)
            .Replace("scenario.change-money civilization=4 amount=13", "scenario.set-integer name=campaign.phase value=2", StringComparison.Ordinal)
            .Replace("assert(s.previous.status=='Completed' and s.data.count==1)",
                "assert(s.previous.status=='Completed' and s.data.count==1 and scenario.variables_page().items[1].value==true)", StringComparison.Ordinal);
        foreach (bool accepted in new[] { false, true })
        {
            FoundationSuite.WithDeclaredScenarioOwner(source, (game, runtime) =>
            {
                EnterDeclaredHumanInput(game);
                using var tasks = new DeclaredScenarioTasks(game, DeclaredMachine);
                for (int i = 0; i < 100 && !tasks.Commands.Any(id => game.Player.Result(id)?.Interaction is not null); ++i)
                { game.AdvanceOne(); tasks.Tick(); Check(!tasks.Failed); }
                var prompt = tasks.Commands.Select(id => game.Player.Result(id)?.Interaction).First(i => i is not null)!;
                Check(tasks.AtCheckpoint && runtime.World.ScenarioVariables.Revision == 1);
                if (accepted) { Check(game.Player.Reply(prompt.Id, 0).Accepted); }
                var saved = DesktopScenarioCheckpointCodec.Decode(DesktopScenarioCheckpointCodec.Encode(tasks.Capture(), new(new(0, 0), null, null, null, null, false, null, false, false))).Engine;
                FoundationSuite.WithRestoredNativeOwnerState(saved.Owner, (restored, target) =>
                {
                    using var resumed = DeclaredScenarioTasks.Restore(restored.Game, restored.Scenarios, saved, DeclaredMachine);
                    Check(target.World.ScenarioVariables.Capture() == runtime.World.ScenarioVariables.Capture());
                    if (!accepted) { Check(restored.Game.Player.Reply(prompt.Id, 0).Accepted && game.Player.Reply(prompt.Id, 0).Accepted); }
                    for (int i = 0; i < 100 && (tasks.Active || resumed.Active || game.Busy || restored.Game.Busy); ++i)
                    { game.AdvanceOne(); tasks.Tick(); restored.Game.AdvanceOne(); resumed.Tick(); }
                    Check(!tasks.Active && !resumed.Active && !tasks.Failed && !resumed.Failed);
                    Check(target.World.ScenarioVariables.Revision == 2 && target.World.ScenarioVariables.Read(1).Integer == 2);
                    Check(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)));
                });
            }, stateVersion: 7, scenarioVariables: true);
        }
    }

    private static void ScenarioVariableLuaFlow()
    {
        foreach (bool fail in new[] { false, true })
        {
            FoundationSuite.WithScenarioVariableOwner((game, runtime) =>
            {
                string source = """
                    assert(game==nil)
                    local identity=scenario.identity()
                    local page=scenario.variables_page()
                    assert(page.total==3 and page.items[1].id=='campaign.open' and page.items[1].value==false)
                    assert(page.items[2].value==0 and page.items[3].value=='世界')
                    local function set(command)
                        local r=scenario.command(command)
                        while r.status=='Pending' do scenario.wait(); r=scenario.result(r.id) end
                        assert(r.status=='Completed' and r.result.changed)
                    end
                    set('scenario.set-boolean name=campaign.open value=true')
                    set('scenario.set-integer name=campaign.phase value=2')
                    assert(page.items[1].value==false and scenario.variables_page().items[1].value==true)
                    """ + ScenarioChoice + (fail ? "error('after variable effects')" : """
                    assert(r.outcome=='Accepted' and r.choice=='go')
                    set('scenario.set-text name=campaign.title value="Branch 世界"')
                    assert(scenario.variables_page(2,1).items[1].value=='Branch 世界')
                    """);
                using var recording = FoundationSuite.BeginFixtureNativeReplay(game);
                var grant = new ScenarioGrant(ScenarioReadScope.Variables,
                    new([SessionRuntime.ScenarioSetBoolean, SessionRuntime.ScenarioSetInteger, SessionRuntime.ScenarioSetText, SessionRuntime.ScenarioDialog]),
                    new([new(game.Player.Identity.Participant, game.Player.Identity.Observer)]));
                using var task = new ScriptTask(BindScenario(game, source, grant), source);
                AwaitScenarioDialog(game, task);
                Check(runtime.World.ScenarioVariables.Revision == 2);
                var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
                {
                    Check(target.World.ScenarioVariables.Capture() == runtime.World.ScenarioVariables.Capture());
                    var prompt = restored.Game.Player.Result(task.SubmittedCommands[^1])!.Interaction!;
                    Check(restored.Game.Player.Reply(prompt.Id, 0).Accepted && restored.Game.AdvanceOne());
                    Check(target.World.ScenarioVariables.Revision == 2);
                });
                var interaction = game.Player.Result(task.SubmittedCommands[^1])!.Interaction!;
                Check(game.Player.Reply(interaction.Id, 0).Accepted); PumpScenario(game, task);
                Check(task.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), task.Error);
                Check(runtime.World.ScenarioVariables.Revision == (fail ? 2ul : 3ul));
                byte[] final = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture();
                FoundationSuite.WithReplayedNativeScenario(recording.Capture(), (_, target) =>
                {
                    Check(final.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)));
                    Check(random == target.GameplayRandom.Capture());
                });
            });
        }
    }
}
