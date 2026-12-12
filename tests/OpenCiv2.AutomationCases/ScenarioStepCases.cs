using System.Text.Json;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void StepReject(Action action)
    {
        try { action(); } catch (ArgumentException) { return; } catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("Expected rejected step metadata or operation");
    }
    private static string BranchSteps(ParticipantId recipient, string? recipientExpression = null)
    {
        const string spec = """{"version":1,"kind":"choose","prompt":"Private durable branch 世界","options":[{"id":"go","label":"Go"},{"id":"stay","label":"Stay"}]}""";
        string tail = " spec=\"" + spec.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        // Keep Unicode literal and escape quotes/backslashes for the containing Lua string.
        static string Quote(string value) => System.Text.Json.Nodes.JsonValue.Create(value)!.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        string quoted = recipientExpression is null ? Quote("scenario.dialog recipient=" + recipient.Value + tail)
            : Quote("scenario.dialog recipient=") + " .. " + recipientExpression + " .. " + Quote(tail);
        return """
            assert(game==nil and ui==nil and scenario.command==nil and scenario.reply==nil)
            return function(s)
              assert(s.version=='7')
              if s.phase=='start' then
                assert(scenario.units_page().total>0)
                return {next='choice',data={prefix=true,label='世界',count=1},command='scenario.change-money civilization=4 amount=5'}
              elseif s.phase=='choice' then
                assert(s.data.prefix and s.data.label=='世界' and s.previous.status=='Completed')
            """ + "\nreturn {next='branch',data=s.data,command=" + quoted + "}\n" + """
              elseif s.phase=='branch' then
                assert(s.previous.result.outcome=='Accepted')
                if s.previous.result.choice=='go' then
                  return {next='finish',data={count=s.data.count+1},command='scenario.change-money civilization=4 amount=13'}
                end
                return {done=true,data={count=0}}
              else
                assert(s.phase=='finish' and s.previous.status=='Completed' and s.data.count==2)
                return {done=true,data=s.data}
              end
            end
            """;
    }
    private static void AwaitStepPrompt(SinglePlayerGame game, ScenarioStepTask task, IScenarioClient client)
    {
        for (int i = 0; i < 50; ++i)
        {
            game.AdvanceOne(); task.Tick();
            if (task.SubmittedCommands.Any(id => client.Result(id)?.Interaction is not null)) { return; }
            Check(task.Status == ScriptStatus.Running, task.Error);
        }
        throw new InvalidOperationException("No step dialog");
    }
    private static void ScenarioStepFlow() => FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
    {
        const string wait = """
            return function(s)
              if s.phase=='start' then return {next='wake', data={x=7}, waitTurn=true} end
              assert(s.phase=='wake' and s.data.x==7)
              return {done=true,data={}}
            end
            """;
        foreach (int delta in new[] { 1, 2, -1, 0 })
        {
            var lease = BindScenario(game, wait, new(ScenarioReadScope.Civilizations, new([]), new([])));
            using var waiting = new ScenarioStepTask(lease, wait, 1);
            waiting.Tick(); waiting.Tick();
            Check(waiting.WaitingForTurn && waiting.AtCheckpoint, waiting.Error);
            var saved = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(waiting.Detach()));
            using var next = ScenarioStepTask.Restore(lease, wait, 1, saved);
            for (int i = 0; i < 100; i++) next.Tick();
            Check(next.Capture().Resumes == saved.Resumes && next.WaitingForTurn);
            short turn = runtime.World.Globals.Turn;
            runtime.World.Globals.Turn = (short)(turn + delta);
            next.Tick(); next.Tick();
            if (delta == 0) next.Cancel();
            Check(next.Status == (delta == 1 ? ScriptStatus.Completed : delta == 0 ? ScriptStatus.Cancelled : ScriptStatus.Failed), next.Error);
            Check(!next.WaitingForTurn && next.Capture().AfterTurn is null);
            runtime.World.Globals.Turn = turn;
            game.Revoke(lease.Identity);
        }
        var denied = BindScenario(game, wait, new(ScenarioReadScope.None, new([]), new([])));
        using var unauthorized = new ScenarioStepTask(denied, wait, 1);
        unauthorized.Tick(); unauthorized.Tick();
        Check(unauthorized.Status == ScriptStatus.Failed && !unauthorized.WaitingForTurn);
        game.Revoke(denied.Identity);
        var recipient = runtime.AddParticipant(new(2)); var frontend = runtime.Bind(recipient, ControllerKind.Frontend);
        string source = BranchSteps(recipient); var client = BindScenario(game, source, ScenarioGrantFor(recipient));
        int before = runtime.World.Civilizations[4].Gold;
        using var task = new ScenarioStepTask(client, source, 7);
        AwaitStepPrompt(game, task, client); Check(runtime.World.Civilizations[4].Gold == before + 5);
        Check(task.AtCheckpoint); task.Pause(); var snapshot = task.Detach();
        byte[] bytes = ScenarioStepCheckpointCodec.Encode(snapshot);
        var restored = ScenarioStepCheckpointCodec.Decode(bytes);
        Check(bytes.SequenceEqual(ScenarioStepCheckpointCodec.Encode(restored)));
        StepReject(() => new ScenarioStepTask(client, source, 7));
        StepReject(() => ScenarioStepTask.Restore(client, source, 8, restored));
        using var second = ScenarioStepTask.Restore(client, source, 7, restored);
        var prompt = frontend.Result(snapshot.Pending!.Value)!.Interaction!;
        for (int i = 0; i < 500; ++i) { second.Tick(); }
        Check(second.Capture().Resumes == snapshot.Resumes && frontend.Reply(prompt.Id, 0).Accepted);
        // Checkpoint after accepted input but before the command resumes. No reply or
        // earlier treasury effect is replayed when the explicit next phase continues.
        var accepted = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(second.Detach()));
        using var third = ScenarioStepTask.Restore(client, source, 7, accepted); third.Resume();
        for (int i = 0; i < 50 && third.Status == ScriptStatus.Running; ++i) { game.AdvanceOne(); third.Tick(); }
        Check(third.Status == ScriptStatus.Completed, third.Error);
        Check(runtime.World.Civilizations[4].Gold == before + 18 && third.SubmittedCommands.Count == 3);
        Check(game.Player.Result(snapshot.Pending.Value) is null && frontend.Result(snapshot.Pending.Value) is null);
        StepReject(() => ScenarioStepTask.Restore(client, source, 7, restored));
        var complete = third.Detach(); using var fourth = ScenarioStepTask.Restore(client, source, 7, complete);
        fourth.Tick(); Check(fourth.Status == ScriptStatus.Completed && runtime.World.Civilizations[4].Gold == before + 18);
        Check(!game.CanSaveContinuation); // Engine/world continuation is a separate, still guarded join.
        Check(game.RetireCommand(complete.Commands[0]));
        StepReject(() => fourth.Capture());
        StepReject(() => ScenarioStepTask.Restore(client, source, 7, complete));
        bytes[^1] ^= 1; StepReject(() => ScenarioStepCheckpointCodec.Decode(bytes));
    });

    private static void ScenarioStepAdmission() => FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
    {
        const string source = "return function(s) return {done=true,data={count=1}} end";
        var client = BindScenario(game, source, new(ScenarioReadScope.None, new([]), new([])));
        using var task = new ScenarioStepTask(client, source, 1);
        var initial = task.Capture();
        foreach (string bad in new[] { "[]", "{\"count\":1.5}", "{\"x\":{},\"x\":true}", "{\"x\":2147483648}", "{\"x\":null}", "{\"x\":1,\"x\":2}" })
        { StepReject(() => ScenarioStepCheckpointCodec.Encode(initial with { Data = bad })); }
        StepReject(() => ScenarioStepCheckpointCodec.Encode(initial with { Pending = new(1) }));
        StepReject(() => ScenarioStepCheckpointCodec.Encode(initial with { Attempts = -1 }));
        StepReject(() => ScenarioStepTask.Restore(client, source + " ", 1, initial));
        task.Tick(); Check(!task.AtCheckpoint); StepReject(() => task.Capture());
        task.Tick(); Check(task.Status == ScriptStatus.Completed, task.Error);
        foreach (string operation in new[] { "command", "scenario_dialog", "reply", "log", "scenario_step_transition" })
        {
            using var forged = new ScenarioStepTask(client, source, 1,
                machineFactory: (_, _) => new ScenarioRequestMachine(operation, "scenario.change-money civilization=4 amount=99"));
            forged.Tick(); Check(forged.Status == ScriptStatus.Failed, operation);
        }
        Check(client.SubmissionCursor == 0);
        var rejected = client.Submit(new("not.granted", new([])));
        Check(rejected.Status == CommandStatus.Rejected && client.SubmissionCursor == rejected.Correlation.Command.Value);
        StepReject(() => ScenarioStepTask.Restore(client, source, 1, initial));
        foreach (string script in new[] {
            "return function(s) return {next='again', data={nested={}}} end",
            "return function(s) return {done=true,next='bad',data={}} end",
            "return function(s) return {next='again',data={},command='scenario.change-money civilization=4 amount=1'} end",
            "return function(s) return {next='again',data={}} end",
            "return function(s) while true do end end" })
        {
            var restricted = BindScenario(game, script, new(ScenarioReadScope.None, new([]), new([])));
            using var invalid = new ScenarioStepTask(restricted, script, 1, new(InstructionsPerTick: 10000, Ticks: 8));
            for (int i = 0; i < 20 && invalid.Status == ScriptStatus.Running; ++i) { invalid.Tick(); }
            Check(invalid.Status == ScriptStatus.Failed, invalid.Error);
        }
    });

    private static void ScenarioStepLifetime()
    {
        FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
        {
            const string source = "return function(s) if s.phase=='start' then return {next='error',data={},command='scenario.change-money civilization=4 amount=5'} end; error('after effect') end";
            var client = BindScenario(game, source, new(ScenarioReadScope.None, new([SessionRuntime.ScenarioMoney]), new([])));
            int before = runtime.World.Civilizations[4].Gold;
            using var task = new ScenarioStepTask(client, source, 1);
            for (int i = 0; i < 20 && task.Status == ScriptStatus.Running; ++i) { game.AdvanceOne(); task.Tick(); }
            Check(task.Status == ScriptStatus.Failed && runtime.World.Civilizations[4].Gold == before + 5, task.Error);
            var snapshot = ScenarioStepCheckpointCodec.Decode(ScenarioStepCheckpointCodec.Encode(task.Detach()));
            using var restored = ScenarioStepTask.Restore(client, source, 1, snapshot); restored.Tick();
            Check(restored.Status == ScriptStatus.Failed && runtime.World.Civilizations[4].Gold == before + 5);
        });
        foreach (bool accept in new[] { false, true })
        {
            FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
            {
                var recipient = runtime.AddParticipant(new(2)); var frontend = runtime.Bind(recipient, ControllerKind.Frontend);
                string source = BranchSteps(recipient); var client = BindScenario(game, source, ScenarioGrantFor(recipient));
                int before = runtime.World.Civilizations[4].Gold;
                using var task = new ScenarioStepTask(client, source, 7); AwaitStepPrompt(game, task, client);
                var id = task.SubmittedCommands[^1]; var prompt = client.Result(id)!.Interaction!;
                if (accept) { Check(frontend.Reply(prompt.Id, 0).Accepted); }
                task.Cancel(); Check(game.AdvanceOne());
                Check(task.Status == ScriptStatus.Cancelled && runtime.World.Civilizations[4].Gold == before + 5);
                Check(((CommandValue.Text)CommandDescriptor.Value(client.Result(id)!.Result, "outcome")).Value == (accept ? "Accepted" : "Cancelled"));
                var state = task.Detach(); using var restored = ScenarioStepTask.Restore(client, source, 7, state);
                restored.Tick(); Check(restored.Status == ScriptStatus.Cancelled && runtime.World.Civilizations[4].Gold == before + 5);
            });
        }
    }
}
