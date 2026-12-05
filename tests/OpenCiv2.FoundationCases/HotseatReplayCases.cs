using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // M5-R02/R03/R04, N04: replay actual owner inputs, including a foreign private
    // choice and two normal handoffs, against an isolated exact owner. No Lua runs.
    private static void HotseatScenarioRuleReplay()
    {
        foreach (int choice in new[] { 0, 1 })
            WithScenarioRuleHotseat((game, runtime, task, city, worker, ship) =>
            {
                string engine = new('a', 64), services = new('b', 64), producer = new('c', 64);
                using var recording = game.BeginReplayRecording(engine, services, producer);
                var (actor, gold, _) = PrepareScenarioRuleHotseatChoice(game, runtime, task, city, worker, ship, false, choice);
                Equal(true, game.Player!.Reply(game.Decision!.Interaction!.Id, choice).Accepted);
                PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == actor);
                HotseatScenarioRuleCommand(game, task, SetScenarioVariable("campaign.open", new CommandValue.Boolean(choice == 0)));
                HotseatScenarioRuleCommand(game, task, SetScenarioVariable("campaign.phase", new CommandValue.Integer(choice == 0 ? 2 : 1)));
                HotseatScenarioRuleCommand(game, task, ScenarioMoneyRequest(choice == 0 ? 5 : 7, actor));
                for (int handoff = 0; handoff < 2; ++handoff)
                {
                    var previous = game.Player!.Identity.Observer;
                    game.Player.Updates();
                    game.Player.Submit(new(SinglePlayerSession.EndTurn, new([])));
                    PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer != previous);
                }
                game.Player!.Updates();
                InspectScenarioHotseatRules(game, city, worker, ship, choice == 0);
                Equal(gold + 13 + (choice == 0 ? 5 : 7), runtime.World.Civilizations[actor].Gold);
                var document = recording.Capture();
                byte[] bytes = HotseatReplayCodec.Encode(document);
                var decoded = HotseatReplayCodec.Decode(bytes);
                Equal(document, decoded);
                Equal("native-hotseat-owner/1", decoded.Replay.Initialization.Profile);
                Equal(true, decoded.Replay.Tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.HotseatAccess));
                Equal(true, decoded.Replay.Tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.HotseatHandoff));
                Throws<InvalidDataException>(() => HotseatReplayCodec.Decode(bytes[..^1]));
                WithRestoredHotseatScenario(NativeHotseatOwnerStateCodec.Decode(document.Owner.ToArray()), (replayed, target) =>
                {
                    Equal(null, replayed.Player);
                    Equal(true, replayed.AnswerAccess(replayed.PendingAccess!, true));
                    var lease = replayed.RestoreDeclaredScenarioScript("task.main");
                    Throws<InvalidDataException>(() => HotseatReplay.Run(decoded, replayed, new('d', 64), services,
                        new([lease]), new([]), _ => ""));
                    HotseatReplay.Run(decoded, replayed, engine, services, new([lease]), new([]), _ => "");
                    SameHotseatOwners(runtime, target);
                    InspectScenarioHotseatRules(replayed, city, worker, ship, choice == 0);
                });
                recording.Dispose();
                using var bounded = game.BeginReplayRecording(engine, services, producer, maximumFrames: 1);
                Equal(false, game.AdvanceOne()); Equal(false, game.AdvanceOne());
                Throws<InvalidOperationException>(() => bounded.Capture());
                Equal(true, game.CanSave);
            });
    }
    private static void HotseatReplayAuthenticationAndAuthority()
        => WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
        {
            var actor = game.Player!.Identity.Observer;
            int foreign = actor.Value == 1 ? 2 : 1;
            runtime.World.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == foreign ? "Secret" : ""));
            runtime.World.Multiplayer.Passwords.Pending[foreign] = true;
            string engine = new('a', 64), services = new('b', 64), producer = new('c', 64);
            using var recording = game.BeginReplayRecording(engine, services, producer);
            var task = game.BindDeclaredScenarioScript("task.main");
            var recipient = task.Grant.Recipients.Single(r => r.Civilization.Value == foreign);
            task.Submit(ScenarioChoiceRequest(recipient.Participant));
            PumpHotseatOwner(game, () => game.PendingAccess is not null);
            Equal(false, game.AnswerAccess(game.PendingAccess!, false));
            Equal(false, game.AnswerAccess(game.PendingAccess!, true, "Wrong"));
            Equal(null, game.Player); Equal(null, game.Decision);
            Equal(true, game.AnswerAccess(game.PendingAccess!, true, "Secret"));
            Equal(true, game.Player!.Reply(game.Decision!.Interaction!.Id, 0).Accepted);
            PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer == actor);
            var document = HotseatReplayCodec.Decode(HotseatReplayCodec.Encode(recording.Capture()));
            byte[] tape = SinglePlayerReplayCodec.Encode(document.Replay);
            Equal(-1, tape.AsSpan().IndexOf(Encoding.Unicode.GetBytes("Secret")));
            Equal(-1, tape.AsSpan().IndexOf(Encoding.Unicode.GetBytes("Wrong")));
            var bindings = new OwnedList<SinglePlayerReplayInput.ScenarioBind>(document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.ScenarioBind>());
            Equal(1, bindings.Count);
            WithRestoredHotseatScenario(NativeHotseatOwnerStateCodec.Decode(document.Owner.ToArray()), (replayed, target) =>
            {
                Equal(true, replayed.AnswerAccess(replayed.PendingAccess!, true));
                byte[] before = NativeWorldCodec.Encode(target.World, target.Process);
                Throws<InvalidDataException>(() => HotseatReplay.Run(document, replayed, engine, services, new([]), new([]), _ => "Secret"));
                Sequence(before, NativeWorldCodec.Encode(target.World, target.Process));
                int passwords = 0;
                HotseatReplay.Run(document, replayed, engine, services, new([]), bindings, request =>
                {
                    ++passwords;
                    return request.Input is SinglePlayerReplayInput.HotseatAccess { Granted: false } ? "Wrong" : "Secret";
                });
                Equal(3, passwords); // Wrong, correct, and the actor's empty-password return.
                SameHotseatOwners(runtime, target);
            });
            var frames = document.Replay.Tape.Frames.ToArray();
            int reply = Array.FindIndex(frames, f => f.Input is SinglePlayerReplayInput.Command { Step: LocalReplayStep.Reply });
            var command = (SinglePlayerReplayInput.Command)frames[reply].Input;
            frames[reply] = frames[reply] with { Input = command with { Step = ((LocalReplayStep.Reply)command.Step) with { Choice = 17 } } };
            var changed = document with { Replay = document.Replay with { Tape = document.Replay.Tape with { Frames = new(frames) } } };
            WithRestoredHotseatScenario(NativeHotseatOwnerStateCodec.Decode(document.Owner.ToArray()), (replayed, _) =>
            {
                Equal(true, replayed.AnswerAccess(replayed.PendingAccess!, true));
                Throws<InvalidDataException>(() => HotseatReplay.Run(changed, replayed, engine, services, new([]), bindings,
                    request => request.Input is SinglePlayerReplayInput.HotseatAccess { Granted: false } ? "Wrong" : "Secret"));
            });
        });

    private static void HotseatReplayPrivateTimeout()
        => WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
        {
            var actor = game.Player!.Identity;
            string engine = new('a', 64), services = new('b', 64), producer = new('c', 64);
            using var recording = game.BeginReplayRecording(engine, services, producer);
            var task = game.BindDeclaredScenarioScript("task.main");
            var recipient = task.Grant.Recipients.Single(r => r.Participant != actor.Participant);
            var command = task.Submit(ScenarioChoiceRequest(recipient.Participant, timeout: true)).Correlation.Command;
            PumpHotseatOwner(game, () => game.PendingAccess is not null);
            Equal(1, game.ExpireInteractions(task.Result(command)!.Interaction!.Spec.Deadline!.Value));
            Equal(true, game.AdvanceOne());
            PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer == actor.Observer);
            var document = HotseatReplayCodec.Decode(HotseatReplayCodec.Encode(recording.Capture()));
            var bindings = new OwnedList<SinglePlayerReplayInput.ScenarioBind>(document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.ScenarioBind>());
            WithRestoredHotseatScenario(NativeHotseatOwnerStateCodec.Decode(document.Owner.ToArray()), (replayed, target) =>
            {
                Equal(true, replayed.AnswerAccess(replayed.PendingAccess!, true));
                HotseatReplay.Run(document, replayed, engine, services, new([]), bindings, _ => "");
                SameHotseatOwners(runtime, target);
                Equal(null, replayed.Decision);
            });
        });

}
