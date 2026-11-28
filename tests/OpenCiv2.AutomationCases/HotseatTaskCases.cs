using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    // M5 automation handoff / N04 authority barrier: these use the real Session
    // revocation and command owner checks, with an authored two-seat runtime.
    private static void HotseatTaskReceipts()
    {
        foreach (bool completed in new[] { false, true })
        {
            using var f = new OpenCiv2.FoundationCases.FoundationSuite.HotseatAutomationFixture();
            var game = f.Game; var original = game.Bind(ControllerKind.Automation); var scope = original.Identity;
            using var task = new ScriptTask(original, """
                local x=game.command('turn.end')
                while x.status=='Pending' do game.wait(); x=game.result(x.id) end
                """ + "\n" + (completed ? "assert(x.status=='Completed')" :
                    "assert(x.status=='Cancelled' and x.code=='hotseat_handoff' and x.effects==0)") + "\ngame.log('resumed')");
            task.Tick(); Check(task.SubmittedCommands.Count == 1, task.Error);
            var command = task.SubmittedCommands[0];
            if (completed)
            {
                f.Concealing = () => { if (!task.SuspendedForHandoff) task.SuspendForHandoff(); };
                f.PumpToSeat(2);
                Check(game.Player!.Result(command) is null);
            }
            else
            {
                // The actual barrier cancels admitted work that has not started.
                f.Runtime.PrepareHotseatHandoff(scope.Participant); task.SuspendForHandoff();
                Check(f.Runtime.World.PlayerPhaseActive);
            }
            for (int i = 0; i < 250; ++i) task.Tick();
            Check(task.Status == ScriptStatus.Running && task.SuspendedForHandoff && task.Output == "");
            Check(task.CommandAttempts.Count == 1);
            try { _ = task.Results; throw new Exception("Suspended results disclosed"); }
            catch (AccessException) { }
            if (completed)
            {
                Check(game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([]))).Status == CommandStatus.Pending);
                f.PumpToSeat(1); f.Concealing = null;
                task.RebindAfterHandoff(game.Bind(ControllerKind.Automation));
            }
            else task.RebindAfterHandoff(f.Runtime.Bind(scope.Participant, ControllerKind.Automation));
            for (int i = 0; i < 30 && task.Status == ScriptStatus.Running; ++i) task.Tick();
            Check(task.Status == ScriptStatus.Completed && task.Output == "resumed\n", task.Error);
            Check(task.CommandAttempts.Count == 1);
            Check(task.Results.Single().Status == (completed ? CommandStatus.Completed : CommandStatus.Cancelled));
            Check(f.Runtime.World.PlayerPhaseActive);
        }
    }

    private static void HotseatTaskScope()
    {
        using var f = new Fixture(); f.Runtime.World.Globals.Multiplayer = GameMode.Hotseat;
        using var task = f.Task("game.log('private'); game.wait(); game.log('returned')");
        task.Tick(); Check(task.Output == "private\n"); task.Pause();
        try { task.SuspendForHandoff(); throw new Exception("Active lease suspended"); }
        catch (InvalidOperationException) { }
        f.Runtime.PrepareHotseatHandoff(f.Participant); task.SuspendForHandoff();
        var other = f.Runtime.AddParticipant(new(2));
        foreach (var wrong in new[] { f.Runtime.Bind(other, ControllerKind.Automation),
            f.Runtime.Bind(f.Participant, ControllerKind.Frontend),
            f.Runtime.Bind(f.Participant, ControllerKind.Automation, AccessClass.Developer) })
        {
            try { task.RebindAfterHandoff(wrong); throw new Exception("Wrong task scope accepted"); }
            catch (ArgumentException) { }
            Check(task.SuspendedForHandoff && task.Status == ScriptStatus.Paused);
        }
        using var foreign = new SessionRuntime(new(), new(702)); foreign.BeginClientSession(new(1, 2));
        var stranger = foreign.Bind(foreign.AddParticipant(new(1)), ControllerKind.Automation);
        try { task.RebindAfterHandoff(stranger); throw new Exception("Other runtime accepted"); }
        catch (ArgumentException) { }
        f.Runtime.ReassignParticipant(f.Participant, new(2));
        try { task.RebindAfterHandoff(f.Runtime.Bind(f.Participant, ControllerKind.Automation)); throw new Exception("Changed observer accepted"); }
        catch (ArgumentException) { }
        f.Runtime.ReassignParticipant(f.Participant, new(1));
        task.RebindAfterHandoff(f.Runtime.Bind(f.Participant, ControllerKind.Automation));
        task.Tick(); Check(!task.SuspendedForHandoff && task.Status == ScriptStatus.Paused && task.Output == "private\n");
        f.Runtime.PrepareHotseatHandoff(f.Participant); task.SuspendForHandoff();
        task.RebindAfterHandoff(f.Runtime.Bind(f.Participant, ControllerKind.Automation));
        task.Resume(); f.Pump(task);
        Check(task.Status == ScriptStatus.Completed && task.Output == "private\nreturned\n", task.Error);

        using var cancelled = new ScriptTask(f.Runtime.Bind(f.Participant, ControllerKind.Automation), "game.wait()");
        f.Runtime.PrepareHotseatHandoff(f.Participant); cancelled.SuspendForHandoff(); cancelled.Cancel();
        try { cancelled.RebindAfterHandoff(f.Runtime.Bind(f.Participant, ControllerKind.Automation)); throw new Exception("Cancelled task revived"); }
        catch (InvalidOperationException) { }
        Check(cancelled.Status == ScriptStatus.Cancelled);

        using var stale = new ScriptTask(f.Runtime.Bind(f.Participant, ControllerKind.Automation), "game.wait()");
        f.Runtime.PrepareHotseatHandoff(f.Participant); stale.SuspendForHandoff();
        f.Runtime.EndClientSession(); f.Runtime.BeginClientSession(new(1, 2));
        var replacement = f.Runtime.Bind(f.Runtime.AddParticipant(new(1)), ControllerKind.Automation);
        try { stale.RebindAfterHandoff(replacement); throw new Exception("Reloaded session accepted"); }
        catch (ArgumentException) { }
        OpenCiv2.FoundationCases.FoundationSuite.WithNativeScenarioOwner((game, runtime) =>
        {
            var recipient = runtime.AddParticipant(new(2));
            using var scenario = new ScriptTask(BindScenario(game, "return", ScenarioGrantFor(recipient)), "return");
            try { scenario.SuspendForHandoff(); throw new Exception("Scenario authority suspended as a player"); }
            catch (InvalidOperationException) { }
            Check(!scenario.SuspendedForHandoff && scenario.Status == ScriptStatus.Running);
        });
    }

    private static void HotseatTaskTargets()
    {
        foreach (bool changedOwner in new[] { false, true })
        {
            using var f = new OpenCiv2.FoundationCases.FoundationSuite.HotseatAutomationFixture();
            var original = f.Game.Bind(ControllerKind.Automation); var scope = original.Identity;
            var selected = original.OwnUnits().Records[0];
            using var task = new ScriptTask(original, """
                local unit=game.units()[1]
                game.log('observed')
                local x=game.command('unit.sleep unit='..unit.slot..':'..unit.token)
                assert(x.status=='Rejected' and x.effects==0 and x.code=='unit_not_available')
                """);
            for (int i = 0; i < 10 && task.Output == ""; ++i) task.Tick();
            Check(task.Output == "observed\n");
            f.Runtime.PrepareHotseatHandoff(scope.Participant); task.SuspendForHandoff();
            ref var unit = ref f.Runtime.World.Entities.Units.At(selected.Slot);
            if (changedOwner) unit.Owner = new(2);
            else unit.Token = new(selected.Token.Value + 100);
            var before = unit;
            task.RebindAfterHandoff(f.Runtime.Bind(scope.Participant, ControllerKind.Automation));
            for (int i = 0; i < 30 && task.Status == ScriptStatus.Running; ++i) task.Tick();
            Check(task.Status == ScriptStatus.Completed && task.SubmittedCommands.Count == 0, task.Error);
            Check(task.CommandAttempts.Single().Status == CommandStatus.Rejected && unit.Equals(before));
        }
    }
}
