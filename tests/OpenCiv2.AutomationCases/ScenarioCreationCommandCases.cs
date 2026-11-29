using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void ScenarioCreationLua()
    {
        foreach (bool steps in new[] { false, true })
            foreach (bool fail in new[] { false, true })
                FoundationSuite.WithScenarioCreationOwner((game, runtime, point) =>
                {
                    uint next = runtime.Process.Tokens.NextUnit;
                    string command = FormattableString.Invariant($"scenario.create-unit civilization={game.Player.Identity.Observer.Value} type=0 locations=\"[[-1,-1],[{point.X},{point.Y}]]\" veteran=true");
                    string assertion = $"assert(r.status=='Completed' and r.result.result==1 and r.result.invoked and r.result.unit.token=='{next}') ";
                    string source = steps ? "return function(s) if s.phase=='start' then return {next='finish',data={},command=[=["
                        + command + "]=]} end local r=s.previous " + assertion
                        + (fail ? "error('after creation') end" : "return {done=true,data={}} end")
                        : "local r=scenario.command([=[" + command + "]=]) "
                        + "while r.status=='Pending' or r.status=='AwaitingInteraction' do scenario.wait(); r=scenario.result(r.id) end "
                        + assertion + (fail ? "error('after creation')" : "scenario.log('created unit')");
                    using var recording = FoundationSuite.BeginFixtureNativeReplay(game);
                    var client = BindScenario(game, source, new(ScenarioReadScope.None, new([SessionRuntime.ScenarioCreateUnit]), new([])));
                    if (steps)
                    {
                        using var task = new ScenarioStepTask(client, source, 1);
                        for (int i = 0; i < 100 && task.SubmittedCommands.Count == 0; ++i) task.Tick();
                        Check(task.SubmittedCommands.Count == 1, task.Error);
                        var saved = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(task.Detach()));
                        var owner = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                        byte[]? expected = null;
                        FoundationSuite.WithRestoredNativeOwnerState(owner, (restored, target) =>
                        {
                            using var resumed = ScenarioStepTask.Restore(restored.Scenarios[0], source, 1, saved);
                            for (int i = 0; i < 100 && resumed.Status == ScriptStatus.Running; ++i)
                            { restored.Game.AdvanceOne(); resumed.Tick(); }
                            Check(resumed.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), resumed.Error);
                            Check(target.Process.Tokens.NextUnit == next + 1);
                            expected = NativeWorldCodec.Encode(target.World, target.Process);
                        });
                        using var original = ScenarioStepTask.Restore(client, source, 1, saved);
                        for (int i = 0; i < 100 && original.Status == ScriptStatus.Running; ++i)
                        { game.AdvanceOne(); original.Tick(); }
                        Check(original.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), original.Error);
                        Check(expected!.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)));
                        Check(original.SubmittedCommands.Count == 1);
                    }
                    else
                    {
                        using var task = new ScriptTask(client, source);
                        PumpScenario(game, task);
                        Check(task.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), task.Error);
                        Check(task.Results.Count == 1);
                    }
                    Check(runtime.Process.Tokens.NextUnit == next + 1);
                    byte[] result = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    FoundationSuite.WithReplayedNativeScenario(recording.Capture(), (_, target) =>
                        Check(result.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))));
                });
    }
}
