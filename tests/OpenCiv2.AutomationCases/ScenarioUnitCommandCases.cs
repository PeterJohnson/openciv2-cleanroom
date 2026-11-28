using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void ScenarioUnitOrderLua()
    {
        foreach (bool fail in new[] { false, true })
        {
            FoundationSuite.WithScenarioOrderOwner((game, runtime, target) =>
            {
                var original = runtime.World.Entities.Units.At(target.Slot);
                var destination = runtime.World.Map.Geometry.Coordinates(3);
                string source = $$"""
                    assert(game==nil)
                    local found
                    local page=scenario.units_page()
                    for _,u in ipairs(page.items) do
                        if u.target.slot=={{target.Slot.Value}} then found=u end
                    end
                    assert(found and found.target.token=='{{target.Token.Value}}' and found.orders==-1)
                    local command='scenario.order-unit unit='..found.target.slot..':'..found.target.token..
                        ' civilization='..found.owner..' x={{destination.X}} y={{destination.Y}}'
                    local r=scenario.command(command)
                    while r.status=='Pending' do scenario.wait(); r=scenario.result(r.id) end
                    assert(r.status=='Completed' and r.result.result==1)
                    assert(found.orders==-1)
                    local ordered
                    for _,u in ipairs(scenario.units_page().items) do
                        if u.target.slot==found.target.slot then ordered=u end
                    end
                    assert(ordered.orders==11 and ordered.moves_used==found.moves_used)
                    """ + (fail ? "error('after committed unit order')" : "scenario.log('unit order assigned')");
                using var recording = FoundationSuite.BeginFixtureNativeReplay(game);
                var grant = new ScenarioGrant(ScenarioReadScope.Units, new([SessionRuntime.ScenarioOrderUnit]), new([]));
                using var task = new ScriptTask(BindScenario(game, source, grant), source);
                PumpScenario(game, task);
                Check(task.Status == (fail ? ScriptStatus.Failed : ScriptStatus.Completed), task.Error);
                Check(task.Results.Count == 1);
                var ordered = runtime.World.Entities.Units.At(target.Slot);
                Check(ordered.Orders == UnitOrder.GoTo && ordered.AiTask == 55 && ordered.Destination == destination);
                Check(ordered.Position == original.Position && ordered.MovesUsed == original.MovesUsed);
                byte[] final = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture();
                FoundationSuite.WithReplayedNativeScenario(recording.Capture(), (_, other) =>
                {
                    Check(final.AsSpan().SequenceEqual(NativeWorldCodec.Encode(other.World, other.Process)));
                    Check(random == other.GameplayRandom.Capture());
                });
            });
        }
    }
}
