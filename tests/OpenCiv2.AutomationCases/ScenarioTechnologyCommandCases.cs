using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void ScenarioTechnologyLua()
    {
        foreach (bool steps in new[] { false, true })
            foreach (bool fail in new[] { false, true })
            {
                FoundationSuite.WithScenarioTechnologyOwner((game, runtime, other) =>
                {
                    string command = $"scenario.give-technology civilization={other} advance={OpenCiv2.Core.Rules.AdvanceIds.Monarchy}";
                    string source = steps ? "return function(s) if s.phase=='start' then return {next='finish',data={},command='"
                        + command + "'} end assert(s.previous.status=='Completed' and s.previous.result.result==1) "
                        + (fail ? "error('after technology') end" : "return {done=true,data={}} end")
                        : "local r=scenario.command('" + command + "') "
                        + "while r.status=='Pending' or r.status=='AwaitingInteraction' do scenario.wait(); r=scenario.result(r.id) end "
                        + "assert(r.status=='Completed' and r.result.result==1) "
                        + (fail ? "error('after technology')" : "scenario.log('technology completed')");
                    using var recording = FoundationSuite.BeginFixtureNativeReplay(game);
                    var grant = new ScenarioGrant(ScenarioReadScope.None, new([SessionRuntime.ScenarioTechnology]),
                        new([new(game.Player.Identity.Participant, game.Player.Identity.Observer)]));
                    var client = BindScenario(game, source, grant);
                    if (steps)
                    {
                        using var task = new ScenarioStepTask(client, source, 1);
                        AwaitStepPrompt(game, task, client);
                        var checkpoint = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(task.Detach()));
                        var owner = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                        byte[]? expected = null;
                        FoundationSuite.WithRestoredNativeOwnerState(owner, (restored, target) =>
                        {
                            using var resumed = ScenarioStepTask.Restore(restored.Scenarios[0], source, 1, checkpoint);
                            var prompt = restored.Scenarios[0].Result(checkpoint.Pending!.Value)!.Interaction!;
                            Check(restored.Game.Player.Reply(prompt.Id, 1).Accepted);
                            for (int i = 0; i < 100 && resumed.Status == ScriptStatus.Running; ++i)
                            { restored.Game.AdvanceOne(); resumed.Tick(); }
                            Check(resumed.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), resumed.Error);
                            expected = NativeWorldCodec.Encode(target.World, target.Process);
                        });
                        using var original = ScenarioStepTask.Restore(client, source, 1, checkpoint);
                        Check(game.Player.Reply(client.Result(checkpoint.Pending!.Value)!.Interaction!.Id, 1).Accepted);
                        for (int i = 0; i < 100 && original.Status == ScriptStatus.Running; ++i)
                        { game.AdvanceOne(); original.Tick(); }
                        Check(original.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), original.Error);
                        Check(expected!.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)));
                        Check(original.SubmittedCommands.Count == 1);
                    }
                    else
                    {
                        using var task = new ScriptTask(client, source);
                        for (int i = 0; i < 100 && task.Status == ScriptStatus.Running; ++i)
                        {
                            game.AdvanceOne(); task.Tick();
                            var pending = task.Results.FirstOrDefault(r => r.Interaction is not null)?.Interaction;
                            if (pending is not null) Check(game.Player.Reply(pending.Id, 1).Accepted);
                        }
                        Check(task.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), task.Error);
                        Check(task.Results.Count == 1);
                    }
                    Check(runtime.World.Civilizations[game.Player.Identity.Observer.Value].Government == Government.Anarchy);
                    byte[] result = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    FoundationSuite.WithReplayedNativeScenario(recording.Capture(), (_, target) =>
                        Check(result.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))));
                });
            }
    }
}
