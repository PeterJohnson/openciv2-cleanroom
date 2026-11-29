using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static NativeScenarioReplayRecording BeginFixtureNativeReplay(SinglePlayerGame game)
    {
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        return game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
    }
    public static void WithReplayedNativeScenario(NativeScenarioReplayDocument document, Action<SinglePlayerGame, SessionRuntime> run,
        Func<string, IFileStorage>? saveStorage = null)
    {
        using var next = new LoadedOwnerFixture(); using var game = RunNativeReplay(NativeReplayRoundTrip(document), next, saveStorage: saveStorage);
        run(game, next.Candidate!);
    }
    private static NativeScenarioReplayDocument NativeReplayRoundTrip(NativeScenarioReplayDocument document)
    {
        byte[] bytes = NativeScenarioReplayCodec.Encode(document);
        var decoded = NativeScenarioReplayCodec.Decode(bytes);
        Equal(document, decoded); Equal(true, bytes.AsSpan().SequenceEqual(NativeScenarioReplayCodec.Encode(decoded)));
        Array.Fill(bytes, (byte)0); return decoded;
    }
    private static OwnedList<SinglePlayerReplayInput.ScenarioBind> ReplayBindings(NativeScenarioReplayDocument document)
        => new(document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.ScenarioBind>());
    private static SinglePlayerGame RunNativeReplay(NativeScenarioReplayDocument document, LoadedOwnerFixture next,
        SinglePlayerReplayViewHost? view = null, Func<string, IFileStorage>? saveStorage = null)
        => NativeScenarioReplay.Run(document, ReplayInitialization, ReplayScript, NativeOwnerRestoreServices(next), _ => { }, _ => { },
            NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray()).Authorizations, ReplayBindings(document), view, saveStorage: saveStorage);
    private static void SameNativeReplayWorld(SessionRuntime first, SessionRuntime second)
    {
        Equal(true, NativeWorldCodec.Encode(first.World, first.Process).AsSpan().SequenceEqual(NativeWorldCodec.Encode(second.World, second.Process)));
        Equal(first.GameplayRandom.Capture(), second.GameplayRandom.Capture());
        Equal(first.PresentationRandom.Capture(), second.PresentationRandom.Capture());
    }
    private static CommandUpdate? WithoutReplayDeadline(CommandUpdate? update) => update?.Interaction is { } interaction
        ? update with { Interaction = interaction with { Spec = interaction.Spec with { Deadline = null } } } : update;
    private static void NativeReplaySaves()
    {
        using var source = new LoadedOwnerFixture(); using var game = StartNativeOwner(source, NativeOwnerSelection(source, []));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript);
        Equal(CoreSaveStatus.Success, game.SaveContinuation("native.oc2save", source.Source.Storage));
        Equal(CoreSaveStatus.Output, game.SaveContinuation("failed.oc2save", new CallbackStorage()));
        var document = NativeReplayRoundTrip(recording.Capture());
        Equal(2, document.Replay.Tape.Frames.Count(f => f.Input is SinglePlayerReplayInput.Save { RuleContinuation: true }));
        using var next = new LoadedOwnerFixture();
        using var replayed = NativeScenarioReplay.Run(document, ReplayInitialization, ReplayScript,
            NativeOwnerRestoreServices(next), _ => { }, _ => { },
            NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray()).Authorizations, ReplayBindings(document),
            saveStorage: path => path == "failed.oc2save" ? new CallbackStorage() : next.Source.Storage);
        BytesEqual(source.Source.Files["native.oc2save"], next.Source.Files["native.oc2save"]);
        SameNativeReplayWorld(source.Candidate!, next.Candidate!);
    }
    private static void NativeReplayCommands()
    {
        foreach (bool compact in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var runtime = f.Candidate!;
            var old = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, [SessionRuntime.ScenarioMoney]));
            var view = new SinglePlayerReplayView(new(2, 4), null);
            using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, () => view, compact);
            Equal(true, game.CanCaptureNativeScenarioOwner);
            byte[] beforeCheckpoint = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var beforeGameplay = runtime.GameplayRandom.Capture(); var beforePresentation = runtime.PresentationRandom.Capture();
            var checkpointDuringRecording = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
            Equal(NativeScenarioOwnerStateCodec.Decode(checkpointDuringRecording).Authorizations,
                NativeScenarioOwnerStateCodec.Decode(recording.Capture().Owner.ToArray()).Authorizations);
            Equal(true, beforeCheckpoint.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)));
            Equal(beforeGameplay, runtime.GameplayRandom.Capture()); Equal(beforePresentation, runtime.PresentationRandom.Capture());
            var money = old.Submit(ScenarioMoneyRequest(5)); Equal(true, game.AdvanceOne());
            var granted = ScenarioAccess(ScenarioReadScope.All, [SessionRuntime.ScenarioMoney, SessionRuntime.ScenarioDialog],
                new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer));
            var client = game.BindScenario(ReplayInitialization, 1, granted);
            Equal(CommandStatus.Rejected, client.Submit(new("missing", new([]))).Status);
            var cancelled = client.Submit(ScenarioMoneyRequest(500)); Equal(true, client.Cancel(cancelled.Correlation.Command).Accepted);
            while (game.AdvanceOne()) { }
            var choice = client.Submit(ScenarioChoiceRequest(game.Player.Identity.Participant)); Equal(true, game.AdvanceOne());
            var prompt = client.Result(choice.Correlation.Command)!.Interaction!;
            var automation = game.Bind(ControllerKind.Automation);
            Equal(false, game.Player.Reply(prompt.Id, 12).Accepted);
            Equal(false, automation.Reply(prompt.Id, 0).Accepted);
            Equal(true, game.Player.Reply(prompt.Id, 0).Accepted); game.Revoke(automation.Identity);
            Equal(true, game.AdvanceOne());
            var late = client.Submit(ScenarioMoneyRequest(13)); Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Completed, client.Result(late.Correlation.Command)!.Status);
            game.Revoke(client.Identity); game.Revoke(old.Identity);
            game.Player.Updates(); Equal(true, game.RetireCommand(money.Correlation.Command));
            view = view with { Cursor = new(4, 6) };
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal(6u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(document.Replay).AsSpan(8)));
            Equal(true, document.Replay.Tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.ScenarioCancel));
            Equal(compact, document.Replay.Tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.AdvanceRun));
            using var next = new LoadedOwnerFixture(); var replayView = new SinglePlayerReplayView(default, null);
            using var replayed = RunNativeReplay(document, next, new(() => replayView, value => replayView = value));
            SameNativeReplayWorld(runtime, next.Candidate!); Equal(view, replayView);
            Equal(game.Player.ObserveSinglePlayer(), replayed.Player.ObserveSinglePlayer());
            Equal(true, replayed.CanCaptureNativeScenarioOwner);
            recording.Dispose(); Equal(true, game.CaptureNativeScenarioOwner() is not null);
            Throws<ObjectDisposedException>(() => recording.Capture());
        }
    }
    private static void NativeReplayPendingAndTimeout()
    {
        foreach (bool eventText in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
            {
                using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
                CommandId command;
                if (eventText) { command = SuspendNativeRoundEvent(f, game, EventTrigger.RandomTurn); }
                else
                {
                    Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
                    var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioDialog],
                        new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer)));
                    command = client.Submit(ScenarioChoiceRequest(game.Player.Identity.Participant, timeout: true)).Correlation.Command;
                    Equal(true, game.AdvanceOne());
                }
                var prompt = game.Player.Result(command)!.Interaction!;
                if (accepted) { Equal(true, game.Player.Reply(prompt.Id, 0).Accepted); }
                using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript);
                var pending = NativeReplayRoundTrip(recording.Capture());
                using (var next = new LoadedOwnerFixture())
                using (var replayed = RunNativeReplay(pending, next))
                {
                    Equal(WithoutReplayDeadline(game.Player.Result(command)!), WithoutReplayDeadline(replayed.Player.Result(command)!));
                    SameNativeReplayWorld(f.Candidate!, next.Candidate!);
                }
                if (!accepted)
                {
                    if (eventText) { Equal(true, game.Player.Reply(prompt.Id, 0).Accepted); }
                    else { Equal(1, f.Candidate!.ExpireInteractions(ulong.MaxValue)); }
                }
                while (game.AdvanceOne()) { }
                var final = NativeReplayRoundTrip(recording.Capture());
                using var last = new LoadedOwnerFixture(); using var finished = RunNativeReplay(final, last);
                SameNativeReplayWorld(f.Candidate!, last.Candidate!);
                Equal(WithoutReplayDeadline(game.Player.Result(command)!), WithoutReplayDeadline(finished.Player.Result(command)!));
            }
    }
    private static void NativeReplayDeclaredAndAdmission()
    {
        WithDeclaredScenarioOwner("error('Producer must never execute during replay')", (game, runtime) =>
        {
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript);
            var client = game.BindDeclaredScenarioScript("task.main");
            client.Submit(ScenarioMoneyRequest(7)); Equal(true, game.AdvanceOne());
            var pending = client.Submit(ScenarioChoiceRequest(game.Player.Identity.Participant)); Equal(true, game.AdvanceOne());
            game.Revoke(client.Identity); Equal(true, game.AdvanceOne());
            var document = NativeReplayRoundTrip(recording.Capture());
            Equal("task.main", ReplayBindings(document).Single().TaskId);
            using var next = new LoadedOwnerFixture(); using var replayed = RunNativeReplay(document, next);
            SameNativeReplayWorld(runtime, next.Candidate!); Equal(game.ActivatedScenarioScripts, replayed.ActivatedScenarioScripts);
            Throws<InvalidOperationException>(() => replayed.BindDeclaredScenarioScript("task.main"));
            using var rejected = new LoadedOwnerFixture(); int factories = 0;
            var services = NativeOwnerRestoreServices(rejected); var load = services.LoadGameplay;
            services = services with { LoadGameplay = (r, f) => { ++factories; return load(r, f); } };
            var owner = NativeScenarioOwnerStateCodec.Decode(document.Owner.ToArray());
            Throws<InvalidDataException>(() => NativeScenarioReplay.Run(document, ReplayInitialization, ReplayScript, services,
                _ => { }, _ => { }, owner.Authorizations, new([])));
            Throws<InvalidDataException>(() => NativeScenarioReplay.Run(document, ReplayScript, ReplayScript, services,
                _ => { }, _ => { }, owner.Authorizations, ReplayBindings(document)));
            Equal(0, factories);
            var changed = document with
            {
                Replay = document.Replay with
                {
                    Tape = document.Replay.Tape with
                    {
                        Frames = new(document.Replay.Tape.Frames.Select(f => f.Input is SinglePlayerReplayInput.ScenarioSubmit s && s.Request.Name == SessionRuntime.ScenarioMoney
                        ? f with { Input = s with { Request = ScenarioMoneyRequest(99) } } : f))
                    }
                }
            };
            Throws<InvalidDataException>(() => RunNativeReplay(changed, rejected)); Equal(false, rejected.Candidate!.Active);
            byte[] bytes = NativeScenarioReplayCodec.Encode(document); bytes[^1] ^= 1;
            Throws<InvalidDataException>(() => NativeScenarioReplayCodec.Decode(bytes));
            bytes[^1] ^= 1; BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), int.MaxValue);
            SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
            Throws<InvalidDataException>(() => NativeScenarioReplayCodec.Decode(bytes));
            recording.Dispose();
            using var bounded = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, maximumFrames: 1);
            var fresh = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioMoney]));
            var effect = fresh.Submit(ScenarioMoneyRequest(1)); Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Completed, fresh.Result(effect.Correlation.Command)!.Status);
            Throws<InvalidOperationException>(() => bounded.Capture());
        });
    }
}
