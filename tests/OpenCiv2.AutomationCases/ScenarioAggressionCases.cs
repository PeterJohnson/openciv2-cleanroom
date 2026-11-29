using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void ScenarioAggressionLua()
    {
        foreach (bool steps in new[] { false, true })
            foreach (bool fail in new[] { false, true })
            {
                FoundationSuite.WithScenarioAggressionOwner((game, runtime) =>
                {
                    string source = steps ? """
                    return function(s)
                      assert(game==nil)
                      if s.phase=='start' then
                        return {next='finish',data={},command='scenario.make-aggression who=1 whom=2'}
                      end
                      assert(s.previous.status=='Completed' and s.previous.result.invoked and s.previous.result.result==0)
                    """ + (fail ? "error('after force-war') end" : "return {done=true,data={invoked=true}} end") : """
                    assert(game==nil)
                    local r=scenario.command('scenario.make-aggression who=1 whom=2')
                    while r.status=='Pending' do scenario.wait(); r=scenario.result(r.id) end
                    assert(r.status=='Completed' and r.result.invoked and r.result.result==0)
                    """ + (fail ? "error('after force-war')" : "scenario.log('force-war completed')");
                    using var recording = FoundationSuite.BeginFixtureNativeReplay(game);
                    var grant = new ScenarioGrant(ScenarioReadScope.None, new([SessionRuntime.ScenarioAggression]), new([]));
                    var client = BindScenario(game, source, grant);
                    if (steps)
                    {
                        using var task = new ScenarioStepTask(client, source, 1);
                        for (int i = 0; i < 100 && task.Status == ScriptStatus.Running; ++i) { game.AdvanceOne(); task.Tick(); }
                        Check(task.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), task.Error);
                        Check(task.SubmittedCommands.Count == 1);
                    }
                    else
                    {
                        using var task = new ScriptTask(client, source); PumpScenario(game, task);
                        Check(task.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), task.Error);
                        Check(task.Results.Count == 1);
                    }
                    Check(!runtime.World.Civilizations[1].Treaties[2].Peace && !runtime.World.Civilizations[1].Treaties[2].War);
                    byte[] expected = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    FoundationSuite.WithReplayedNativeScenario(recording.Capture(), (_, other) =>
                        Check(expected.AsSpan().SequenceEqual(NativeWorldCodec.Encode(other.World, other.Process))));
                }, contact: false);
            }
    }
}
