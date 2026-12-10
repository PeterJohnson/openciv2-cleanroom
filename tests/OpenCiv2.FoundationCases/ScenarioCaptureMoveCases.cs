using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static void WithDesktopScenarioCaptureMove(Action<SinglePlayerGame, SessionRuntime, UnitTarget, CityTarget> run, Action<JsonObject>? editText = null)
    {
        using var fixture = new LoadedOwnerFixture();
        ConfigureScenarioRuleCapture(fixture);
        var saved = ClassicFiles.DecodeStoredSave(fixture.Bytes);
        fixture.Bytes = ClassicFiles.EncodeStoredSave(saved with
        {
            Globals = saved.Globals with { AdvanceKnownBy = new(new byte[RuleLimits.Advances]) },
            Civilizations = new(saved.Civilizations.Select(civ => civ with { Advances = new(new byte[civ.Advances.Count]), NumAdvances = 0 }))
        });
        using var game = StartNativeOwner(fixture, NativeOwnerSelection(fixture, [], selectedBundle: ScenarioVariableBundle(), configure: pack =>
        {
            if (editText is not null)
            {
                var document = NativeThroneDocument(); editText(document);
                pack.Manifest["files"]!["text"]!["en"] = pack.Source("capture-text.en.json", document.ToJsonString());
            }
            pack.Manifest["files"]!["events"] = pack.Source("capture-events.json", new JsonObject
            {
                ["format"] = "openciv2-events/1",
                ["events"] = new JsonArray(NativeEventRow("""{"type":"cityTaken","cityName":"Last Citadel","attacker":{"special":"anybody"},"defender":{"special":"anybody"}}""",
                    """{"changeTreasury":{"receiver":{"civilizationSlot":4},"amount":17},"showText":{"lines":["Capture event applied"]}}""", true))
            }.ToJsonString());
        }) with
        { EnableScripts = true });
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var runtime = fixture.Candidate!;
        var unit = game.Player.OwnUnits().Records.Single();
        var city = new CityTarget(new(1), runtime.World.Entities.Cities.Storage[1].Token);
        run(game, runtime, new(unit.Slot, unit.Token), city);
    }

    public static void CompareScenarioCaptureOwners(NativeScenarioOwnerState first, NativeScenarioOwnerState second)
        => WithRestoredNativeOwnerState(first, (a, left) => WithRestoredNativeOwnerState(second, (b, right) =>
        {
            SameArrivalMoveWorld(left, right);
            Equal(a.Game.Player.ObserveNotices(), b.Game.Player.ObserveNotices());
            var nativeCaptures = a.Game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("movement.capture-capture", StringComparison.Ordinal));
            if (nativeCaptures != 0) Equal(1, nativeCaptures);
            Equal(first.PendingPlayerCommand, second.PendingPlayerCommand);
            if (first.PendingPlayerCommand is { } command)
                Equal(a.Game.Player.Result(command), b.Game.Player.Result(command));
        }));

    private static void ScenarioCaptureMoveResume()
    {
        foreach (bool open in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                foreach (bool cancel in new[] { false, true })
                    WithDesktopScenarioCaptureMove((game, runtime, unit, city) =>
                    {
                        using var recording = BeginFixtureNativeReplay(game);
                        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.Variables, [SessionRuntime.ScenarioSetBoolean]));
                        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
                        if (!open) RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(false)));
                        var command = ReachCaptureMoveWindow(game, unit);
                        var prompt = game.Player.Result(command)!.Interaction!;
                        Equal(city, prompt.Spec.CityReport!.City);
                        Equal(open ? -BuildingIds.Bank : UnitTypeIds.Warriors, (int)runtime.World.Entities.Cities.At(city.Slot).Production);
                        Equal(true, runtime.World.Events.Collection.At(0).Values.Actions.Consumed);
                        int capturedGold = runtime.World.Civilizations[4].Gold;
                        int capturedSize = runtime.World.Entities.Cities.At(city.Slot).Size;
                        int capturedCount = runtime.World.Civilizations[4].CityCount;
                        var random = runtime.GameplayRandom.Capture();
                        if (accepted) Equal(true, Answer(game).Accepted);
                        Equal(true, game.CanCaptureNativeScenarioOwner);
                        var bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                        Equal("OC2OWN19", Encoding.ASCII.GetString(bytes, 0, 8));
                        var checkpoint = NativeScenarioOwnerStateCodec.Decode(bytes);
                        Equal(command, checkpoint.PendingPlayerCommand!.Value);
                        BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(checkpoint));
                        WithRestoredNativeOwnerState(checkpoint, (restoration, state) =>
                        {
                            var restored = restoration.Game;
                            SameArrivalMoveWorld(runtime, state);
                            Equal(game.Player.Result(command), restored.Player.Result(command));
                            Equal(game.Player.Updates(), restored.Player.Updates());
                            if (!accepted)
                            {
                                Equal(false, restored.AdvanceOne());
                                Equal(prompt, restored.Player.Result(command)!.Interaction);
                                Equal(true, Answer(game).Accepted);
                                Equal(true, Answer(restored).Accepted);
                            }
                            Equal(false, restored.Player.Reply(prompt.Id, 0).Accepted);
                            for (int i = 0; i < 100 && !game.Player.Result(command)!.Status.Terminal(); ++i)
                            { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                            Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                            Equal(game.Player.Result(command), restored.Player.Result(command));
                            SameArrivalMoveWorld(runtime, state);
                            Equal(random, state.GameplayRandom.Capture());
                            Equal(capturedGold, state.World.Civilizations[4].Gold);
                            Equal(capturedSize, (int)state.World.Entities.Cities.At(city.Slot).Size);
                            Equal(capturedCount, (int)state.World.Civilizations[4].CityCount);
                            Equal(true, state.World.Events.Collection.At(0).Values.Actions.Consumed);
                            Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "unit.move.completed"));
                            Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "movement.completed"));
                            Equal(false, state.World.UnitMovementActive);
                            Equal(false, restored.AdvanceOne());
                            Equal(true, restored.CanCaptureNativeScenarioOwner);
                        });
                        WithReplayedNativeScenario(recording.Capture(), (_, state) => SameArrivalMoveWorld(runtime, state));
                        InputReceipt Answer(SinglePlayerGame owner) => cancel ? owner.Player.Cancel(command) : owner.Player.Reply(prompt.Id, 0);
                    });
    }

    private static void ScenarioCaptureMoveAdmission() => WithDesktopScenarioCaptureMove((game, runtime, unit, city) =>
    {
        var command = game.Player.Submit(ArrivalMoveRequest(unit)).Correlation.Command;
        Equal(false, game.CanCaptureNativeScenarioOwner);
        Throws<InvalidOperationException>(() => game.CaptureNativeScenarioOwner());
        bool eventSeen = false;
        for (int i = 0; i < 100; ++i)
        {
            var update = game.Player.Result(command)!;
            if (update.Interaction is { } prompt)
            {
                if (prompt.Spec.CityReport is not null) break;
                Equal(false, game.CanCaptureNativeScenarioOwner);
                if (prompt.Spec.Prompt == "Capture event applied") eventSeen = true;
                Equal(true, game.Player.Reply(prompt.Id, prompt.Spec.Prompt.StartsWith("Attack the ", StringComparison.Ordinal) ? 1 : prompt.Spec.Choices[0]).Accepted);
            }
            Equal(false, update.Status.Terminal());
            Equal(true, game.AdvanceOne());
        }
        Equal(true, eventSeen);
        Equal(true, game.CanCaptureNativeScenarioOwner);
        var pending = game.Player.Result(command)!.Interaction!;
        var outsider = runtime.AddParticipant(new(2));
        var observer = runtime.Bind(outsider, ControllerKind.Scripted);
        Equal(null, observer.Result(command));
        Equal(false, observer.Reply(pending.Id, 0).Accepted);
        Equal(false, game.CanCaptureNativeScenarioOwner);
        runtime.Revoke(observer.Identity.Controller); runtime.RemoveParticipant(outsider);
        var automation = game.Bind(ControllerKind.Automation);
        Equal(false, game.CanCaptureNativeScenarioOwnerWithPlayers(new([automation.Identity])));
        game.Revoke(automation.Identity);
        var image = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
        foreach (string version in new[] { "01", "15", "18" })
        {
            var bad = image[..^32]; Encoding.ASCII.GetBytes(version).CopyTo(bad, 6);
            Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(NativeRecordSeal(bad)));
        }
        Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(NativeRecordSeal(image[..^33])));
        Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(NativeRecordSeal(image[..^32].Concat(new byte[1]).ToArray())));
        runtime.World.Entities.Cities.At(city.Slot).Token = new(city.Token.Value + 1);
        var invalid = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        using var fixture = new LoadedOwnerFixture();
        Throws<InvalidDataException>(() => SinglePlayerGame.RestoreNativeScenarioOwner(invalid, NativeOwnerRestoreServices(fixture), _ => { }, _ => { },
            invalid.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch)));
        Equal(null, fixture.Candidate);
    });
}
