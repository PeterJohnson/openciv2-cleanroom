using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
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
    // S03 control changes revoke player authority while independently granted scenario tasks survive.
    private static void PlayerControlChange()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool paused in new[] { false, true })
            {
                void Run(SinglePlayerGame game, SessionRuntime runtime)
                {
                    if (!ordinary) { EnterDeclaredHumanInput(game); }
                    int live = 0;
                    using var tasks = new PlayerScenarioTasks(game, JointPlayerSource(), (source, limits, profile) =>
                    { live++; return new CountedStepMachine(DeclaredMachine(source, limits, profile), () => live--); });
                    var originalGrants = ordinary ? null : PlayerScenarioCheckpointCodec.Decode(tasks.Capture()).Scenario.Owner.Authorizations;
                    tasks.StartPlayer(); tasks.Tick();
                    Check(live == 1 && tasks.PlayerStatus == ScriptStatus.Running);
                    if (paused) { tasks.TogglePlayerPause(); }
                    Check(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var draft = game.Editor.InspectControl()!;
                    var incoming = draft.Civilizations.First(c => c.Alive && c.Slot.Value != 0 && c.Slot != game.Player.Identity.Observer).Slot;
                    Check(game.Editor.ApplyControl(new(ControlWorldEditKind.SetHuman, draft.Revision, incoming)).Accepted);
                    var committed = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    tasks.PlayerControlChanged();
                    Check(live == 0 && tasks.PlayerStatus is null && tasks.PlayerCommands.Count == 0 && tasks.CanCapture);
                    Check(committed.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)));
                    if (ordinary)
                    {
                        var captured = tasks.CaptureOrdinary();
                        Check(captured.Engine.PlayerAuthorizations.Count == 0);
                        var saved = PlayerScenarioCheckpointCodec.DecodeOrdinary(captured.Task, captured.Engine);
                        Check(saved.Player is null);
                        FoundationSuite.WithRestoredOrdinaryOwner(captured.Engine, (restored, _) =>
                        {
                            using var resumed = PlayerScenarioTasks.RestoreOrdinary(restored, captured.Engine, saved, DeclaredMachine);
                            resumed.Tick(); Check(resumed.PlayerStatus is null && restored.Game.Player.Identity.Observer == incoming);
                        });
                    }
                    else
                    {
                        var captured = PlayerScenarioCheckpointCodec.Decode(tasks.Capture());
                        Check(captured.Player is null && captured.Scenario.Owner.PlayerAuthorizations.Count == 0
                            && captured.Scenario.Owner.Authorizations.Equals(originalGrants) && tasks.ScenarioActive);
                        FoundationSuite.WithRestoredNativeOwnerState(captured.Scenario.Owner, (restored, _) =>
                        {
                            using var resumed = PlayerScenarioTasks.Restore(restored, captured, DeclaredMachine);
                            Check(resumed.CanCapture && resumed.PlayerStatus is null && resumed.ScenarioActive);
                            var client = restored.Scenarios.Single();
                            Check(client.Grant == originalGrants![0].Grant && client.Civilizations().Items.Count > 0);
                            // The old civilization's private recipient does not follow the new human.
                            Check(client.Grant.Recipients.Single().Civilization != restored.Game.Player.Identity.Observer);
                        });
                    }
                    // A fresh explicit Start binds the selected civilization and never resumes old data.
                    tasks.StartPlayer();
                    Check(tasks.PlayerStatus == ScriptStatus.Running && tasks.PlayerCommands.Count == 0);
                }
                if (ordinary) { FoundationSuite.WithOrdinaryOwner(Run); }
                else { FoundationSuite.WithDeclaredScenarioOwner(DeclaredStepSource, Run, stateVersion: 7); }
            }
    }
    private static void OrdinaryPlayerImageFlow()
    {
        foreach (bool accepted in new[] { false, true })
            FoundationSuite.WithOrdinaryOwner((game, runtime) =>
            {
                using var tasks = new PlayerScenarioTasks(game, JointPlayerSource(), DeclaredMachine);
                Check(tasks.CanCapture && tasks.PlayerStatus is null);
                tasks.StartPlayer();
                for (int i = 0; i < 120 && !tasks.PlayerCommands.Any(id => game.Player.Result(id)?.Interaction is not null); ++i)
                { PumpJoint(game, tasks); }
                var command = tasks.PlayerCommands.Single(); var prompt = game.Player.Result(command)!.Interaction!;
                tasks.TogglePlayerPause();
                if (accepted) { Check(game.Player.Reply(prompt.Id, 0).Accepted); }
                var capture = tasks.CaptureOrdinary();
                var engineBytes = NativeSinglePlayerOwnerStateCodec.Encode(capture.Engine);
                var engine = NativeSinglePlayerOwnerStateCodec.Decode(engineBytes);
                var saved = PlayerScenarioCheckpointCodec.DecodeOrdinary(capture.Task, engine);
                Check(capture.Task.SequenceEqual(PlayerScenarioCheckpointCodec.EncodeOrdinary(saved, engine)));
                Array.Fill(capture.Task, (byte)0);
                FoundationSuite.WithRestoredOrdinaryOwner(engine, (restored, target) =>
                {
                    using var resumed = PlayerScenarioTasks.RestoreOrdinary(restored, engine, saved, DeclaredMachine);
                    Check(resumed.PlayerStatus == ScriptStatus.Paused && resumed.CanCapture && !resumed.HasScenarios);
                    resumed.Tick(); Check(resumed.PlayerStatus == ScriptStatus.Paused);
                    var original = game.Player.Result(command)!; var returned = restored.Game.Player.Result(command)!;
                    Check(original with { Interaction = returned.Interaction } == returned);
                    Check(original.Interaction?.Id == returned.Interaction?.Id);
                    if (!accepted)
                    { Check(game.Player.Reply(prompt.Id, 0).Accepted && restored.Game.Player.Reply(prompt.Id, 0).Accepted); }
                    tasks.TogglePlayerPause(); resumed.TogglePlayerPause();
                    for (int i = 0; i < 100 && tasks.PlayerStatus == ScriptStatus.Running; ++i) { PumpJoint(game, tasks); }
                    for (int i = 0; i < 100 && resumed.PlayerStatus == ScriptStatus.Running; ++i) { PumpJoint(restored.Game, resumed); }
                    Check(tasks.PlayerStatus == ScriptStatus.Completed && resumed.PlayerStatus == ScriptStatus.Completed, resumed.PlayerError);
                    Check(tasks.PlayerCommands.Equals(resumed.PlayerCommands));
                    Check(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)));
                    Check(runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture());
                    var done = resumed.CaptureOrdinary();
                    FoundationSuite.WithRestoredOrdinaryOwner(done.Engine, (last, _) =>
                    {
                        using var final = PlayerScenarioTasks.RestoreOrdinary(last, done.Engine,
                            PlayerScenarioCheckpointCodec.DecodeOrdinary(done.Task, done.Engine), (_, _, _) => throw new Exception("Completed task restarted"));
                        final.Tick(); Check(final.PlayerStatus == ScriptStatus.Completed && final.CanStartPlayer);
                    });
                });
            });
    }
    private static void OrdinaryPlayerImageLifecycle()
    {
        FoundationSuite.WithOrdinaryOwner((game, _) =>
        {
            using var tasks = new PlayerScenarioTasks(game, JointPlayerSource(), DeclaredMachine);
            var ready = tasks.CaptureOrdinary();
            FoundationSuite.WithRestoredOrdinaryOwner(ready.Engine, (restored, _) =>
            {
                using var resumed = PlayerScenarioTasks.RestoreOrdinary(restored, ready.Engine,
                    PlayerScenarioCheckpointCodec.DecodeOrdinary(ready.Task, ready.Engine), DeclaredMachine);
                resumed.Tick(); Check(resumed.PlayerStatus is null && resumed.CanStartPlayer);
                resumed.StartPlayer(); resumed.Tick(); Check(!resumed.CanCapture);
                StepReject(() => resumed.CaptureOrdinary());
                for (int i = 0; i < 120 && !resumed.PlayerCommands.Any(id => restored.Game.Player.Result(id)?.Interaction is not null); ++i)
                { PumpJoint(restored.Game, resumed); }
                resumed.CancelPlayer(); Check(resumed.PlayerStatus == ScriptStatus.Cancelled);
                var cancelled = resumed.CaptureOrdinary();
                FoundationSuite.WithRestoredOrdinaryOwner(cancelled.Engine, (target, _) =>
                {
                    using var final = PlayerScenarioTasks.RestoreOrdinary(target, cancelled.Engine,
                        PlayerScenarioCheckpointCodec.DecodeOrdinary(cancelled.Task, cancelled.Engine), DeclaredMachine);
                    Check(!final.CanStartPlayer); Check(target.Game.AdvanceOne()); Check(final.CanStartPlayer);
                    final.StartPlayer(); Check(final.PlayerStatus == ScriptStatus.Running && final.PlayerCommands.Count == 0);
                });
            });
        });
    }
    private static void OrdinaryPlayerImageAdmission()
    {
        FoundationSuite.WithOrdinaryOwner((game, _) =>
        {
            using var tasks = new PlayerScenarioTasks(game, JointPlayerSource(), DeclaredMachine);
            tasks.StartPlayer();
            for (int i = 0; i < 120 && !tasks.PlayerCommands.Any(id => game.Player.Result(id)?.Interaction is not null); ++i)
            { PumpJoint(game, tasks); }
            var capture = tasks.CaptureOrdinary(); var saved = PlayerScenarioCheckpointCodec.DecodeOrdinary(capture.Task, capture.Engine);
            JointImageReject(() => PlayerScenarioCheckpointCodec.EncodeOrdinary(saved with { Definition = saved.Definition with { Source = "return function(s) return {done=true} end" } }, capture.Engine));
            JointImageReject(() => PlayerScenarioCheckpointCodec.EncodeOrdinary(saved with { Definition = saved.Definition with { StateVersion = 2 } }, capture.Engine));
            JointImageReject(() => PlayerScenarioCheckpointCodec.EncodeOrdinary(saved with { Player = null }, capture.Engine));
            var corrupt = (byte[])capture.Task.Clone(); corrupt[^1] ^= 1;
            JointImageReject(() => PlayerScenarioCheckpointCodec.DecodeOrdinary(corrupt, capture.Engine));
            foreach (int length in new[] { 0, 7, 52, capture.Task.Length - 1 })
            { JointImageReject(() => PlayerScenarioCheckpointCodec.DecodeOrdinary(capture.Task.AsSpan(0, length), capture.Engine)); }
            var extra = game.Bind(ControllerKind.Automation); Check(!tasks.CanCapture); game.Revoke(extra.Identity);
            FoundationSuite.WithRestoredOrdinaryOwner(capture.Engine, (restored, _) =>
            {
                restored.Players[0].Submit(new("missing", new([])));
                StepReject(() => PlayerScenarioTasks.RestoreOrdinary(restored, capture.Engine, saved, DeclaredMachine));
            });
        });
    }
    private static PlayerStepSource JointPlayerSource() => new("Player 世界", """
        return function(s)
          assert(scenario==nil and game.command==nil)
          if s.phase=='start' then return {next='dialog',data={count=1}}
          elseif s.phase=='dialog' then return {next='finish',data=s.data,command=
        """ + JsonValue.Create(PlayerStepDialog)!.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + """
        }
          else assert(s.previous.status=='Completed' and s.previous.result.choice=='go'); return {done=true,data=s.data} end
        end
        """, 3);
    private sealed class CountedStepMachine(IScriptMachine machine, Action release) : IScriptMachine
    {
        private bool disposed;
        public ScriptMachineResult Resume(JsonNode? reply) => machine.Resume(reply);
        public void Dispose() { if (disposed) { return; } disposed = true; try { machine.Dispose(); } finally { release(); } }
    }
    private static void PumpJoint(SinglePlayerGame game, PlayerScenarioTasks tasks)
    {
        foreach (var command in tasks.PlayerCommands.Concat(tasks.ScenarioCommands))
        {
            if (game.Player.Result(command)?.Interaction is { } prompt)
            { Check(game.Player.Reply(prompt.Id, 0).Accepted); }
        }
        game.AdvanceOne(); tasks.Tick();
    }
    private static void PlayerScenarioImageFlow()
    {
        foreach (bool accepted in new[] { false, true })
        {
            FoundationSuite.WithDeclaredScenarioOwner(DeclaredStepSource, (game, runtime) =>
            {
                EnterDeclaredHumanInput(game); int before = runtime.World.Civilizations[4].Gold, live = 0, factories = 0;
                IScriptMachine Machine(string text, ScriptLimits budget, ScriptProfile profile)
                {
                    Check(++live == 1, "Competing step interpreters"); ++factories;
                    return new CountedStepMachine(DeclaredMachine(text, budget, profile), () => --live);
                }
                using var tasks = new PlayerScenarioTasks(game, JointPlayerSource(), Machine);
                Check(tasks.PlayerStatus is null && tasks.CanStartPlayer && tasks.CanCapture && factories == 0);
                tasks.StartPlayer();
                for (int i = 0; i < 150 && !tasks.PlayerCommands.Any(id => game.Player.Result(id)?.Interaction is not null); ++i)
                { game.AdvanceOne(); tasks.Tick(); Check(tasks.PlayerStatus == ScriptStatus.Running, tasks.PlayerError); }
                var prompt = game.Player.Result(tasks.PlayerCommands.Single())!.Interaction!;
                Check(runtime.World.Civilizations[4].Gold == before + 5 && tasks.CanCapture && live == 0);
                tasks.TogglePlayerPause(); tasks.ToggleScenarioPause();
                if (accepted) { Check(game.Player.Reply(prompt.Id, 0).Accepted); }
                byte[] bytes = tasks.Capture(); var saved = PlayerScenarioCheckpointCodec.Decode(bytes);
                var view = new SinglePlayerDesktopState(new(-8, 9), new(new(0), new(2)), new(new(1), new(3)), new(4), 5, true, new(new(6), new(7)), true, false);
                byte[] desktopBytes = DesktopScenarioCheckpointCodec.EncodePlayer(bytes, view);
                var desktop = DesktopScenarioCheckpointCodec.DecodePlayer(desktopBytes);
                Check(desktop.View == view && DesktopScenarioCheckpointCodec.RecognizesPlayer(desktopBytes));
                Check(desktopBytes.SequenceEqual(DesktopScenarioCheckpointCodec.EncodePlayer(PlayerScenarioCheckpointCodec.Encode(desktop.Engine), desktop.View)));
                JointImageReject(() => DesktopScenarioCheckpointCodec.Decode(desktopBytes));
                Check(bytes.SequenceEqual(PlayerScenarioCheckpointCodec.Encode(saved))); Array.Fill(bytes, (byte)0);
                Check(saved.Player?.Status == ScriptStatus.Paused && saved.Scenario.Tasks[0].State.Status == ScriptStatus.Paused);
                FoundationSuite.WithRestoredNativeOwnerState(saved.Scenario.Owner, (restored, target) =>
                {
                    int oldFactories = factories;
                    using var resumed = PlayerScenarioTasks.Restore(restored, saved, Machine);
                    Check(factories == oldFactories && resumed.PlayerStatus == ScriptStatus.Paused && resumed.ScenarioPaused);
                    for (int i = 0; i < 5; ++i) { resumed.Tick(); }
                    Check(factories == oldFactories && resumed.CanCapture && live == 0);
                    if (!accepted) { Check(game.Player.Reply(prompt.Id, 0).Accepted && restored.Game.Player.Reply(prompt.Id, 0).Accepted); }
                    tasks.TogglePlayerPause(); tasks.ToggleScenarioPause(); resumed.TogglePlayerPause(); resumed.ToggleScenarioPause();
                    // Run each owner independently; both must follow the retained joint schedule.
                    for (int i = 0; i < 200 && (tasks.PlayerStatus == ScriptStatus.Running || tasks.ScenarioActive || game.Busy); ++i)
                    { PumpJoint(game, tasks); }
                    for (int i = 0; i < 200 && (resumed.PlayerStatus == ScriptStatus.Running || resumed.ScenarioActive || restored.Game.Busy); ++i)
                    { PumpJoint(restored.Game, resumed); }
                    Check(tasks.PlayerStatus == ScriptStatus.Completed && resumed.PlayerStatus == ScriptStatus.Completed, resumed.PlayerError);
                    Check(!tasks.ScenarioActive && !resumed.ScenarioActive && !resumed.ScenarioFailed && live == 0);
                    Check(runtime.World.Civilizations[4].Gold == before + 18 && target.World.Civilizations[4].Gold == before + 18);
                    Check(tasks.PlayerCommands.Equals(resumed.PlayerCommands) && tasks.ScenarioCommands.Equals(resumed.ScenarioCommands));
                    Check(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)));
                    Check(runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture());
                    Check(runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture());
                    var complete = PlayerScenarioCheckpointCodec.Decode(resumed.Capture());
                    FoundationSuite.WithRestoredNativeOwnerState(complete.Scenario.Owner, (last, _) =>
                    {
                        using var finished = PlayerScenarioTasks.Restore(last, complete, (_, _, _) => throw new InvalidOperationException("Completed task restarted"));
                        finished.Tick(); Check(finished.PlayerStatus == ScriptStatus.Completed && !finished.ScenarioActive && finished.CanCapture);
                    }, complete.Scenario.Owner.PlayerAuthorizations);
                }, saved.Scenario.Owner.PlayerAuthorizations);
            }, stateVersion: 7);
        }
    }
    private static void PlayerScenarioImageLifecycle()
    {
        FoundationSuite.WithDeclaredScenarioOwner("return function(s) return {done=true,data={}} end", (game, _) =>
        {
            EnterDeclaredHumanInput(game); int factories = 0;
            using var tasks = new PlayerScenarioTasks(game, JointPlayerSource(), (text, budget, profile) =>
            { ++factories; return DeclaredMachine(text, budget, profile); });
            var ready = PlayerScenarioCheckpointCodec.Decode(tasks.Capture());
            Check(ready.Player is null && ready.Scenario.Tasks.Count == 0 && ready.Scenario.Owner.PlayerAuthorizations.Count == 0);
            FoundationSuite.WithRestoredNativeOwnerState(ready.Scenario.Owner, (restored, _) =>
            {
                using var resumed = PlayerScenarioTasks.Restore(restored, ready, DeclaredMachine);
                resumed.Tick(); Check(resumed.PlayerStatus is null && resumed.CanStartPlayer && factories == 0);
                resumed.StartPlayer(); resumed.Tick(); Check(!resumed.CanCapture);
                StepReject(() => resumed.Capture()); resumed.TogglePlayerPause(); resumed.Tick(); Check(resumed.CanCapture);
                var paused = PlayerScenarioCheckpointCodec.Decode(resumed.Capture());
                Check(paused.Player is { Status: ScriptStatus.Paused, Resumes: 1, Attempts: 0 });
                FoundationSuite.WithRestoredNativeOwnerState(paused.Scenario.Owner, (pausedOwner, _) =>
                {
                    using var pausedTasks = PlayerScenarioTasks.Restore(pausedOwner, paused,
                        (_, _, _) => throw new Exception("Paused task started an interpreter"));
                    pausedTasks.Tick();
                    Check(pausedTasks.CanCapture && pausedTasks.PlayerStatus == ScriptStatus.Paused && pausedTasks.PlayerCommands.Count == 0);
                }, paused.Scenario.Owner.PlayerAuthorizations);
                resumed.TogglePlayerPause();
                for (int i = 0; i < 80 && !resumed.PlayerCommands.Any(id => restored.Game.Player.Result(id)?.Interaction is not null); ++i)
                { restored.Game.AdvanceOne(); resumed.Tick(); }
                Check(resumed.CanCapture);
                var command = resumed.PlayerCommands.Single(); resumed.CancelPlayer(); Check(resumed.PlayerStatus == ScriptStatus.Cancelled);
                var cancelled = PlayerScenarioCheckpointCodec.Decode(resumed.Capture());
                FoundationSuite.WithRestoredNativeOwnerState(cancelled.Scenario.Owner, (target, _) =>
                {
                    using var final = PlayerScenarioTasks.Restore(target, cancelled, DeclaredMachine);
                    Check(final.PlayerStatus == ScriptStatus.Cancelled && !final.CanStartPlayer);
                    Check(target.Game.AdvanceOne()); Check(final.CanStartPlayer);
                    final.StartPlayer(); Check(final.PlayerStatus == ScriptStatus.Running && final.PlayerCommands.Count == 0);
                    Check(target.Game.Player.Result(command)!.Status == CommandStatus.Completed);
                }, cancelled.Scenario.Owner.PlayerAuthorizations);
            });
        }, enabled: false, stateVersion: 1);
        FoundationSuite.WithDeclaredScenarioOwner("scenario.wait()", (game, _) =>
        {
            EnterDeclaredHumanInput(game); using var tasks = new PlayerScenarioTasks(game, JointPlayerSource(), DeclaredMachine);
            Check(!tasks.CanCapture); StepReject(() => tasks.Capture());
        });
    }
    private static void PlayerScenarioImageAdmission()
    {
        FoundationSuite.WithDeclaredScenarioOwner("return function(s) return {done=true,data={}} end", (game, _) =>
        {
            EnterDeclaredHumanInput(game); using var tasks = new PlayerScenarioTasks(game, JointPlayerSource(), DeclaredMachine);
            tasks.StartPlayer();
            for (int i = 0; i < 80 && !tasks.PlayerCommands.Any(id => game.Player.Result(id)?.Interaction is not null); ++i)
            { game.AdvanceOne(); tasks.Tick(); }
            var saved = PlayerScenarioCheckpointCodec.Decode(tasks.Capture());
            JointImageReject(() => PlayerScenarioCheckpointCodec.Encode(saved with { Definition = saved.Definition with { Source = saved.Definition.Source + " " } }));
            JointImageReject(() => PlayerScenarioCheckpointCodec.Encode(saved with { Definition = saved.Definition with { StateVersion = 99 } }));
            JointImageReject(() => PlayerScenarioCheckpointCodec.Encode(saved with { Player = null }));
            JointImageReject(() => PlayerScenarioCheckpointCodec.Encode(saved with { Player = saved.Player! with { Identity = saved.Player.Identity with { Access = AccessClass.Developer } } }));
            var extra = game.Bind(ControllerKind.Automation); Check(!tasks.CanCapture); StepReject(() => tasks.Capture()); game.Revoke(extra.Identity);
            byte[] bytes = tasks.Capture(); int nameLength = 12 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(8));
            var view = new SinglePlayerDesktopState(default, null, null, null, null, false, null, false, false);
            byte[] desktop = DesktopScenarioCheckpointCodec.EncodePlayer(bytes, view);
            Check(DesktopScenarioCheckpointCodec.DecodePlayer(desktop).View == view);
            foreach (int count in new[] { 0, 8, desktop.Length - 1 })
            { JointImageReject(() => DesktopScenarioCheckpointCodec.DecodePlayer(desktop.AsSpan(0, count))); }
            byte[] malformed = (byte[])desktop.Clone(); malformed[12 + bytes.Length + 8] = 2;
            SHA256.HashData(malformed.AsSpan(0, malformed.Length - 32)).CopyTo(malformed, malformed.Length - 32);
            JointImageReject(() => DesktopScenarioCheckpointCodec.DecodePlayer(malformed));
            malformed = (byte[])desktop.Clone(); BinaryPrimitives.WriteInt32LittleEndian(malformed.AsSpan(8), int.MaxValue);
            SHA256.HashData(malformed.AsSpan(0, malformed.Length - 32)).CopyTo(malformed, malformed.Length - 32);
            JointImageReject(() => DesktopScenarioCheckpointCodec.DecodePlayer(malformed));
            Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(nameLength), 1025));
            Reject(b => b[nameLength + 4] = 0xff); // Invalid UTF-8.
            int sourceLength = nameLength + 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(nameLength));
            int version = sourceLength + 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(sourceLength));
            Reject(b => BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(version), 0));
            Reject(b => b[version + 4] = 2); Reject(b => b[version + 5] = 2);
            foreach (int count in new[] { 0, 8, bytes.Length - 1 }) { JointImageReject(() => PlayerScenarioCheckpointCodec.Decode(bytes.AsSpan(0, count))); }
            FoundationSuite.WithRestoredNativeOwnerState(saved.Scenario.Owner, (restored, _) =>
            {
                JointImageReject(() => PlayerScenarioTasks.Restore(restored with { Players = new([]) }, saved,
                    (_, _, _) => throw new InvalidOperationException("Invalid task image executed")));
            }, saved.Scenario.Owner.PlayerAuthorizations);
            // A task checkpoint predating a later submission on the same saved lease must reject.
            FoundationSuite.WithRestoredNativeOwnerState(saved.Scenario.Owner, (restored, _) =>
            {
                restored.Players[0].Submit(PlayerDialog.Request("{}"));
                StepReject(() => PlayerScenarioTasks.Restore(restored, saved, DeclaredMachine));
            }, saved.Scenario.Owner.PlayerAuthorizations);
            void Reject(Action<byte[]> edit)
            {
                var invalid = (byte[])bytes.Clone(); edit(invalid);
                SHA256.HashData(invalid.AsSpan(0, invalid.Length - 32)).CopyTo(invalid, invalid.Length - 32);
                JointImageReject(() => PlayerScenarioCheckpointCodec.Decode(invalid));
            }
        }, stateVersion: 1);
    }
    private static void JointImageReject(Action action)
    { try { action(); } catch (InvalidDataException) { return; } throw new InvalidOperationException("Invalid joint image accepted"); }
}
