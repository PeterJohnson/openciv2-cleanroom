using OpenCiv2.Automation;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void PlayerStepHandoffReceipts()
    {
        foreach (bool completed in new[] { false, true })
        {
            using var f = new OpenCiv2.FoundationCases.FoundationSuite.HotseatAutomationFixture();
            var game = f.Game; var original = game.Bind(ControllerKind.Automation); var scope = original.Identity;
            string source = "return function(s) if s.phase=='start' then return {next='finish',data={count=1},command='turn.end'} end "
                + (completed ? "assert(s.previous.status=='Completed') " : "assert(s.previous.status=='Cancelled' and s.previous.code=='hotseat_handoff') ")
                + "assert(s.data.count==1); return {done=true,data=s.data} end";
            using var task = new PlayerStepTask(original, source, 1);
            task.Tick(); task.Tick(); Check(task.SubmittedCommands.Count == 1, task.Error);
            var command = task.SubmittedCommands[0];
            if (completed)
            {
                f.Concealing = () => { if (!task.SuspendedForHandoff) task.SuspendForHandoff(); };
                f.PumpToSeat(2); Check(game.Player!.Result(command) is null);
            }
            else { f.Runtime.PrepareHotseatHandoff(scope.Participant); task.SuspendForHandoff(); }
            for (int i = 0; i < 100; ++i) task.Tick();
            Check(task.SuspendedForHandoff && task.Status == ScriptStatus.Running && task.SubmittedCommands.Count == 1);
            try { task.Capture(); throw new Exception("Revoked task captured"); } catch (AccessException) { }
            IPlayerClient returning;
            if (completed)
            {
                Check(game.Player!.Submit(new(LocalGameplaySession.EndTurn, new([]))).Status == CommandStatus.Pending);
                f.PumpToSeat(1); f.Concealing = null; returning = game.Bind(ControllerKind.Automation);
            }
            else { returning = f.Runtime.Bind(scope.Participant, ControllerKind.Automation); }
            task.RebindAfterHandoff(returning); task.Pause();
            var saved = task.Detach(); Check(saved.SubmissionCursor == 0 && saved.InheritedSubmissionCursor == command.Value);
            byte[] image = PlayerStepCheckpointCodec.Encode(saved); Check(image.AsSpan().StartsWith("OC2PST02"u8));
            using var restored = PlayerStepTask.Restore(returning, source, 1, PlayerStepCheckpointCodec.Decode(image));
            restored.Tick(); Check(restored.Status == ScriptStatus.Paused);
            restored.Resume(); for (int i = 0; i < 20 && restored.Status == ScriptStatus.Running; ++i) restored.Tick();
            Check(restored.Status == ScriptStatus.Completed && restored.Capture().Attempts == 1, restored.Error);
            Check(restored.SubmittedCommands.Count == 1 && f.Runtime.World.PlayerPhaseActive);
            var stale = restored.Capture(); returning.Submit(new("missing", new([])));
            StepReject(() => restored.Capture()); StepReject(() => PlayerStepTask.Restore(returning, source, 1, stale));
        }
    }

    private static void PlayerStepHandoffScope()
    {
        using var f = new Fixture(); f.Runtime.World.Globals.Multiplayer = GameMode.Hotseat;
        const string source = "return function(s) local units=game.units_page(); return {done=true,data={count=units.total}} end";
        using var task = new PlayerStepTask(f.Client, source, 1);
        task.Tick(); Check(!task.AtCheckpoint); task.Pause();
        StepReject(task.SuspendForHandoff);
        f.Runtime.PrepareHotseatHandoff(f.Participant); task.SuspendForHandoff(); Check(task.AtCheckpoint);
        var other = f.Runtime.AddParticipant(new(2));
        foreach (var wrong in new[] { f.Runtime.Bind(other, ControllerKind.Automation),
            f.Runtime.Bind(f.Participant, ControllerKind.Frontend), f.Runtime.Bind(f.Participant, ControllerKind.Automation, AccessClass.Developer) })
        { StepReject(() => task.RebindAfterHandoff(wrong)); Check(task.SuspendedForHandoff && task.Status == ScriptStatus.Paused); }
        using var foreign = new SessionRuntime(new(), new(702)); foreign.BeginClientSession(new(1, 2));
        StepReject(() => task.RebindAfterHandoff(foreign.Bind(foreign.AddParticipant(new(1)), ControllerKind.Automation)));
        f.Runtime.ReassignParticipant(f.Participant, new(2));
        StepReject(() => task.RebindAfterHandoff(f.Runtime.Bind(f.Participant, ControllerKind.Automation)));
        f.Runtime.ReassignParticipant(f.Participant, new(1));
        var used = f.Runtime.Bind(f.Participant, ControllerKind.Automation); used.Submit(new("missing", new([])));
        StepReject(() => task.RebindAfterHandoff(used));
        var returning = f.Runtime.Bind(f.Participant, ControllerKind.Automation); task.RebindAfterHandoff(returning);
        Check(task.Status == ScriptStatus.Paused && task.Capture().Resumes == 1);
        task.Tick(); Check(task.Capture().Resumes == 1);
        task.Resume(); for (int i = 0; i < 10 && task.Status == ScriptStatus.Running; ++i) task.Tick();
        Check(task.Status == ScriptStatus.Completed && task.Capture().Attempts == 0, task.Error);
        Check(task.Capture().Resumes > 1); StepReject(task.SuspendForHandoff);
        using var cancelled = new PlayerStepTask(f.Runtime.Bind(f.Participant, ControllerKind.Automation), source, 1);
        f.Runtime.PrepareHotseatHandoff(f.Participant); cancelled.SuspendForHandoff(); cancelled.Cancel();
        StepReject(() => cancelled.RebindAfterHandoff(f.Runtime.Bind(f.Participant, ControllerKind.Automation)));
        Check(cancelled.Status == ScriptStatus.Cancelled);
    }

    private static void PlayerStepHandoffTargets()
    {
        foreach (bool changedOwner in new[] { false, true })
        {
            using var f = new OpenCiv2.FoundationCases.FoundationSuite.HotseatAutomationFixture();
            var client = f.Game.Bind(ControllerKind.Automation); var scope = client.Identity; var selected = client.OwnUnits().Records[0];
            string source = "return function(s) if s.phase=='start' then return {next='use',data={target='" + selected.Slot.Value + ":" + selected.Token.Value
                + "'},command='turn.end'} end return {next='done',data={},command='unit.sleep unit='..s.data.target} end";
            using var task = new PlayerStepTask(client, source, 1); task.Tick(); task.Tick();
            f.Runtime.PrepareHotseatHandoff(scope.Participant); task.SuspendForHandoff();
            ref var unit = ref f.Runtime.World.Entities.Units.At(selected.Slot);
            if (changedOwner) unit.Owner = new(2); else unit.Token = new(selected.Token.Value + 100);
            var before = unit;
            task.RebindAfterHandoff(f.Runtime.Bind(scope.Participant, ControllerKind.Automation));
            // A second handoff before a new submission must retain earlier receipts.
            f.Runtime.PrepareHotseatHandoff(scope.Participant); task.SuspendForHandoff();
            var returning = f.Runtime.Bind(scope.Participant, ControllerKind.Automation); task.RebindAfterHandoff(returning);
            var saved = task.Capture(); Check(saved.InheritedSubmissionCursor != 0 && saved.SubmissionCursor == 0);
            StepReject(() => PlayerStepCheckpointCodec.Encode(saved with { InheritedSubmissionCursor = 0 }));
            StepReject(() => PlayerStepCheckpointCodec.Encode(saved with { InheritedSubmissionCursor = ulong.MaxValue }));
            StepReject(() => PlayerStepCheckpointCodec.Encode(saved with { SubmissionCursor = saved.InheritedSubmissionCursor }));
            for (int i = 0; i < 20 && task.Status == ScriptStatus.Running; ++i) task.Tick();
            Check(task.Status == ScriptStatus.Failed && task.Error == "player_step_command_rejected:unit_not_available", task.Error);
            Check(task.SubmittedCommands.Count == 1 && task.Capture().Attempts == 2 && unit.Equals(before));
            Check(task.Capture().SubmissionCursor > saved.InheritedSubmissionCursor);
        }
    }
}
