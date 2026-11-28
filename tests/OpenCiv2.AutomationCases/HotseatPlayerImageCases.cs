using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private static void HotseatImageReject(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        catch (InvalidOperationException) { return; }
        catch (InvalidDataException) { return; }
        throw new Exception("Expected rejected hotseat task image or operation");
    }
    private const string HotseatStepSource = "return function(s) if s.phase=='start' then return {next='finish',data={count=1},command='turn.end'} end "
        + "assert(s.previous.status=='Completed' and s.data.count==1); return {done=true,data={count=2}} end";
    private static NativeHotseatOwnerState EncodedHotseat(HotseatGame game, params ClientIdentity[] players)
        => NativeHotseatOwnerStateCodec.Decode(NativeHotseatOwnerStateCodec.Encode(game.CaptureNativeOwner(new OwnedList<ClientIdentity>(players))));
    private static HotseatPlayerSeat SavedSeat(PlayerStepTask task)
    {
        var saved = task.SuspendedForHandoff ? task.CaptureSuspended() : task.Capture();
        return new(saved.Identity.Participant, task.Status.ToString(), null, saved, task.SuspendedForHandoff);
    }

    // N04 private handoff and M5 explicit task ownership: the archive carries no capability.
    // Only the saved current seat activates its exact grant; an absent seat stays inert.
    private static void HotseatPlayerImageFlow()
    {
        using var f = new FoundationSuite.HotseatAutomationFixture();
        var game = f.Game; var first = game.Bind(ControllerKind.Automation);
        using var task = new PlayerStepTask(first, HotseatStepSource, 7);
        task.Tick(); task.Tick(); task.Pause();
        var command = task.SubmittedCommands.Single();
        f.Concealing = () => { if (!task.SuspendedForHandoff) task.SuspendForHandoff(); };
        f.PumpToSeat(2); f.Concealing = null;
        var second = game.Bind(ControllerKind.Automation);
        using var other = new PlayerStepTask(second, HotseatStepSource, 7); other.Pause();
        var engine = EncodedHotseat(game, second.Identity);
        var saved = new HotseatPlayerCheckpoint(new("two-seat.lua", HotseatStepSource, 7), new([SavedSeat(task), SavedSeat(other)]));
        byte[] image = HotseatPlayerCheckpointCodec.Encode(saved, engine);
        saved = HotseatPlayerCheckpointCodec.Decode(image, engine);
        Check(image.SequenceEqual(HotseatPlayerCheckpointCodec.Encode(saved, engine)));
        int machines = 0;
        IScriptMachine Machine(string text, ScriptLimits limits) { ++machines; return new LuaMachine(text, limits, ScriptProfile.PlayerSteps); }
        using var absent = PlayerStepTask.RestoreSuspended(saved.Definition.Source, 7, saved.Seats[0].Task!, Machine);
        for (int i = 0; i < 10; ++i) absent.Tick();
        Check(machines == 0 && absent.CaptureSuspended() == saved.Seats[0].Task);
        try { absent.Capture(); throw new Exception("Absent task exposed a player lease"); } catch (AccessException) { }
        FoundationSuite.WithRestoredHotseatAutomation(engine, (restored, runtime) =>
        {
            Check(restored.Player is null && !restored.AdvanceOne());
            HotseatImageReject(() => restored.RestorePlayerBinding(second.Identity));
            Check(restored.AnswerAccess(restored.PendingAccess!, true));
            var active = restored.RestorePlayerBinding(second.Identity);
            Check(active.Result(command) is null);
            using var resumedOther = PlayerStepTask.Restore(active, saved.Definition.Source, 7, saved.Seats[1].Task!, Machine);
            resumedOther.Tick(); Check(machines == 0 && resumedOther.Status == ScriptStatus.Paused);
            var again = new HotseatPlayerCheckpoint(saved.Definition, new([SavedSeat(absent), SavedSeat(resumedOther)]));
            var nextEngine = EncodedHotseat(restored, active.Identity);
            Check(image.SequenceEqual(HotseatPlayerCheckpointCodec.Encode(again, nextEngine)));
            Check(NativeHotseatOwnerStateCodec.Encode(engine).SequenceEqual(NativeHotseatOwnerStateCodec.Encode(nextEngine)));
            // Finish seat two manually. Seat one's task remains paused after authentication.
            resumedOther.Dispose(); restored.Revoke(active.Identity);
            restored.Player!.Submit(new(LocalGameplaySession.EndTurn, new([])));
            FoundationSuite.PumpHotseatAutomation(restored, () => restored.CanSave && restored.Player!.Identity.Observer.Value == 1);
            var returning = restored.Bind(ControllerKind.Automation); absent.RebindAfterHandoff(returning);
            absent.Tick(); Check(machines == 0 && absent.Status == ScriptStatus.Paused);
            var rebased = absent.Capture(); Check(rebased.SubmissionCursor == 0 && rebased.InheritedSubmissionCursor == command.Value);
            var rebasedEngine = EncodedHotseat(restored, returning.Identity);
            var rebasedArchive = new HotseatPlayerCheckpoint(saved.Definition, new([SavedSeat(absent)]));
            HotseatPlayerCheckpointCodec.Decode(HotseatPlayerCheckpointCodec.Encode(rebasedArchive, rebasedEngine), rebasedEngine);
            byte[] world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var rng = runtime.GameplayRandom.Capture();
            absent.Resume(); for (int i = 0; i < 20 && absent.Status == ScriptStatus.Running; ++i) absent.Tick();
            Check(absent.Status == ScriptStatus.Completed && absent.Capture().Data == "{\"count\":2}", absent.Error);
            Check(absent.Capture().Attempts == 1 && absent.SubmittedCommands.Single() == command && machines == 1);
            Check(world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && rng == runtime.GameplayRandom.Capture());
        }, engine.PlayerAuthorizations);
    }

    private static void HotseatPlayerImageDialogs()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new FoundationSuite.HotseatAutomationFixture();
            var game = f.Game; var player = game.Bind(ControllerKind.Automation);
            string source = "return function(s) if s.phase=='start' then return {next='finish',data={},command="
                + JsonValue.Create(PlayerStepDialog)!.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })
                + "} end assert(s.previous.result.choice=='go'); return {done=true,data={accepted=true}} end";
            using var task = new PlayerStepTask(player, source, 1);
            task.Tick(); task.Tick(); Check(task.SubmittedCommands.Count == 1, task.Error);
            Check(game.AdvanceOne());
            var command = task.SubmittedCommands.Single(); var prompt = player.Result(command)!.Interaction!;
            if (accepted) { Check(game.Player!.Reply(prompt.Id, 0).Accepted); }
            task.Pause();
            var engine = EncodedHotseat(game, player.Identity);
            var metadata = new HotseatPlayerCheckpoint(new("private.lua", source, 1), new([SavedSeat(task)]));
            var saved = HotseatPlayerCheckpointCodec.Decode(HotseatPlayerCheckpointCodec.Encode(metadata, engine), engine);
            FoundationSuite.WithRestoredHotseatAutomation(engine, (restored, runtime) =>
            {
                Check(restored.Decision is null && restored.Player is null);
                Check(restored.AnswerAccess(restored.PendingAccess!, true));
                var active = restored.RestorePlayerBinding(player.Identity);
                using var continued = PlayerStepTask.Restore(active, source, 1, saved.Seats[0].Task!);
                continued.Tick(); Check(continued.Status == ScriptStatus.Paused && continued.Capture().Resumes == task.Capture().Resumes);
                // Repeated saves retain an accepted reply, rather than reconstructing it.
                var roundtripEngine = EncodedHotseat(restored, active.Identity);
                var roundtripTasks = new HotseatPlayerCheckpoint(saved.Definition, new([SavedSeat(continued)]));
                HotseatPlayerCheckpointCodec.Decode(HotseatPlayerCheckpointCodec.Encode(roundtripTasks, roundtripEngine), roundtripEngine);
                if (!accepted) { Check(restored.Player!.Reply(prompt.Id, 0).Accepted); }
                continued.Resume();
                for (int i = 0; i < 100 && continued.Status == ScriptStatus.Running; ++i) { restored.AdvanceOne(); continued.Tick(); }
                Check(continued.Status == ScriptStatus.Completed && continued.Capture().Data == "{\"accepted\":true}", continued.Error);
                Check(continued.SubmittedCommands.Single() == command && continued.Capture().Attempts == 1);
            }, engine.PlayerAuthorizations);
        }
    }

    private static void HotseatPlayerImageLifecycle()
    {
        using var f = new FoundationSuite.HotseatAutomationFixture();
        var engine = EncodedHotseat(f.Game);
        var ready = new HotseatPlayerCheckpoint(new("ready.lua", HotseatStepSource, 1), new([]));
        Check(HotseatPlayerCheckpointCodec.Decode(HotseatPlayerCheckpointCodec.Encode(ready, engine), engine) == ready);
        foreach (string status in new[] { "Ready", "Completed", "Failed", "Cancelled", "Stopped" })
        {
            var saved = new HotseatPlayerCheckpoint(new("states.lua", HotseatStepSource, 1),
                new([new(engine.Participants[0].Id, status, "Retained 世界 detail")]));
            var copy = HotseatPlayerCheckpointCodec.Decode(HotseatPlayerCheckpointCodec.Encode(saved, engine), engine);
            Check(copy == saved && copy.Seats[0].Task is null);
        }
        // An uncommitted interpreter is discarded; restoration keeps spent budgets and pause.
        var client = f.Game.Bind(ControllerKind.Automation);
        using var task = new PlayerStepTask(client, HotseatStepSource, 1);
        HotseatImageReject(() => task.CaptureSuspended());
        task.Tick(); task.Pause();
        f.Runtime.PrepareHotseatHandoff(client.Identity.Participant); task.SuspendForHandoff();
        var savedTask = task.CaptureSuspended(); Check(savedTask.Resumes == 1 && savedTask.Commands.Count == 0);
        HotseatImageReject(() => PlayerStepTask.RestoreSuspended(HotseatStepSource + " ", 1, savedTask));
        HotseatImageReject(() => PlayerStepTask.RestoreSuspended(HotseatStepSource, 2, savedTask));
        using var inert = PlayerStepTask.RestoreSuspended(HotseatStepSource, 1, savedTask,
            (_, _) => throw new Exception("An absent seat ran an interpreter"));
        inert.Tick(); Check(inert.CaptureSuspended() == savedTask);
        inert.Cancel(); Check(inert.CaptureSuspended().Status == ScriptStatus.Cancelled);
        using var terminal = PlayerStepTask.RestoreSuspended(HotseatStepSource, 1, inert.CaptureSuspended());
        terminal.Tick(); Check(terminal.Status == ScriptStatus.Cancelled);
        HotseatImageReject(() => terminal.RebindAfterHandoff(f.Runtime.Bind(savedTask.Identity.Participant, ControllerKind.Automation)));
    }

    private static void HotseatPlayerImageAdmission()
    {
        using var f = new FoundationSuite.HotseatAutomationFixture();
        var first = f.Game.Bind(ControllerKind.Automation);
        using var task = new PlayerStepTask(first, HotseatStepSource, 1);
        task.Tick(); task.Tick();
        f.Concealing = task.SuspendForHandoff; f.PumpToSeat(2); f.Concealing = null;
        var second = f.Game.Bind(ControllerKind.Automation);
        using var active = new PlayerStepTask(second, HotseatStepSource, 1);
        var engine = EncodedHotseat(f.Game, second.Identity);
        var saved = new HotseatPlayerCheckpoint(new("admission.lua", HotseatStepSource, 1), new([SavedSeat(task), SavedSeat(active)]));
        var absent = saved.Seats[0]; var present = saved.Seats[1];
        void Reject(HotseatPlayerCheckpoint changed) => HotseatImageReject(() => HotseatPlayerCheckpointCodec.Encode(changed, engine));
        Reject(saved with { Definition = saved.Definition with { Source = HotseatStepSource + " " } });
        Reject(saved with { Definition = saved.Definition with { StateVersion = 2 } });
        Reject(saved with { Seats = new([present, absent]) });
        Reject(saved with { Seats = new([absent, absent]) });
        Reject(saved with { Seats = new([absent]) }); // omitted active authority
        Reject(saved with { Seats = new([absent with { Suspended = false }, present]) });
        Reject(saved with { Seats = new([absent, present with { Suspended = true }]) });
        Reject(saved with { Seats = new([absent, present with { Task = null }]) });
        Reject(saved with { Seats = new([absent with { Status = "Completed" }, present]) });
        Reject(saved with { Seats = new([absent with { Participant = new(ulong.MaxValue) }, present]) });
        Reject(saved with { Seats = new([absent with { Task = absent.Task! with { Identity = absent.Task.Identity with { Session = new(999) } } }, present]) });
        Reject(saved with { Seats = new([absent with { Task = absent.Task! with { Commands = new([]), Pending = null } }, present]) });
        Reject(saved with
        {
            Seats = new([absent, present with { Task = present.Task! with {
            Commands = absent.Task!.Commands, Pending = absent.Task.Pending, Attempts = 1, InheritedSubmissionCursor = absent.Task.SubmissionCursor } }])
        });
        // Even a rejected outside submission makes an earlier active task checkpoint stale.
        second.Submit(new("missing", new([])));
        var newer = EncodedHotseat(f.Game, second.Identity);
        HotseatImageReject(() => HotseatPlayerCheckpointCodec.Encode(saved, newer));
        byte[] image = HotseatPlayerCheckpointCodec.Encode(saved, engine);
        void Broken(Action<byte[]> edit, bool rehash = true)
        {
            var bad = image.ToArray(); edit(bad);
            if (rehash) { SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32); }
            HotseatImageReject(() => HotseatPlayerCheckpointCodec.Decode(bad, engine));
        }
        Broken(bytes => bytes[^1] ^= 1, false);
        Broken(bytes => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), -1));
        int countOffset = 8 + 4 + System.Text.Encoding.UTF8.GetByteCount(saved.Definition.Name)
            + 4 + System.Text.Encoding.UTF8.GetByteCount(saved.Definition.Source) + 4;
        Broken(bytes => bytes[countOffset] = 9);
        Broken(bytes => bytes[countOffset + 9] = 99); // status
        Broken(bytes => bytes[countOffset + 10] = 2); // nullable detail flag
        Broken(bytes => bytes[countOffset + 11] = 2); // suspended flag
        foreach (int length in new[] { 0, 8, 52, image.Length - 1 })
        { HotseatImageReject(() => HotseatPlayerCheckpointCodec.Decode(image.AsSpan(0, length), engine)); }
        byte[] extra = new byte[image.Length + 1]; image.AsSpan(0, image.Length - 32).CopyTo(extra);
        SHA256.HashData(extra.AsSpan(0, extra.Length - 32)).CopyTo(extra, extra.Length - 32);
        HotseatImageReject(() => HotseatPlayerCheckpointCodec.Decode(extra, engine));
    }
}
