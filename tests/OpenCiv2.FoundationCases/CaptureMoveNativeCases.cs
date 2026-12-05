using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // C09/U02/P06: ordinary arrival transfers a surviving city before its required report.
    public static void WithDesktopCaptureMove(Action<SinglePlayerGame, SessionRuntime, UnitTarget, CityTarget> run)
    {
        using var fixture = new LoadedOwnerFixture();
        ConfigureScenarioRuleCapture(fixture);
        using var game = fixture.Load().Game!;
        for (int i = 0; i < 3 && !game.Player.ObserveSinglePlayer()!.CanAct; ++i)
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.Player.ObserveSinglePlayer()!.CanAct);
        var runtime = fixture.Candidate!;
        for (int i = 0; i < EntityLimits.Civilizations; ++i)
        {
            runtime.World.Civilizations[i].Advances = default;
            runtime.World.Civilizations[i].NumAdvances = 0;
        }
        runtime.World.Globals.AdvanceKnownBy = default;
        var rules = runtime.Process.Rules.Definitions;
        rules.Improvements[BuildingIds.Bank] = rules.Improvements[BuildingIds.Bank] with { Prerequisite = (AdvanceReference)AdvanceIds.Radio };
        var unit = game.Player.OwnUnits().Records.Single();
        var city = new CityTarget(new(1), runtime.World.Entities.Cities.Storage[1].Token);
        run(game, runtime, new(unit.Slot, unit.Token), city);
    }

    private static CommandId ReachCaptureMoveWindow(SinglePlayerGame game, UnitTarget unit)
    {
        var submission = game.Player.Submit(ArrivalMoveRequest(unit));
        Equal(CommandStatus.Pending, submission.Status);
        Equal(false, game.CanCaptureNativeOwner);
        var command = submission.Correlation.Command;
        for (int i = 0; i < 100; ++i)
        {
            var update = game.Player.Result(command)!;
            if (update.Interaction is { } prompt)
            {
                if (prompt.Spec.CityReport is not null) return command;
                Equal(true, game.Player.Reply(prompt.Id, prompt.Spec.Prompt.StartsWith("Attack the ", StringComparison.Ordinal) ? 1 : prompt.Spec.Choices[0]).Accepted);
            }
            Equal(false, update.Status.Terminal());
            Equal(true, game.AdvanceOne());
        }
        throw new InvalidOperationException("Capture did not reach its required city report");
    }

    private static void CaptureMoveNativeResume()
    {
        foreach (bool accepted in new[] { false, true })
            foreach (bool cancel in new[] { false, true })
                WithDesktopCaptureMove((game, runtime, unit, city) =>
                {
                    int previousOwner = runtime.World.Entities.Cities.At(city.Slot).Owner.Value;
                    int human = game.Player.Identity.Observer.Value;
                    int oldGold = runtime.World.Civilizations[human].Gold;
                    var command = ReachCaptureMoveWindow(game, unit);
                    var prompt = game.Player.Result(command)!.Interaction!;
                    Equal(city, prompt.Spec.CityReport!.City);
                    Equal(game.Player.Identity.Observer, runtime.World.Entities.Cities.At(city.Slot).Owner);
                    Equal(true, runtime.World.Globals.CivsAlive.Contains(previousOwner));
                    Equal(true, runtime.World.Entities.Units.At(unit.Slot).MovesUsed > 0);
                    Equal(true, runtime.World.Civilizations[human].Gold > oldGold);
                    Equal(UnitTypeIds.Warriors, (int)runtime.World.Entities.Cities.At(city.Slot).Production);
                    int capturedGold = runtime.World.Civilizations[human].Gold;
                    int capturedSize = runtime.World.Entities.Cities.At(city.Slot).Size;
                    int capturedCount = runtime.World.Civilizations[human].CityCount;
                    Equal(false, game.Player.Reply(prompt.Id, 1).Accepted);
                    if (accepted) Equal(true, Answer(game).Accepted);
                    Equal(true, game.CanCaptureNativeOwner);
                    var bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner());
                    Equal("OC2ONE16", Encoding.ASCII.GetString(bytes, 0, 8));
                    var saved = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
                    Sequence(bytes, NativeSinglePlayerOwnerStateCodec.Encode(saved));
                    WithRestoredOrdinaryOwner(saved, (restoration, target) =>
                    {
                        var restored = restoration.Game;
                        SameArrivalMoveWorld(runtime, target);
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
                        {
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                        }
                        Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                        Equal(game.Player.Result(command), restored.Player.Result(command));
                        SameArrivalMoveWorld(runtime, target);
                        Equal(capturedGold, target.World.Civilizations[human].Gold);
                        Equal(capturedSize, (int)target.World.Entities.Cities.At(city.Slot).Size);
                        Equal(capturedCount, (int)target.World.Civilizations[human].CityCount);
                        Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "unit.move.completed"));
                        Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "movement.completed"));
                        Equal(false, target.World.UnitMovementActive);
                        Equal(false, restored.AdvanceOne());
                        Equal(true, restored.CanCaptureNativeOwner);
                    });
                    InputReceipt Answer(SinglePlayerGame owner) => cancel ? owner.Player.Cancel(command) : owner.Player.Reply(prompt.Id, 0);
                });
    }

    private static void CaptureMoveNativeAdmission()
        => WithDesktopCaptureMove((game, runtime, unit, city) =>
        {
            var command = ReachCaptureMoveWindow(game, unit);
            var prompt = game.Player.Result(command)!.Interaction!;
            var outsider = runtime.AddParticipant(new(2));
            var observer = runtime.Bind(outsider, ControllerKind.Scripted);
            Equal(null, observer.Result(command));
            Equal(false, observer.Reply(prompt.Id, 0).Accepted);
            Equal(false, game.CanCaptureNativeOwner);
            runtime.Revoke(observer.Identity.Controller);
            runtime.RemoveParticipant(outsider);
            var automation = game.Bind(ControllerKind.Automation);
            Equal(false, game.CanCaptureNativeOwnerWithPlayers(new([automation.Identity])));
            game.Revoke(automation.Identity);
            byte[] image = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner());
            foreach (string version in new[] { "01", "14", "15" })
            {
                byte[] bad = image[..^32]; Encoding.ASCII.GetBytes(version).CopyTo(bad, 6);
                Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(NativeRecordSeal(bad)));
            }
            Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(NativeRecordSeal(image[..^33])));
            Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(NativeRecordSeal(image[..^32].Concat(new byte[1]).ToArray())));
            runtime.World.Entities.Cities.At(city.Slot).Token = new(city.Token.Value + 1);
            var invalid = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
            using var fixture = new LoadedOwnerFixture();
            Throws<InvalidDataException>(() => SinglePlayerGame.RestoreNativeOwner(invalid, NativeOwnerRestoreServices(fixture), new ManualPlatformClock(DateTimeOffset.UnixEpoch)));
            Equal(null, fixture.Candidate);
        });
}
