using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // M5/N04: a native save can contain a paused player's existing lease and
    // completed command deliveries. Replay must claim that lease, not bind anew.
    private static void HotseatReplayInitialPlayers()
        => WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
        {
            var player = game.Bind(ControllerKind.Automation);
            var players = new OwnedList<ClientIdentity>([player.Identity]);
            var earlier = player.Submit(new(LocalGameplaySession.Rates,
                new([new("tax", new CommandValue.Integer(4)), new("science", new CommandValue.Integer(4))])));
            PumpHotseatOwner(game, () => player.Result(earlier.Correlation.Command)!.Status.Terminal());
            string engine = new('a', 64), services = new('b', 64), producer = new('c', 64);
            Throws<InvalidOperationException>(() => game.BeginReplayRecording(engine, services, producer));
            using var recording = game.BeginReplayRecording(engine, services, producer, initialPlayers: players);
            Equal(true, player.Updates().Count > 0);
            var change = player.Submit(new(LocalGameplaySession.Rates,
                new([new("tax", new CommandValue.Integer(3)), new("science", new CommandValue.Integer(5))])));
            PumpHotseatOwner(game, () => player.Result(change.Correlation.Command)!.Status.Terminal());
            Equal(CommandStatus.Completed, player.Result(change.Correlation.Command)!.Status);
            for (int handoff = 0; handoff < 2; ++handoff)
            {
                var actor = game.Player!.Identity.Observer;
                game.Player.Updates();
                game.Player.Submit(new(SinglePlayerSession.EndTurn, new([])));
                PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer != actor);
            }
            var document = HotseatReplayCodec.Decode(HotseatReplayCodec.Encode(recording.Capture()));
            var saved = NativeHotseatOwnerStateCodec.Decode(document.Owner.ToArray());
            Equal(players, saved.PlayerAuthorizations);
            WithRestoredHotseatScenario(saved, (restored, target) =>
            {
                Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                var initial = restored.RestorePlayerBinding(players[0]);
                Equal(CommandStatus.Completed, initial.Result(earlier.Correlation.Command)!.Status);
                Throws<InvalidDataException>(() => HotseatReplay.Run(document, restored, engine, services,
                    new([]), new([]), _ => ""));
                HotseatReplay.Run(document, restored, engine, services, new([]), new([]), _ => "",
                    initialPlayers: new([initial]));
                SameHotseatOwners(runtime, target);
                CheckRevoked(initial, AccessFailure.Revoked);
            });
        });
}
