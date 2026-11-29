using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.FoundationCases;
using OpenCiv2.Session;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    private const string DeclaredStepSource = """
        return function(s)
          assert(s.version=='7')
          if s.phase=='start' then
            return {next='choice',data={count=1,label='世界'},command='scenario.change-money civilization=4 amount=5'}
          elseif s.phase=='choice' then
            assert(s.previous.status=='Completed' and s.data.count==1)
            local recipient=scenario.identity().recipients[1].participant
            local escaped=[[{\"version\":1,\"kind\":\"choose\",\"prompt\":\"Retained branch 世界\",\"options\":[{\"id\":\"go\",\"label\":\"Go\"},{\"id\":\"stay\",\"label\":\"Stay\"}]}]]
            return {next='branch',data=s.data,command='scenario.dialog recipient='..recipient..' spec="'..escaped..'"'}
          elseif s.phase=='branch' then
            assert(s.previous.result.outcome=='Accepted' and s.previous.result.choice=='go' and s.data.label=='世界')
            return {next='finish',data={count=2},command='scenario.change-money civilization=4 amount=13'}
          else
            assert(s.phase=='finish' and s.previous.status=='Completed' and s.data.count==2)
            return {done=true,data=s.data}
          end
        end
        """;
    private static IScriptMachine DeclaredMachine(string source, ScriptLimits limits, ScriptProfile profile) => new LuaMachine(source, limits, profile);
    private static void EnterDeclaredHumanInput(SinglePlayerGame game)
    {
        var update = game.Player.Submit(new(SinglePlayerSession.Advance, new([])));
        for (int i = 0; i < 10000 && !update.Status.Terminal(); ++i)
        {
            if (update.Interaction is { } prompt) { Check(game.Player.Reply(prompt.Id, prompt.Spec.DefaultChoice ?? prompt.Spec.Choices[0]).Accepted); }
            Check(game.AdvanceOne()); update = game.Player.Result(update.Correlation.Command)!;
        }
        Check(update.Status == CommandStatus.Completed && game.NeedsInput);
    }
    private static void DeclaredTaskImageFlow()
    {
        foreach (bool accepted in new[] { false, true })
        {
            FoundationSuite.WithDeclaredScenarioOwner(DeclaredStepSource, (game, runtime) =>
            {
                EnterDeclaredHumanInput(game); int before = runtime.World.Civilizations[4].Gold;
                using var tasks = new DeclaredScenarioTasks(game, DeclaredMachine);
                for (int i = 0; i < 100 && !tasks.Commands.Any(id => game.Player.Result(id)?.Interaction is not null); ++i)
                { game.AdvanceOne(); tasks.Tick(); Check(!tasks.Failed, tasks.Failed ? string.Join("; ", DeclaredScenarioCheckpointCodec.Decode(tasks.Capture()).Tasks.Select(t => t.State.Error)) : ""); }
                var prompt = tasks.Commands.Select(id => game.Player.Result(id)?.Interaction).First(i => i is not null)!;
                Check(tasks.AtCheckpoint && runtime.World.Civilizations[4].Gold == before + 5);
                if (accepted) { Check(game.Player.Reply(prompt.Id, 0).Accepted); }
                byte[] bytes = tasks.Capture(); var saved = DeclaredScenarioCheckpointCodec.Decode(bytes);
                Check(bytes.SequenceEqual(DeclaredScenarioCheckpointCodec.Encode(saved))); Array.Fill(bytes, (byte)0);
                var view = new SinglePlayerDesktopState(new(-4, 31), new(new(2), new(78)), new(new(3), new(79)),
                    new(9), 4, true, new(new(11), new(80)), true, true);
                byte[] desktopBytes = DesktopScenarioCheckpointCodec.Encode(tasks.Capture(), view);
                var desktop = DesktopScenarioCheckpointCodec.Decode(desktopBytes);
                Check(desktop.View == view);
                Check(desktopBytes.SequenceEqual(DesktopScenarioCheckpointCodec.Encode(DeclaredScenarioCheckpointCodec.Encode(desktop.Engine), desktop.View)));
                saved = desktop.Engine; Array.Fill(desktopBytes, (byte)0);
                FoundationSuite.WithRestoredNativeOwnerState(saved.Owner, (restored, target) =>
                {
                    int factories = 0;
                    using var resumed = DeclaredScenarioTasks.Restore(restored.Game, restored.Scenarios, saved,
                        (source, limits, profile) => { ++factories; return DeclaredMachine(source, limits, profile); });
                    Check(factories == 0 && NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)));
                    if (!accepted) { Check(game.Player.Reply(prompt.Id, 0).Accepted && restored.Game.Player.Reply(prompt.Id, 0).Accepted); }
                    for (int i = 0; i < 100 && (tasks.Active || resumed.Active || game.Busy || restored.Game.Busy); ++i)
                    { game.AdvanceOne(); tasks.Tick(); restored.Game.AdvanceOne(); resumed.Tick(); }
                    Check(!tasks.Active && !resumed.Active && !resumed.Failed && !resumed.Cancelled && factories > 0);
                    Check(runtime.World.Civilizations[4].Gold == before + 18 && target.World.Civilizations[4].Gold == before + 18);
                    Check(tasks.Commands.SequenceEqual(resumed.Commands) && resumed.Commands.Count == 3);
                    Check(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)));
                    Check(runtime.GameplayRandom.Capture().Equals(target.GameplayRandom.Capture()));
                    var terminal = DeclaredScenarioCheckpointCodec.Decode(resumed.Capture());
                    FoundationSuite.WithRestoredNativeOwnerState(terminal.Owner, (final, finalRuntime) =>
                    {
                        using var complete = DeclaredScenarioTasks.Restore(final.Game, final.Scenarios, terminal,
                            (_, _, _) => throw new InvalidOperationException("Completed tasks must not create an interpreter"));
                        complete.Tick(); Check(!complete.Active && !final.Game.AdvanceOne());
                        Check(finalRuntime.World.Civilizations[4].Gold == before + 18);
                    });
                });
            }, stateVersion: 7);
        }
    }
    private static void DeclaredTaskImageScheduling()
    {
        const string source = "return function(s) if s.phase=='start' then return {next='done',data={},command='scenario.change-money civilization=4 amount=3'} else return {done=true,data={}} end end";
        FoundationSuite.WithDeclaredScenarioOwner(source, (game, runtime) =>
        {
            EnterDeclaredHumanInput(game); using var tasks = new DeclaredScenarioTasks(game, DeclaredMachine);
            tasks.Tick(); Check(!tasks.AtCheckpoint); tasks.TogglePause();
            for (int i = 0; i < 4; ++i) { tasks.Tick(); }
            Check(!tasks.AtCheckpoint && tasks.Commands.Count == 0); tasks.TogglePause();
            for (int i = 0; i < 30 && (tasks.Commands.Count == 0 || !tasks.AtCheckpoint); ++i) { tasks.Tick(); }
            Check(game.Busy && tasks.Commands.Count == 1 && tasks.AtCheckpoint);
            tasks.TogglePause(); Check(tasks.Paused); var saved = DeclaredScenarioCheckpointCodec.Decode(tasks.Capture());
            Check(saved.Next == 1 && saved.Tasks[0].State.Commands.Count == 1 && saved.Tasks[1].State.Commands.Count == 0);
            FoundationSuite.WithRestoredNativeOwnerState(saved.Owner, (restored, _) =>
            {
                using var resumed = DeclaredScenarioTasks.Restore(restored.Game, restored.Scenarios, saved, DeclaredMachine);
                Check(resumed.Paused); Check(restored.Game.AdvanceOne()); resumed.Tick(); Check(resumed.Commands.Count == 1);
                resumed.TogglePause();
                for (int i = 0; i < 30 && (resumed.Commands.Count == 1 || !resumed.AtCheckpoint); ++i) { resumed.Tick(); }
                var next = DeclaredScenarioCheckpointCodec.Decode(resumed.Capture());
                Check(next.Tasks[1].State.Commands.Count == 1 && next.Tasks[0].State.Status == ScriptStatus.Running);
                resumed.Cancel(); var cancelled = DeclaredScenarioCheckpointCodec.Decode(resumed.Capture());
                Check(cancelled.Tasks.All(t => t.State.Status == ScriptStatus.Cancelled));
            });
        }, stateVersion: 1, taskCount: 2);
    }
    private static void DeclaredTaskImageAdmission()
    {
        FoundationSuite.WithDeclaredScenarioOwner("scenario.wait()", (game, _) =>
        { EnterDeclaredHumanInput(game); using var tasks = new DeclaredScenarioTasks(game, DeclaredMachine); StepReject(() => tasks.Capture()); });
        FoundationSuite.WithDeclaredScenarioOwner("return function(s) return {done=true,data={}} end", (game, _) =>
        {
            EnterDeclaredHumanInput(game); using var tasks = new DeclaredScenarioTasks(game, DeclaredMachine);
            tasks.Tick(); Check(!tasks.AtCheckpoint); StepReject(() => tasks.Capture());
            for (int i = 0; i < 20 && !tasks.AtCheckpoint; ++i) { tasks.Tick(); }
            var bytes = tasks.Capture(); var saved = DeclaredScenarioCheckpointCodec.Decode(bytes);
            var emptyView = new SinglePlayerDesktopState(default, null, null, null, null, false, null, false, false);
            byte[] desktopBytes = DesktopScenarioCheckpointCodec.Encode(bytes, emptyView);
            Check(DesktopScenarioCheckpointCodec.Decode(desktopBytes).View == emptyView);
            desktopBytes[20 + bytes.Length] = 2; // First optional city presence byte.
            SHA256.HashData(desktopBytes.AsSpan(0, desktopBytes.Length - 32)).CopyTo(desktopBytes, desktopBytes.Length - 32);
            ImageReject(() => DesktopScenarioCheckpointCodec.Decode(desktopBytes));
            int cursor = 12 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8));
            foreach (var edit in new[] { (Offset: cursor, Value: 1), (Offset: cursor + 4, Value: 33) })
            {
                byte[] invalid = (byte[])bytes.Clone(); BinaryPrimitives.WriteInt32LittleEndian(invalid.AsSpan(edit.Offset), edit.Value);
                SHA256.HashData(invalid.AsSpan(0, invalid.Length - 32)).CopyTo(invalid, invalid.Length - 32);
                ImageReject(() => DeclaredScenarioCheckpointCodec.Decode(invalid));
            }
            bytes[^1] ^= 1; ImageReject(() => DeclaredScenarioCheckpointCodec.Decode(bytes));
            ImageReject(() => DeclaredScenarioCheckpointCodec.Encode(saved with { Next = 1 }));
            ImageReject(() => DeclaredScenarioCheckpointCodec.Encode(saved with { Tasks = new([]) }));
            var altered = saved with { Tasks = new([saved.Tasks[0] with { State = saved.Tasks[0].State with { StateVersion = 2 } }]) };
            FoundationSuite.WithRestoredNativeOwnerState(saved.Owner, (restored, _) =>
                ImageReject(() => DeclaredScenarioTasks.Restore(restored.Game, restored.Scenarios, altered,
                    (_, _, _) => throw new InvalidOperationException("Admission must precede interpreter creation"))));
        }, stateVersion: 1);
        static void ImageReject(Action action)
        { try { action(); } catch (InvalidDataException) { return; } throw new InvalidOperationException("Invalid task image was accepted"); }
    }
}
