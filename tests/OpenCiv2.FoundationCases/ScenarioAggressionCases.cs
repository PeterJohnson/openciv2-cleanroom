using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S02 §9 and V04 force-war: authored logical expectations, not executable captures.
    private static void PrepareScenarioAggression(GameState world, bool contact)
    {
        world.Globals.CivsAlive = world.Globals.CivsAlive.With(1).With(2);
        world.Civilizations[1].Treaties[2] = new() { Contact = contact, Peace = true, HostileIntent = true, BrokenTreaty = true };
        world.Civilizations[2].Treaties[1] = new() { Contact = contact, Peace = true };
    }
    public static void WithScenarioAggressionOwner(Action<SinglePlayerGame, SessionRuntime> run, bool contact = true)
        => WithNativeScenarioOwner((game, runtime) =>
        {
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            PrepareScenarioAggression(runtime.World, contact);
            run(game, runtime);
        });
    private static CommandRequest ScenarioAggressionRequest(byte who = 1, byte whom = 2) => new(SessionRuntime.ScenarioAggression,
        new([new("who", new CommandValue.Civilization(new(who))), new("whom", new CommandValue.Civilization(new(whom)))]));
    private static void ScenarioAggressionOwner()
    {
        foreach (bool contact in new[] { false, true })
        {
            WithScenarioAggressionOwner((game, runtime) =>
            {
                var task = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioAggression]));
                var request = ScenarioAggressionRequest();
                Equal("command_not_available", game.Player.Submit(request).Code);
                using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript);
                var random = runtime.GameplayRandom.Capture();
                var command = task.Submit(request); Equal(CommandStatus.Pending, command.Status);
                WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, other) =>
                {
                    Equal(true, other.World.Civilizations[1].Treaties[2].Peace);
                    Equal(true, restored.Game.AdvanceOne());
                    Equal(false, other.World.Civilizations[1].Treaties[2].Peace);
                    Equal(contact, other.World.Civilizations[1].Treaties[2].War);
                    Equal(false, restored.Game.AdvanceOne());
                });
                Equal(true, game.AdvanceOne());
                var result = task.Result(command.Correlation.Command)!;
                Equal(CommandStatus.Completed, result.Status);
                Equal(new CommandValue.Integer(contact ? 1 : 0), CommandDescriptor.Value(result.Result, "result"));
                Equal(new CommandValue.Boolean(true), CommandDescriptor.Value(result.Result, "invoked"));
                Equal(1, result.Committed.Count); Equal(request.Arguments, result.Committed[0].Values);
                Equal(false, runtime.World.Civilizations[1].Treaties[2].Peace);
                Equal(false, runtime.World.Civilizations[1].Treaties[2].HostileIntent);
                Equal(contact, runtime.World.Civilizations[1].Treaties[2].War);
                Equal(contact, runtime.World.Civilizations[1].Treaties[2].SneakAttack);
                Equal(random, runtime.GameplayRandom.Capture());
                // Validate semantic relationships even with a recomputed component checksum.
                byte[] ownerBytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                int start = ownerBytes.AsSpan().IndexOf("OC2CMD01"u8);
                Equal(true, start >= 4);
                int length = BinaryPrimitives.ReadInt32LittleEndian(ownerBytes.AsSpan(start - 4));
                byte[] body = ownerBytes.AsSpan(start, length - 32).ToArray();
                byte[] invoked = [.. Encoding.Unicode.GetBytes("invoked"), (byte)ValueKind.Boolean, 1];
                int flag = body.AsSpan().IndexOf(invoked); Equal(true, flag >= 0);
                body[flag + invoked.Length - 1] = 0;
                Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal(body)));
                body[flag + invoked.Length - 1] = 1;
                byte[] resultName = [.. Encoding.Unicode.GetBytes("result"), (byte)ValueKind.Integer];
                int number = body.AsSpan().IndexOf(resultName); Equal(true, number >= 0);
                BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(number + resultName.Length), 2);
                Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal(body)));
                command = task.Submit(request); Equal(true, game.AdvanceOne());
                Equal(new CommandValue.Integer(0), CommandDescriptor.Value(task.Result(command.Correlation.Command)!.Result, "result"));
                WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, other) =>
                {
                    Equal(false, restored.Game.AdvanceOne()); SameNativeReplayWorld(runtime, other);
                    Equal(1, restored.Scenarios[0].Result(command.Correlation.Command)!.Committed.Count);
                });
                WithReplayedNativeScenario(recording.Capture(), (_, other) => SameNativeReplayWorld(runtime, other));
            }, contact);
        }
    }
    private static void ScenarioAggressionCommandAdmission()
    {
        foreach (string mode in new[] { "barbarian", "dead-who", "dead-whom", "cancel", "revoke", "same" })
        {
            WithScenarioAggressionOwner((game, runtime) =>
            {
                var task = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioAggression]));
                var denied = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, []));
                var request = ScenarioAggressionRequest(mode == "barbarian" ? (byte)0 : (byte)1, mode == "same" ? (byte)1 : (byte)2);
                Equal("command_not_available", denied.Submit(request).Code);
                var command = task.Submit(request);
                if (mode.StartsWith("dead-", StringComparison.Ordinal))
                { runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(mode == "dead-who" ? 1 : 2, false); }
                if (mode == "cancel") { Equal(true, task.Cancel(command.Correlation.Command).Accepted); }
                if (mode == "revoke") { game.Revoke(task.Identity); }
                while (game.AdvanceOne()) { }
                Equal(true, runtime.World.Civilizations[1].Treaties[2].Peace);
                if (mode == "revoke") { Throws<AccessException>(() => task.Result(command.Correlation.Command)); return; }
                var result = task.Result(command.Correlation.Command)!;
                Equal(mode == "cancel" ? CommandStatus.Cancelled : CommandStatus.Completed, result.Status);
                Equal(mode == "same" ? 1 : 0, result.Committed.Count);
                if (mode != "cancel")
                { Equal(new CommandValue.Boolean(mode == "same"), CommandDescriptor.Value(result.Result, "invoked")); }
            });
        }
    }
    private static void ScenarioAggressionHotseat()
    {
        using var f = new HotseatScenarioFixture(protect: false);
        var selection = NativeHotseatSelection(f, [], configure: pack =>
        {
            var task = ScenarioTaskInput(pack);
            task["operations"] = new JsonArray(SessionRuntime.ScenarioAggression);
            DeclareScenarioTask(pack, task);
        }) with
        { EnableScripts = true };
        var game = StartNativeHotseat(f, selection).Game!;
        PumpHotseatOwner(game, () => game.CanSave);
        PrepareScenarioAggression(f.Runtime.World, true);
        f.Runtime.World.Civilizations[1].Treaties[2].Alliance = true;
        f.Runtime.World.Civilizations[2].Treaties[1].Alliance = true;
        var task = game.BindDeclaredScenarioScript("task.main");
        var command = task.Submit(ScenarioAggressionRequest());
        var saved = game.CaptureNativeScenarioOwner();
        WithRestoredHotseatScenario(saved, (restored, runtime) =>
        {
            Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
            var resumed = restored.RestoreDeclaredScenarioScript("task.main");
            Equal(true, restored.AdvanceOne());
            Equal(CommandStatus.Completed, resumed.Result(command.Correlation.Command)!.Status);
            Equal(true, runtime.World.Civilizations[1].Treaties[2].War);
            Equal(false, runtime.World.Civilizations[1].Treaties[2].Peace);
            Equal(true, restored.CanSave);
        });
    }
}
