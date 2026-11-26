using System.Text.Json.Nodes;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private const string MessageDialog = "local r=ui.message{prompt='Hello 🌲'}; assert(r.outcome=='Accepted' and r.choice=='ack' and not r.default_used)";
    private static ManualPlatformClock DialogClock() => new(DateTimeOffset.UnixEpoch);
    private static Interaction StartDialog(Fixture f, ScriptTask task)
    {
        task.Tick(); Check(task.WaitingForDialog, task.Error); Check(f.Runtime.AdvanceOne());
        return f.Client.Result(task.SubmittedCommands.Single())!.Interaction!;
    }
    private static void DialogFlow()
    {
        var clock = DialogClock(); using var f = new Fixture(dialogClock: clock);
        var frontend = f.Runtime.Bind(f.Participant, ControllerKind.Frontend);
        var foreign = f.Runtime.Bind(f.Runtime.AddParticipant(new(2)), ControllerKind.Frontend);
        using var task = f.Task(MessageDialog, new(Ticks: 2));
        var rng = f.Runtime.GameplayRandom.Capture(); var stack = f.Stack();
        var question = StartDialog(f, task);
        Check(question.Recipient == frontend.Identity.Participant && question.Spec.Options[0].Label == "OK");
        for (int i = 0; i < 500; ++i) { task.Tick(); Check(!f.Runtime.AdvanceOne()); }
        Check(task.Status == ScriptStatus.Running && task.WaitingForDialog);
        Check(foreign.Result(task.SubmittedCommands.Single()) is null);
        Check(!foreign.Reply(question.Id, 0).Accepted);
        Check(f.Client.Reply(question.Id, 0).Code == "dialog_reply_requires_recipient_controller");
        Check(!frontend.Reply(question.Id, 99).Accepted);
        Check(frontend.Reply(question.Id, 0).Accepted);
        Check(!frontend.Reply(question.Id, 0).Accepted);
        f.Pump(task); Check(task.Status == ScriptStatus.Completed, task.Error);
        Check(!frontend.Reply(question.Id, 0).Accepted);
        Check(stack == f.Stack() && rng == f.Runtime.GameplayRandom.Capture());

        using var textTask = f.Task("""
            local r=ui.choose{prompt='Name: "quoted"\nChoose',options={{id='keep',label='Keep',detail='Retain it'},{id='rename',label='Rename'}},
                text={label='Name',initial='A',max_length=3,submit='rename'}}
            assert(r.outcome=='Accepted' and r.choice=='rename' and r.text=='🌲:a' and not r.default_used)
            """);
        var textQuestion = StartDialog(f, textTask);
        Check(textQuestion.Spec.Options[0].Detail == "Retain it");
        Check(frontend.Reply(textQuestion.Id, 1).Code == "text_required");
        Check(frontend.Reply(textQuestion.Id, 1, "four").Code == "text_too_long");
        Check(frontend.Reply(textQuestion.Id, 0, "x").Code == "text_not_allowed");
        Check(frontend.Reply(textQuestion.Id, 1, "🌲:a").Accepted);
        f.Pump(textTask); Check(textTask.Status == ScriptStatus.Completed, textTask.Error);
        using var staleTask = f.Task("local unit=game.units()[1]; ui.message{prompt='Confirm retained target'}; local r=game.command('unit.stack-bottom unit='..unit.slot..':'..unit.token); assert(r.status=='Rejected')");
        staleTask.Tick(); staleTask.Tick(); f.Runtime.AdvanceOne();
        var staleQuestion = frontend.Result(staleTask.SubmittedCommands.Single())!.Interaction!;
        f.Runtime.World.Entities.Units.Storage[0].Token = new(999);
        Check(frontend.Reply(staleQuestion.Id, 0).Accepted); f.Pump(staleTask);
        Check(staleTask.Status == ScriptStatus.Completed && staleTask.CommandAttempts[^1].Status == CommandStatus.Rejected, staleTask.Error);
    }

    private static void DialogLifetime()
    {
        foreach (string mode in new[] { "cancel", "stop", "revoke", "revoke-before-begin", "accepted-revoke", "timeout", "default", "pause" })
        {
            var clock = DialogClock(); using var f = new Fixture(dialogClock: clock);
            var frontend = f.Runtime.Bind(f.Participant, ControllerKind.Frontend);
            string expected = mode == "cancel" ? "Cancelled" : mode is "timeout" or "default" or "pause" ? "TimedOut" : "Accepted";
            using var task = f.Task("local r=ui.choose{prompt='Wait',options={{id='yes',label='Yes'},{id='no',label='No'}},timeout_ms=10"
                + (mode is "default" or "pause" ? ",default='yes',text={label='Text',initial='initial',max_length=10,submit='yes'}" : "")
                + "}; assert(r.outcome=='" + expected + "'); assert(r.default_used==" + (mode is "default" or "pause" ? "true" : "false") + ")"
                + (mode is "default" or "pause" ? "; assert(r.choice=='yes' and r.text=='initial')" : mode is "timeout" or "cancel" ? "; assert(r.choice==nil and r.text==nil)" : ""));
            if (mode == "revoke-before-begin")
            {
                task.Tick(); f.Runtime.Revoke(f.Client.Identity.Controller); task.Tick();
                while (f.Runtime.AdvanceOne()) { }
                Check(task.Status == ScriptStatus.Failed && !f.Runtime.HasPendingCommands); continue;
            }
            var question = StartDialog(f, task); var id = task.SubmittedCommands.Single();
            switch (mode)
            {
                case "cancel": Check(frontend.Cancel(id).Accepted); break;
                case "stop": task.Cancel(); break;
                case "revoke": f.Runtime.Revoke(f.Client.Identity.Controller); break;
                case "accepted-revoke":
                    Check(frontend.Reply(question.Id, 0).Accepted); f.Runtime.Revoke(f.Client.Identity.Controller); break;
                default:
                    clock.Advance(9); Check(!f.Runtime.AdvanceOne());
                    if (mode == "pause") task.Pause();
                    clock.Advance(1); Check(f.Runtime.AdvanceOne());
                    if (mode == "pause") { task.Tick(); Check(task.Status == ScriptStatus.Paused); task.Resume(); }
                    break;
            }
            f.Pump(task); while (f.Runtime.AdvanceOne()) { }
            Check(!f.Runtime.HasPendingCommands);
            var result = frontend.Result(id)!;
            Check(result.Status == CommandStatus.Completed);
            string outcome = ((CommandValue.Text)CommandDescriptor.Value(result.Result, "outcome")).Value;
            Check(outcome == (mode is "stop" or "revoke" ? "Cancelled" : expected));
            Check(task.Status == (mode == "stop" ? ScriptStatus.Cancelled : mode is "revoke" or "accepted-revoke" ? ScriptStatus.Failed : ScriptStatus.Completed), task.Error);
        }
        // A Lua error after acknowledgement preserves the accepted result.
        using var errorFixture = new Fixture(dialogClock: DialogClock()); using var errorTask = errorFixture.Task(MessageDialog + "; error('after dialog')");
        var q = StartDialog(errorFixture, errorTask); var human = errorFixture.Runtime.Bind(errorFixture.Participant, ControllerKind.Frontend);
        human.Reply(q.Id, 0); errorFixture.Pump(errorTask);
        Check(errorTask.Status == ScriptStatus.Failed && errorTask.Results.Single().Status == CommandStatus.Completed);
    }

    private static void DialogBounds()
    {
        foreach (string value in new[] {
            "{prompt='x',recipient=2}", "{prompt='x',options={[1]={id='a',label='A'},[3]={id='b',label='B'}}}", "{prompt='x',options={}}", "{prompt='x',options={{id='a',label='A'},{id='a',label='B'}}}",
            "{prompt='x',options={{id='x y',label='A'}}}", "{prompt='x',options={{id='a',label='A'}},default='a'}",
            "{prompt='x',options={{id='a',label='A'}},timeout_ms=0}", "{prompt='x',options={{id='a',label='A'}},text={label='N',initial='long',max_length=2,submit='a'}}",
            "{prompt=string.rep('a',4097),options={{id='a',label='A'}}}", "{prompt='x',options={{id='a',label=string.rep('a',257)}}}",
            "{prompt='x',options={{id='a',label='A'}},timeout_ms=10,default='absent'}", "{prompt='x',options={{id='a',label='A'}},text={label='N',max_length=1,submit='absent'}}" })
        {
            using var f = new Fixture(dialogClock: DialogClock()); using var task = f.Task("ui.choose" + value);
            f.Pump(task); Check(task.Status == ScriptStatus.Failed && task.SubmittedCommands.Count == 0, value + ":" + task.Error);
        }
        using var direct = new Fixture(dialogClock: DialogClock());
        foreach (string json in new[] { "{}", "{\"version\":1,\"version\":1}", "{\"recipient\":2}", new string('x', 32769) })
            Check(direct.Client.Submit(PlayerDialog.Request(json)).Status == CommandStatus.Rejected);
        var human = direct.Runtime.Bind(direct.Participant, ControllerKind.Frontend);
        Check(human.Submit(PlayerDialog.Request("{}")).Code == "dialog_controller_not_permitted");
        using var local = new LocalGame(); var automation = local.Bind(ControllerKind.Automation);
        using var pending = new ScriptTask(automation, MessageDialog); pending.Tick(); local.AdvanceOne();
        using var competing = new ScriptTask(local.Bind(ControllerKind.Automation), MessageDialog); competing.Tick();
        Check(competing.Status == ScriptStatus.Failed && competing.Error.Contains("decision_or_command_pending"));
        pending.Cancel(); while (local.AdvanceOne()) { }
    }

    private static void DialogReplay()
    {
        // The same selected script is driven by real X11 input in the desktop runner.
        var exampleClock = DialogClock();
        using (var game = new LocalGame(null, dialogClock: exampleClock))
        using (var example = new StreamReader(typeof(AutomationSuite).Assembly.GetManifestResourceStream("OpenCiv2.AutomationCases.ChoosePlan")!))
        using (var task = new ScriptTask(game.Bind(ControllerKind.Automation), example.ReadToEnd()))
        {
            for (int i = 0; i < 40 && task.Status == ScriptStatus.Running; ++i)
            {
                task.Tick(); game.AdvanceOne();
                if (task.SubmittedCommands.Count != 0 && game.Player.Result(task.SubmittedCommands[^1])?.Interaction is { } q)
                {
                    if (q.Spec.Deadline is not null) exampleClock.Advance(1000);
                    else if (q.Spec.TextInput is not null) game.Player.Reply(q.Id, 1, "Harbors");
                    else game.Player.Reply(q.Id, 0);
                }
            }
            Check(task.Status == ScriptStatus.Completed, task.Error);
            Check(task.Output == "Selected improve: Harbors\nReminder default recorded\n");
        }
        foreach (bool timeout in new[] { false, true })
        {
            var clock = DialogClock(); var recorder = new LocalReplayRecorder(new string('d', 64));
            using var game = new LocalGame(recorder, dialogClock: clock);
            using var task = new ScriptTask(game.Bind(ControllerKind.Automation), """
                local r=ui.choose{prompt='Recorded',options={{id='yes',label='Yes'}},timeout_ms=10,default='yes',text={label='Name',initial='Old',max_length=8,submit='yes'}}
                assert(r.choice=='yes')
                """);
            task.Tick(); game.AdvanceOne(); var q = game.Player.Result(task.SubmittedCommands.Single())!.Interaction!;
            if (timeout) clock.Advance(10); else Check(game.Player.Reply(q.Id, 0, "New").Accepted);
            game.AdvanceOne(); task.Tick(); Check(task.Status == ScriptStatus.Completed, task.Error);
            byte[] saved = game.SaveClassic(); var tape = recorder.Capture();
            var encoded = LocalReplayCodec.Encode(tape); var decoded = LocalReplayCodec.Decode(encoded);
            Check(tape == decoded); Check(saved.AsSpan().SequenceEqual(LocalReplay.Run(decoded)));
            if (timeout)
            {
                var envelope = JsonNode.Parse(encoded)!.AsObject(); Check(envelope["format"]!.GetValue<string>() == LocalReplayCodec.TimeoutFormat);
                envelope["format"] = LocalReplayCodec.TextFormat;
                bool rejected = false; try { LocalReplayCodec.Decode(System.Text.Encoding.UTF8.GetBytes(envelope.ToJsonString())); }
                catch (ArgumentException) { rejected = true; }
                Check(rejected);
            }
        }
    }
}
