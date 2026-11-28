using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static ScenarioGrant ScenarioGrantFor(ParticipantId recipient, ScenarioReadScope read = ScenarioReadScope.All)
        => new(read, new([SessionRuntime.ScenarioMoney, SessionRuntime.ScenarioDialog]), new([new(recipient, new(2))]));
    private static IScenarioClient BindScenario(SinglePlayerGame game, string script, ScenarioGrant grant)
        => game.BindScenario(ContentIdentity.Sha256(Encoding.UTF8.GetBytes(script)), 1, grant);
    private static void PumpScenario(SinglePlayerGame game, ScriptTask task)
    {
        for (int i = 0; i < 300 && task.Status == ScriptStatus.Running; ++i)
        { game.AdvanceOne(); task.Tick(); }
        Check(task.Status != ScriptStatus.Running, "Scenario task did not settle: " + task.Error);
        while (game.AdvanceOne()) { }
    }
    private static void AwaitScenarioDialog(SinglePlayerGame game, ScriptTask task)
    {
        for (int i = 0; i < 100 && task.Status == ScriptStatus.Running && !task.WaitingForDialog; ++i)
        { game.AdvanceOne(); task.Tick(); }
        Check(task.WaitingForDialog, task.Error); Check(game.AdvanceOne());
    }
    private const string ScenarioPrefix = """
        assert(game==nil and scenario.reply==nil and _oc2_call==nil and _oc2_profile==nil)
        local identity=scenario.identity()
        local before=scenario.civilizations_page().items[5].gold
        local function money(amount)
            local r=scenario.command('scenario.change-money civilization=4 amount='..amount)
            while r.status=='Pending' do scenario.wait(); r=scenario.result(r.id) end
            assert(r.status=='Completed' and r.result.result==1)
        end
        money(5)
        """;
    private const string ScenarioChoice = """
        local r=ui.choose(identity.recipients[1].participant,{prompt='Secret 世界 branch',
            options={{id='go',label='Go'},{id='stay',label='Stay'}},timeout_ms=60000,default='stay'})
        """;

    private static void ScenarioPackageLuaFlow()
    {
        const string script = "local i=scenario.identity(); assert(#i.recipients==1); "
            + "local c=scenario.command('scenario.change-money civilization=4 amount=9'); "
            + "while c.status=='Pending' do scenario.wait(); c=scenario.result(c.id) end; assert(c.status=='Completed')";
        FoundationSuite.WithDeclaredScenarioOwner(script, (game, runtime) =>
        {
            int before = runtime.World.Civilizations[4].Gold;
            var source = game.DeclaredScenarioScripts.Single();
            using var task = new ScriptTask(game.BindDeclaredScenarioScript(source.Id), source.Source);
            PumpScenario(game, task); Check(task.Status == ScriptStatus.Completed, task.Error);
            Check(runtime.World.Civilizations[4].Gold == before + 9 && !game.CanSaveContinuation);
        });
    }

    private static void ScenarioLuaFlow() => FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
    {
        var recipient = runtime.AddParticipant(new(2)); var frontend = runtime.Bind(recipient, ControllerKind.Frontend);
        var automation = runtime.Bind(recipient, ControllerKind.Automation);
        string script = ScenarioPrefix + """
            local foreign=false
            for _,u in ipairs(scenario.units_page().items) do if u.owner~=4 then foreign=true end end
            assert(foreign)
            local map=scenario.map_page(); assert(map.width>0 and #map.tiles.items==32)
            assert(scenario.cities_page().total>=0)
            """ + ScenarioChoice + """
            assert(r.outcome=='Accepted' and r.choice=='go' and not r.default_used)
            money(7)
            assert(scenario.civilizations_page().items[5].gold==before+12)
            scenario.log('branch completed 世界')
            """;
        var client = BindScenario(game, script, ScenarioGrantFor(recipient));
        int gold = runtime.World.Civilizations[4].Gold; var random = runtime.GameplayRandom.Capture();
        using var task = new ScriptTask(client, script);
        AwaitScenarioDialog(game, task);
        Check(runtime.World.Civilizations[4].Gold == gold + 5);
        var prompt = frontend.Result(task.SubmittedCommands[^1])!.Interaction!;
        Check(game.Player.Result(task.SubmittedCommands[^1]) is null);
        Check(!automation.Reply(prompt.Id, 0).Accepted);
        for (int i = 0; i < 500; ++i) { task.Tick(); Check(!game.AdvanceOne()); }
        Check(task.WaitingForDialog && frontend.Reply(prompt.Id, 0).Accepted);
        PumpScenario(game, task);
        Check(task.Status == ScriptStatus.Completed, task.Error);
        Check(task.Output == "branch completed 世界\n" && task.Results.Count == 3);
        Check(runtime.World.Civilizations[4].Gold == gold + 12 && random == runtime.GameplayRandom.Capture());
    });

    private static void ScenarioLuaLifetime()
    {
        foreach (string mode in new[] { "cancel", "revoke", "accepted-cancel", "timeout", "pause", "error" })
        {
            FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
            {
                var recipient = runtime.AddParticipant(new(2)); var frontend = runtime.Bind(recipient, ControllerKind.Frontend);
                string script = ScenarioPrefix + ScenarioChoice + (mode is "timeout" or "pause"
                    ? "assert(r.outcome=='TimedOut' and r.choice=='stay' and r.default_used); money(7)"
                    : "assert(r.outcome=='Accepted'); error('after accepted effect')");
                var client = BindScenario(game, script, ScenarioGrantFor(recipient));
                int gold = runtime.World.Civilizations[4].Gold;
                using var task = new ScriptTask(client, script); AwaitScenarioDialog(game, task);
                var prompt = frontend.Result(task.SubmittedCommands[^1])!.Interaction!;
                if (mode is "error" or "accepted-cancel") { Check(frontend.Reply(prompt.Id, 0).Accepted); }
                if (mode == "revoke") { game.Revoke(client.Identity); }
                else if (mode is "cancel" or "accepted-cancel") { task.Cancel(); }
                else if (mode is "timeout" or "pause")
                {
                    if (mode == "pause") { task.Pause(); }
                    Check(runtime.ExpireInteractions(prompt.Spec.Deadline!.Value) == 1); Check(game.AdvanceOne());
                    if (mode == "pause") { task.Tick(); Check(task.Status == ScriptStatus.Paused); task.Resume(); }
                }
                PumpScenario(game, task);
                Check(!game.Busy && runtime.World.Civilizations[4].Gold == gold + (mode is "timeout" or "pause" ? 12 : 5));
                Check(task.Status == (mode is "timeout" or "pause" ? ScriptStatus.Completed
                    : mode is "cancel" or "accepted-cancel" ? ScriptStatus.Cancelled : ScriptStatus.Failed), task.Error);
                if (mode == "accepted-cancel")
                { Check(CommandDescriptor.Value(task.Results[^1].Result, "outcome") == new CommandValue.Text("Accepted")); }
            });
        }
    }

    private sealed class ScenarioRequestMachine(string operation, string argument) : IScriptMachine
    {
        public ScriptMachineResult Resume(JsonNode? reply) => new(ScriptMachineState.Request, operation, argument);
        public void Dispose() { }
    }
    private static void ScenarioLuaAuthority() => FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
    {
        var recipient = runtime.AddParticipant(new(2)); const string script = "scenario.wait()";
        var client = BindScenario(game, script, ScenarioGrantFor(recipient, ScenarioReadScope.None));
        bool mismatch = false;
        try { using var invalid = new ScriptTask(client, script + " "); }
        catch (ArgumentException error) { mismatch = error.Message.Contains("scenario_script_identity_mismatch", StringComparison.Ordinal); }
        Check(mismatch);
        foreach (string operation in new[] { "scenario_units_page", "scenario_cities_page", "scenario_civilizations_page", "scenario_map_page", "scenario_variables_page", "units", "reply" })
        {
            using var task = new ScriptTask(client, script, machineFactory: (_, _) => new ScenarioRequestMachine(operation,
                operation.StartsWith("scenario_", StringComparison.Ordinal) ? "0:32:" : ""));
            task.Tick(); Check(task.Status == ScriptStatus.Failed && task.SubmittedCommands.Count == 0);
        }
        var player = game.Bind(ControllerKind.Automation);
        foreach (string operation in new[] { "scenario_identity", "scenario_units_page", "scenario_variables_page", "scenario_dialog" })
        {
            using var task = new ScriptTask(player, "", machineFactory: (_, _) => new ScenarioRequestMachine(operation, ""));
            task.Tick(); Check(task.Status == ScriptStatus.Failed && task.Error == "scenario_profile_required");
        }
        using var forged = new ScriptTask(player, "_oc2_profile='Scenario'; assert(scenario==nil); game.wait()");
        PumpScenario(game, forged); Check(forged.Status == ScriptStatus.Completed, forged.Error);
    });

    private static void ScenarioLuaBudgets() => FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
    {
        var recipient = runtime.AddParticipant(new(2));
        foreach (var (script, limits, expected) in new (string, ScriptLimits, string)[]
        {
            ("while true do end", new(InstructionsPerTick: 1000), "instruction_budget"),
            ("while true do scenario.wait() end", new(Ticks: 2), "host_call_budget"),
            ("scenario.log('too long')", new(OutputBytes: 1), "output_budget"),
            ("scenario.units_page(0,33)", new(), "invalid_page"),
            ("scenario.command('scenario.change-money civilization=4 amount=0'); scenario.wait(); scenario.command('scenario.change-money civilization=4 amount=0')", new(Commands: 1), "command_budget")
        })
        {
            using var task = new ScriptTask(BindScenario(game, script, ScenarioGrantFor(recipient)), script, limits);
            PumpScenario(game, task); Check(task.Status == ScriptStatus.Failed && task.Error == expected, task.Error);
        }
    });
}
