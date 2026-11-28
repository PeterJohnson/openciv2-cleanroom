using System.Text.Json;
using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    // M5 explicit task state; scoped player commands and shared authored dialogs.
    private static string PlayerSteps(string dialog) => """
        assert(scenario==nil and ui==nil and game.command==nil and game.production_events==nil)
        return function(s)
          assert(s.version=='7')
          if s.phase=='start' then
            assert(game.units_page().total==3 and game.map_page('units').total==3)
            return {next='choice',data={count=1,label='世界'},command='unit.stack-bottom unit=0:100'}
          elseif s.phase=='choice' then
            assert(s.previous.status=='Completed' and s.data.count==1 and s.data.label=='世界')
        """ + "\nreturn {next='finish',data=s.data,command=" + System.Text.Json.Nodes.JsonValue.Create(dialog)!.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "}\n" + """
          else
            assert(s.phase=='finish' and s.previous.status=='Completed')
            assert(s.previous.result.choice=='go' and s.previous.result.outcome=='Accepted')
            return {done=true,data={count=s.data.count+1,cursor='18446744073709551615'}}
          end
        end
        """;
    private const string PlayerStepDialog = "ui.dialog spec=\"{\\\"version\\\":1,\\\"kind\\\":\\\"choose\\\",\\\"prompt\\\":\\\"Private step\\\",\\\"options\\\":[{\\\"id\\\":\\\"go\\\",\\\"label\\\":\\\"Go\\\"}]}\"";
    private static void PumpPlayerSteps(Fixture f, PlayerStepTask task, Func<bool> done)
    {
        for (int i = 0; i < 100; ++i)
        {
            if (done()) return;
            Check(task.Status == ScriptStatus.Running, task.Error);
            f.Runtime.AdvanceOne();
            foreach (var id in task.SubmittedCommands)
            {
                if (f.Client.Result(id)?.Interaction is { Spec.Prompt: "Move this unit to the bottom of its stack?" } confirm)
                    Check(f.Client.Reply(confirm.Id, 1).Accepted);
            }
            task.Tick();
        }
        throw new InvalidOperationException("Player step budget exceeded");
    }
    private static void PlayerStepFlow()
    {
        using var f = new Fixture(dialogClock: DialogClock());
        var frontend = f.Runtime.Bind(f.Participant, ControllerKind.Frontend);
        var other = f.Runtime.Bind(f.Runtime.AddParticipant(new(2)), ControllerKind.Frontend);
        string source = PlayerSteps(PlayerStepDialog);
        using var task = new PlayerStepTask(f.Client, source, 7);
        var initial = task.Capture();
        PumpPlayerSteps(f, task, () => task.SubmittedCommands.Count == 2 && f.Client.Result(task.SubmittedCommands[1])?.Interaction is not null);
        Check(f.Runtime.World.Entities.Units.Storage[0].Previous?.Value == 2);
        var stack = f.Stack(); var prompt = f.Client.Result(task.SubmittedCommands[1])!.Interaction!;
        Check(other.Result(task.SubmittedCommands[1]) is null && !other.Reply(prompt.Id, 0).Accepted);
        Check(!f.Client.Reply(prompt.Id, 0).Accepted);
        task.Pause(); var snapshot = task.Detach();
        byte[] bytes = PlayerStepCheckpointCodec.Encode(snapshot);
        var decoded = PlayerStepCheckpointCodec.Decode(bytes);
        Check(bytes.SequenceEqual(PlayerStepCheckpointCodec.Encode(decoded)));
        StepReject(() => PlayerStepTask.Restore(f.Client, source + " ", 7, decoded));
        StepReject(() => PlayerStepTask.Restore(f.Client, source, 8, decoded));
        StepReject(() => PlayerStepTask.Restore(f.Client, source, 7, initial));
        StepReject(() => new PlayerStepTask(f.Client, source, 7));
        using var restored = PlayerStepTask.Restore(f.Client, source, 7, decoded);
        for (int i = 0; i < 100; ++i) restored.Tick();
        Check(restored.Capture().Resumes == snapshot.Resumes && f.Stack() == stack);
        Check(frontend.Reply(prompt.Id, 0).Accepted);
        // The queued reply and the already completed effect stay in the runtime.
        // The task image records only its next phase and retained command IDs.
        var accepted = PlayerStepCheckpointCodec.Decode(PlayerStepCheckpointCodec.Encode(restored.Detach()));
        using var continued = PlayerStepTask.Restore(f.Client, source, 7, accepted);
        continued.Resume(); PumpPlayerSteps(f, continued, () => continued.Status == ScriptStatus.Completed);
        Check(continued.SubmittedCommands.Count == 2 && f.Stack() == stack);
        var complete = continued.Detach();
        Check(complete.Data == "{\"count\":2,\"cursor\":\"18446744073709551615\"}");
        using var finished = PlayerStepTask.Restore(f.Client, source, 7, complete);
        finished.Tick(); Check(finished.Status == ScriptStatus.Completed && f.Stack() == stack);
        frontend.Updates(); f.Client.Updates();
        Check(f.Runtime.RetireCommand(complete.Commands[0]));
        StepReject(() => finished.Capture());
        StepReject(() => PlayerStepTask.Restore(f.Client, source, 7, complete));
        bytes[^1] ^= 1; StepReject(() => PlayerStepCheckpointCodec.Decode(bytes));
    }

    private static void PlayerStepAdmission()
    {
        using var f = new Fixture();
        const string source = "return function(s) return {done=true,data={value=1}} end";
        using var task = new PlayerStepTask(f.Client, source, 1);
        var initial = task.Capture();
        foreach (string bad in new[] { "[]", "{\"x\":null}", "{\"x\":1.5}", "{\"x\":2147483648}", "{\"x\":1,\"x\":2}", "{\"nested\":{}}" })
            StepReject(() => PlayerStepCheckpointCodec.Encode(initial with { Data = bad }));
        StepReject(() => PlayerStepCheckpointCodec.Encode(initial with { ApiVersion = 2 }));
        StepReject(() => PlayerStepCheckpointCodec.Encode(initial with { ScriptSha256 = "bad" }));
        StepReject(() => PlayerStepCheckpointCodec.Encode(initial with { Pending = new(1) }));
        StepReject(() => PlayerStepCheckpointCodec.Encode(initial with { Attempts = -1 }));
        byte[] encoded = PlayerStepCheckpointCodec.Encode(initial);
        string body = System.Text.Encoding.UTF8.GetString(encoded, 8, encoded.Length - 40);
        foreach (string changed in new[] { body + " ", body[..^1] + ",\"ApiVersion\":1}",
            body[..^1] + ",\"Unknown\":1}", body.Replace("\"ApiVersion\":1,", "", StringComparison.Ordinal) })
        {
            byte[] json = System.Text.Encoding.UTF8.GetBytes(changed);
            byte[] image = new byte[json.Length + 40];
            encoded.AsSpan(0, 8).CopyTo(image); json.CopyTo(image, 8);
            System.Security.Cryptography.SHA256.HashData(image.AsSpan(0, image.Length - 32)).CopyTo(image, image.Length - 32);
            StepReject(() => PlayerStepCheckpointCodec.Decode(image));
        }
        StepReject(() => new PlayerStepTask(f.Runtime.Bind(f.Participant, ControllerKind.Frontend), source, 1));
        StepReject(() => new PlayerStepTask(f.Runtime.Bind(f.Participant, ControllerKind.Automation, AccessClass.Developer), source, 1));
        StepReject(() => PlayerStepTask.Restore(f.Runtime.Bind(f.Participant, ControllerKind.Automation), source, 1, initial));
        task.Tick(); Check(!task.AtCheckpoint); StepReject(() => task.Capture());
        task.Tick(); Check(task.Status == ScriptStatus.Completed, task.Error);
        foreach (string operation in new[] { "command", "dialog", "reply", "log", "production_events", "scenario_identity", "scenario_step_context", "player_step_transition" })
        {
            using var forged = new PlayerStepTask(f.Client, source, 1,
                machineFactory: (_, _) => new ScenarioRequestMachine(operation, Command));
            forged.Tick(); Check(forged.Status == ScriptStatus.Failed, operation);
        }
        Check(f.Client.SubmissionCursor == 0);
        var rejected = f.Client.Submit(new("unknown", new([])));
        Check(rejected.Status == CommandStatus.Rejected && f.Client.SubmissionCursor == rejected.Correlation.Command.Value);
        StepReject(() => PlayerStepTask.Restore(f.Client, source, 1, initial));
        // A different seat/controller submission must not change this lease's cursor.
        var separate = f.Runtime.Bind(f.Participant, ControllerKind.Automation);
        using var exclusive = new PlayerStepTask(separate, source, 1);
        f.Client.Submit(new("unknown", new([])));
        Check(exclusive.Capture().SubmissionCursor == 0);
        using var denied = new PlayerStepTask(f.Runtime.Bind(f.Participant, ControllerKind.Automation),
            "return function(s) return {next='again',data={},command='unit.stack-bottom unit=99:100'} end", 1);
        denied.Tick(); denied.Tick();
        Check(denied.Status == ScriptStatus.Failed && denied.SubmittedCommands.Count == 0, denied.Error);
        Check(denied.Capture().SubmissionCursor > 0 && denied.Capture().Attempts == 1);
    }

    private static void PlayerStepLifetime()
    {
        using (var f = new Fixture())
        {
            const string source = "return function(s) return {done=true,data={value=1}} end";
            using var task = new PlayerStepTask(f.Client, source, 1, new(Ticks: 2));
            task.Tick(); Check(!task.AtCheckpoint); task.Pause();
            var saved = task.Detach(); Check(saved.Resumes == 1 && saved.Status == ScriptStatus.Paused);
            using var resumed = PlayerStepTask.Restore(f.Client, source, 1, saved);
            resumed.Tick(); Check(resumed.Capture().Resumes == 1);
            resumed.Resume(); resumed.Tick(); resumed.Pause();
            Check(resumed.AtCheckpoint && resumed.Capture().Resumes == 2);
            resumed.Resume(); resumed.Tick();
            Check(resumed.Status == ScriptStatus.Failed && resumed.Error == "host_call_budget" && resumed.SubmittedCommands.Count == 0);
        }
        foreach (string mode in new[] { "cancel-before", "cancel-after", "error-after", "revoke", "session", "stale" })
        {
            using var f = new Fixture(); string before = f.Stack();
            string source = "return function(s) if s.phase=='start' then return {next='finish',data={},command='" + Command + "'} end; error('after effect') end";
            using var task = new PlayerStepTask(f.Client, source, 1);
            task.Tick(); task.Tick(); Check(task.SubmittedCommands.Count == 1);
            if (mode == "stale")
            { f.Runtime.World.Entities.Units.Storage[0].Token = new(999); before = f.Stack(); }
            if (mode == "cancel-before") task.Cancel();
            if (mode == "revoke") f.Runtime.Revoke(f.Client.Identity.Controller);
            if (mode == "session") f.Runtime.Dispose();
            if (mode is not ("session" or "revoke"))
            {
                f.Runtime.AdvanceOne();
                if (f.Client.Result(task.SubmittedCommands[0])?.Interaction is { } confirm)
                { Check(f.Client.Reply(confirm.Id, 1).Accepted); f.Runtime.AdvanceOne(); }
                if (mode == "cancel-after") task.Cancel();
            }
            for (int i = 0; i < 10 && task.Status == ScriptStatus.Running; ++i) task.Tick();
            Check(task.Status == (mode.StartsWith("cancel", StringComparison.Ordinal) ? ScriptStatus.Cancelled : ScriptStatus.Failed), mode + ":" + task.Error);
            if (mode is "cancel-after" or "error-after") Check(f.Stack() != before);
            if (mode is "cancel-before" or "stale") Check(f.Stack() == before);
            if (mode is "revoke" or "session")
            {
                try { task.Capture(); throw new Exception("Revoked task captured"); } catch (AccessException) { }
            }
            else
            {
                var saved = task.Detach(); using var stopped = PlayerStepTask.Restore(f.Client, source, 1, saved);
                stopped.Tick(); Check(stopped.Status == saved.Status);
            }
        }
        foreach (string source in new[] {
            "while true do end",
            "return function(s) while true do end end",
            "return function(s) return {next='again',data={}} end",
            "return function(s) return {next='again',data={bad={}}} end",
            "return function(s) return {done=true,next='bad',data={}} end",
            "return function(s) return {next='again',data={},command='scenario.change-money civilization=4 amount=1'} end" })
        {
            using var f = new Fixture(); string before = f.Stack();
            using var task = new PlayerStepTask(f.Client, source, 1, new(InstructionsPerTick: 10000, Ticks: 8));
            for (int i = 0; i < 30 && task.Status == ScriptStatus.Running; ++i) task.Tick();
            Check(task.Status == ScriptStatus.Failed && f.Stack() == before, task.Error);
        }
    }
}
