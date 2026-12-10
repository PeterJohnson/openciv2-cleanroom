using System.Buffers.Binary;
using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S02 §9 / V03 §10: actual owner, Library recursion and prepared private decisions.
    public static void WithScenarioTechnologyOwner(Action<SinglePlayerGame, SessionRuntime, int> run, bool library = true, Action<JsonObject>? editText = null)
    {
        using var fixture = new LoadedOwnerFixture();
        if (library) PrepareNativeLibraryCity(fixture);
        using var game = StartNativeOwner(fixture, NativeOwnerSelection(fixture, [], configure: pack =>
        {
            if (editText is null) return;
            var document = NativeEspionageDocument(); editText(document);
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("government.en.json", document.ToJsonString());
        }));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        int other = PrepareNativeGrant(fixture.Candidate!, game.Player, library);
        run(game, fixture.Candidate!, other);
    }
    private static CommandRequest ScenarioTechnologyRequest(int civilization, int advance = AdvanceIds.Monarchy) =>
        new(SessionRuntime.ScenarioTechnology, new([
            new("civilization", new CommandValue.Civilization(new((byte)civilization))),
            new("advance", new CommandValue.Integer(advance))]));
    private static IScenarioClient TechnologyClient(SinglePlayerGame game, bool recipient = true) => game.BindScenario(
        ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioTechnology],
            recipient ? [new(game.Player.Identity.Participant, game.Player.Identity.Observer)] : []));

    private static void ScenarioTechnologyCommandOwner()
    {
        WithScenarioTechnologyOwner((game, runtime, _) =>
        {
            int human = game.Player.Identity.Observer.Value;
            var task = TechnologyClient(game);
            var request = ScenarioTechnologyRequest(human);
            Equal("command_not_available", game.Player.Submit(request).Code);
            Equal("invalid_advance", task.Submit(ScenarioTechnologyRequest(human, -1)).Code);
            using var recording = BeginFixtureNativeReplay(game);
            var command = task.Submit(request).Correlation.Command;
            WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
            {
                Equal(false, target.World.Civilizations[human].Advances.Contains(AdvanceIds.Monarchy));
                Equal(true, restored.Game.AdvanceOne());
                Equal(CommandStatus.Completed, restored.Scenarios[0].Result(command)!.Status);
                Equal((byte)1, target.World.Civilizations[human].NumAdvances);
                Equal(false, restored.Game.AdvanceOne());
            });
            Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Completed, task.Result(command)!.Status);
            Equal(Government.Despotism, runtime.World.Civilizations[human].Government); // source0 skips direct prompt
            command = task.Submit(request).Correlation.Command;
            Equal(true, game.AdvanceOne());
            Equal((byte)2, runtime.World.Civilizations[human].NumAdvances); // V03 duplicates retain their count effect
            WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
            {
                Equal(false, restored.Game.AdvanceOne());
                SameNativeReplayWorld(runtime, target);
            });
            WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
        });
    }

    private static void ScenarioTechnologyCommandDecisions()
    {
        foreach (bool library in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                foreach (int reply in new[] { -1, 0, 1 })
                {
                    WithScenarioTechnologyOwner((game, runtime, other) =>
                    {
                        var task = TechnologyClient(game);
                        using var recording = BeginFixtureNativeReplay(game);
                        var command = task.Submit(ScenarioTechnologyRequest(other)).Correlation.Command;
                        Equal(true, game.AdvanceOne());
                        var pending = task.Result(command)!;
                        Equal(CommandStatus.AwaitingInteraction, pending.Status);
                        Equal(1, pending.Committed.Count);
                        Equal(true, pending.Interaction!.Spec.Prompt.StartsWith(library ? "Begin a revolution" : "Receive an emissary", StringComparison.Ordinal));
                        Equal(0, game.Player.Result(command)!.Committed.Count);
                        void Answer(SinglePlayerGame owner) => Equal(true, reply < 0
                            ? owner.Player.Cancel(command).Accepted : owner.Player.Reply(pending.Interaction.Id, reply).Accepted);
                        if (accepted) Answer(game);
                        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                        WithRestoredNativeOwnerState(saved, (restored, target) =>
                        {
                            SameNativeReplayWorld(runtime, target);
                            Equal(task.Result(command), restored.Scenarios[0].Result(command));
                            if (!accepted)
                            {
                                Equal(false, restored.Game.AdvanceOne());
                                Answer(game); Answer(restored.Game);
                            }
                            Equal(true, game.AdvanceOne()); Equal(true, restored.Game.AdvanceOne());
                            Equal(CommandStatus.Completed, task.Result(command)!.Status);
                            Equal(task.Result(command), restored.Scenarios[0].Result(command));
                            SameNativeReplayWorld(runtime, target);
                            Equal((byte)1, target.World.Civilizations[other].NumAdvances);
                            Equal(false, restored.Game.AdvanceOne());
                            RoundTripNativeOwner(restored.Game.CaptureNativeScenarioOwner());
                        });
                        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                    }, library);
                }
    }

    private static void ScenarioTechnologyCommandFailures()
    {
        foreach (string mode in new[] { "dead", "barbarian", "cancel", "revoke", "denied-recipient", "revoke-prompt", "revoke-reply" })
        {
            WithScenarioTechnologyOwner((game, runtime, other) =>
            {
                var task = TechnologyClient(game, mode != "denied-recipient");
                var command = task.Submit(ScenarioTechnologyRequest(mode == "barbarian" ? 0 : other)).Correlation.Command;
                if (mode == "dead") runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(other, false);
                if (mode == "cancel") Equal(true, task.Cancel(command).Accepted);
                if (mode == "revoke") game.Revoke(task.Identity);
                while (game.AdvanceOne()) { }
                if (mode.StartsWith("revoke-", StringComparison.Ordinal))
                {
                    if (mode == "revoke-reply") Equal(true, game.Player.Reply(task.Result(command)!.Interaction!.Id, 1).Accepted);
                    game.Revoke(task.Identity);
                    var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    WithRestoredNativeOwnerState(saved, (restored, target) =>
                    {
                        Equal(true, game.AdvanceOne()); Equal(true, restored.Game.AdvanceOne());
                        SameNativeReplayWorld(runtime, target);
                        Equal((byte)1, target.World.Civilizations[other].NumAdvances);
                    });
                }
                else if (mode != "revoke")
                {
                    var result = task.Result(command)!;
                    Equal(mode == "denied-recipient" ? CommandStatus.Failed : mode == "cancel" ? CommandStatus.Cancelled : CommandStatus.Completed, result.Status);
                    Equal(mode == "denied-recipient" ? 1 : 0, result.Committed.Count);
                }
                Equal(mode.Contains("recipient", StringComparison.Ordinal) || mode.StartsWith("revoke-", StringComparison.Ordinal),
                    runtime.World.Civilizations[other].Advances.Contains(AdvanceIds.Monarchy));
                RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
            });
        }
    }

    private static void ScenarioTechnologyCommandCorruption()
    {
        WithScenarioTechnologyOwner((game, _, other) =>
        {
            var task = TechnologyClient(game);
            task.Submit(ScenarioTechnologyRequest(other)); Equal(true, game.AdvanceOne());
            var owner = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
            int start = owner.AsSpan().IndexOf("OC2CMD02"u8); Equal(true, start >= 4);
            int length = BinaryPrimitives.ReadInt32LittleEndian(owner.AsSpan(start - 4));
            var body = owner.AsSpan(start, length - 32).ToArray();
            body[7] = (byte)'1';
            Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal(body)));
            body[7] = (byte)'2';
            byte[] name = [.. Encoding.Unicode.GetBytes("advance"), (byte)ValueKind.Integer];
            int selector = body.AsSpan().IndexOf(name) + name.Length;
            BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(selector), AdvanceIds.Republic);
            Throws<InvalidDataException>(() => ScenarioCommandStateCodec.Decode(NativeRecordSeal(body)));
        });
    }
    private static void ScenarioTechnologyCommandHotseat()
    {
        using var fixture = new HotseatScenarioFixture(protect: false);
        var selection = NativeHotseatSelection(fixture, [], configure: pack =>
        {
            var task = ScenarioTaskInput(pack);
            task["operations"] = new JsonArray(SessionRuntime.ScenarioTechnology);
            DeclareScenarioTask(pack, task);
        }) with
        { EnableScripts = true };
        var game = StartNativeHotseat(fixture, selection).Game!;
        PumpHotseatOwner(game, () => game.CanSave);
        int other = PrepareNativeGrant(fixture.Runtime, game.Player!, false);
        var task = game.BindDeclaredScenarioScript("task.main");
        var command = task.Submit(ScenarioTechnologyRequest(other)).Correlation.Command;
        Equal(true, game.AdvanceOne());
        Equal(CommandStatus.AwaitingInteraction, task.Result(command)!.Status);
        var pending = game.CaptureNativeScenarioOwner();
        WithRestoredHotseatScenario(pending, (restored, target) =>
        {
            Equal(null, restored.Player); Equal(null, restored.Decision);
            Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
            var client = restored.RestoreDeclaredScenarioScript("task.main");
            var prompt = client.Result(command)!.Interaction!;
            Equal(0, restored.Player!.Result(command)!.Committed.Count);
            Equal(true, restored.Player.Reply(prompt.Id, 1).Accepted);
            var accepted = restored.CaptureNativeScenarioOwner();
            WithRestoredHotseatScenario(accepted, (again, final) =>
            {
                Equal(true, again.AnswerAccess(again.PendingAccess!, true));
                var finalClient = again.RestoreDeclaredScenarioScript("task.main");
                Equal(true, again.AdvanceOne()); Equal(true, restored.AdvanceOne());
                Equal(CommandStatus.Completed, finalClient.Result(command)!.Status);
                Equal((byte)1, final.World.Civilizations[other].NumAdvances);
                Sequence(NativeWorldCodec.Encode(target.World, target.Process), NativeWorldCodec.Encode(final.World, final.Process));
                Equal(true, again.CanSave);
                again.CaptureNativeScenarioOwner();
            });
        });
    }

}
