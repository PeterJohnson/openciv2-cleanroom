using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // N03 §10/N04: real countdown arithmetic and its nested private reply share
    // one recorded callback. The host supplies clock samples independently of Lua.
    private static void HotseatReplayTimerCallback()
        => WithDeclaredHotseatScenario("scenario.wait()", (game, runtime) =>
        {
            runtime.World.Multiplayer.Saved.TurnTimeLimit = 2000;
            var task = game.BindDeclaredScenarioScript("task.main");
            var player = game.Player!;
            var decision = task.Submit(ScenarioChoiceRequest(player.Identity.Participant));
            PumpHotseatOwner(game, () => game.Decision?.Interaction is not null);
            using var timer = new TurnTimerFixture(runtime.World);
            timer.Timer.Start(); timer.Timer.Shown = true;
            var initialTimer = timer.Timer.InspectReplay();
            var samples = new List<uint>();
            var effects = new List<(string Log, TurnTimerReplayState State)>();
            bool inside = false;
            timer.ReadClock = () => { if (inside) { samples.Add(timer.Clock); } return timer.Clock; };
            timer.During = kind =>
            {
                if (kind == "city" && game.Decision?.Interaction is { } prompt)
                { Equal(true, game.Player!.Reply(prompt.Id, 0).Accepted); }
            };
            var host = new HotseatReplayHost(() => { Equal(false, inside); inside = true; timer.Log.Clear(); },
                () => { Equal(true, inside); inside = false; effects.Add((string.Join(',', timer.Log), timer.Timer.InspectReplay())); },
                _ => throw new InvalidOperationException("The live scheduler owns deliveries"));
            string engine = new('a', 64), services = new('b', 64), producer = new('c', 64);
            using var recording = game.BeginReplayRecording(engine, services, producer, host: host);
            for (int i = 0; i < 3; ++i)
            {
                timer.Clock = i == 2 ? 90u : 30u;
                game.DispatchTimerCallback((ulong)i + 1, () => { timer.Delivered[i](); runtime.Publish(); });
            }
            Equal(0, timer.Timer.Seconds);
            Equal(false, runtime.World.PlayerPhaseActive);
            PumpHotseatOwner(game, () => task.Result(decision.Correlation.Command)?.Status == CommandStatus.Completed);
            Equal(new CommandValue.Text("Accepted"), CommandDescriptor.Value(task.Result(decision.Correlation.Command)!.Result, "outcome"));
            var document = recording.Capture();
            Equal(3, document.Replay.Tape.Frames.Count(f => f.Input is SinglePlayerReplayInput.HotseatTimerCallback));
            Equal(document.Replay.Tape.Frames.Count, effects.Count);
            byte[] wire = SinglePlayerReplayCodec.Encode(document.Replay);
            Equal(34u, BinaryPrimitives.ReadUInt32LittleEndian(wire.AsSpan(8)));
            Equal(document.Replay, SinglePlayerReplayCodec.Decode(wire));
            byte[] downgraded = (byte[])wire.Clone();
            BinaryPrimitives.WriteUInt32LittleEndian(downgraded.AsSpan(8), 33);
            SHA256.HashData(downgraded.AsSpan(0, downgraded.Length - 32)).CopyTo(downgraded.AsSpan(downgraded.Length - 32));
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(downgraded));
            var saved = NativeHotseatOwnerStateCodec.Decode(document.Owner.ToArray());
            WithRestoredHotseatScenario(saved, (restored, target) =>
            {
                Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                var lease = restored.RestoreDeclaredScenarioScript("task.main");
                Throws<InvalidDataException>(() => HotseatReplay.Run(document, restored, engine, services, new([lease]), new([]), _ => ""));
                using var replayTimer = new TurnTimerFixture(target.World);
                replayTimer.Timer.RestoreReplay(initialTimer, new TimerRegistration(() => replayTimer.Log.Add("cancel")));
                replayTimer.Delivered.Add(replayTimer.Timer.DeliverScheduledCallback);
                int sample = 0, frame = 0;
                replayTimer.ReadClock = () => samples[sample++];
                replayTimer.During = kind =>
                {
                    if (kind == "city" && restored.Decision?.Interaction is { } prompt)
                    { Equal(true, restored.Player!.Reply(prompt.Id, 0).Accepted); }
                };
                var replayHost = new HotseatReplayHost(() => replayTimer.Log.Clear(),
                    () => Equal(effects[frame++], (string.Join(',', replayTimer.Log), replayTimer.Timer.InspectReplay())),
                    id => { replayTimer.Delivered[checked((int)id - 1)](); target.Publish(); });
                HotseatReplay.Run(document, restored, engine, services, new([lease]), new([]), _ => "", host: replayHost);
                Equal(samples.Count, sample); Equal(effects.Count, frame);
                SameHotseatOwners(runtime, target);
                Equal(timer.Timer.InspectReplay(), replayTimer.Timer.InspectReplay());
            });
        });
}
