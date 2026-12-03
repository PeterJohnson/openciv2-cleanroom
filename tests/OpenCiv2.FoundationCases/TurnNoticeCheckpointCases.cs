using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void TurnNoticeCheckpointCore()
    {
        foreach (bool failCenter in new[] { false, true })
        {
            var f = new TurnNoticeFixture([CouncilCityDraw(0, 3, 2)]) { FailCenter = failCenter }; f.City(0, 3);
            var service = new HumanTurnNotices(f.World, f.Random, p => { f.Centers.Add(p); if (failCenter) throw new IOException("center"); });
            using var original = service.Begin(1, "notices"); Equal(false, original.CanCapture);
            var invitation = original.Resume(); var random = f.Random.Capture(); var world = NativeWorldCodec.Encode(f.World, f.Data.Process);
            using var restored = service.Restore(original.Capture()); Equal(invitation, restored.Resume());
            Equal(1, f.Centers.Count); Equal(random, f.Random.Capture()); BytesEqual(world, NativeWorldCodec.Encode(f.World, f.Data.Process));
            Equal(failCenter ? 1 : 0, restored.PresentationFailures.Count);
            Equal(true, restored.Resume(0) is HumanTurnNotice.Council);
            using var council = service.Restore(restored.Capture()); f.World.Globals.Turn = 1;
            Equal(HumanTurnHint.FirstMove, ((HumanTurnNotice.Tutorial)council.Resume(0)!).Kind);
            using var first = service.Restore(council.Capture()); f.World.Globals.Turn = 20;
            Equal(HumanTurnHint.FirstHelp, ((HumanTurnNotice.Tutorial)first.Resume(0)!).Kind);
            using var help = service.Restore(first.Capture()); f.World.Globals.Turn = 40;
            Equal(HumanTurnHint.SecondHelp, ((HumanTurnNotice.Tutorial)help.Resume(0)!).Kind);
            using var second = service.Restore(help.Capture()); Equal(null, second.Resume(0)); Equal(false, second.CanCapture);
            Equal(1, f.Centers.Count); Equal(random, f.Random.Capture()); f.Random.RequireChoicesConsumed();
        }
        foreach (bool one in new[] { false, true })
        {
            var f = new TurnNoticeFixture(); f.World.Globals.Turn = 35; f.World.Civilizations[1].CityCount = (short)(one ? 1 : 2);
            f.World.Civilizations[1].TotalCitySize = 3; f.City(0, 3);
            var service = new HumanTurnNotices(f.World, f.Random, _ => throw new InvalidOperationException());
            using var original = service.Begin(1, "notices");
            Equal(one ? HumanTurnHint.OneCity : HumanTurnHint.Expansion, ((HumanTurnNotice.Tutorial)original.Resume()!).Kind);
            var saved = original.Capture();
            foreach (var bad in new[] { saved with { Owner = -1 }, saved with { Call = "" }, saved with { Pending = new HumanTurnNotice.Tutorial(2, HumanTurnHint.Expansion, null) } })
                Throws<ArgumentException>(() => service.Restore(bad));
            using var restored = service.Restore(saved); Equal((short)0, f.World.Civilizations[1].LastCityTurn);
            f.World.Globals.Turn = 36; Equal(null, restored.Resume(0)); Equal((short)(one ? 11 : 36), f.World.Civilizations[1].LastCityTurn);
            f.World.Globals.Turn = 40; restored.Resume(0); Equal((short)(one ? 11 : 36), f.World.Civilizations[1].LastCityTurn);
            Throws<InvalidOperationException>(() => restored.Capture());
        }
    }
    private static void TurnNoticeCheckpointSession()
    {
        foreach (bool authored in new[] { false, true })
        {
            var f = new TurnNoticeFixture(); f.City(0, 1); var context = CouncilContext(f.Data);
            var service = new HumanTurnNotices(f.World, f.Random, p => f.Centers.Add(p));
            var catalog = new CouncilInput().Load();
            IContinuation Create(int actor) => new CouncilOperation(actor, new(1), Council(f.Data), () => catalog);
            CouncilOperation Restore(CouncilOperationState state) => CouncilOperation.Restore(f.World, Council(f.Data), () => catalog, state);
            using var original = new HumanTurnNoticesOperation(service.Begin(1, "notices"), _ => new(1), authored ? Create : null);
            var invite = original.Resume(context, new());
            var saved = NativeScenarioOwnerStateCodec.DecodeTurnNotices(NativeScenarioOwnerStateCodec.EncodeTurnNotices(original.Capture()));
            using var restored = HumanTurnNoticesOperation.Restore(service, _ => new(1), authored ? Create : null, Restore, saved);
            Equal(invite, restored.Resume(context, new(OperationInputKind.Proceed))); Equal(1, f.Centers.Count);
            restored.Resume(context, new(OperationInputKind.Choice, 0));
            var council = restored.Capture(); var random = context.Presentation.Capture(); var world = NativeWorldCodec.Encode(f.World, f.Data.Process);
            byte[] bytes = NativeScenarioOwnerStateCodec.EncodeTurnNotices(council);
            var decoded = NativeScenarioOwnerStateCodec.DecodeTurnNotices(bytes); BytesEqual(bytes, NativeScenarioOwnerStateCodec.EncodeTurnNotices(decoded));
            using var resumed = HumanTurnNoticesOperation.Restore(service, _ => new(1), Create, Restore, decoded);
            Equal(council.Prompt, resumed.Resume(context, new(OperationInputKind.Proceed)).Interaction);
            BytesEqual(world, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, context.Presentation.Capture());
            f.World.Globals.Turn = 35; f.World.Civilizations[1].CityCount = 1; f.World.Civilizations[1].TotalCitySize = 3;
            var tutorial = resumed.Resume(context, new(OperationInputKind.Choice, authored ? 5 : 0));
            Equal(true, tutorial.Interaction!.Prompt.StartsWith("Building another city"));
            using var tail = HumanTurnNoticesOperation.Restore(service, _ => new(1), Create, Restore, resumed.Capture());
            Equal((short)0, f.World.Civilizations[1].LastCityTurn);
            Equal(CommandStatus.Completed, tail.Resume(context, new(OperationInputKind.Choice, 0)).Status); Equal((short)10, f.World.Civilizations[1].LastCityTurn);
            Equal(1, f.Centers.Count); Equal(random, context.Presentation.Capture());
            bytes[^1] ^= 1; Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.DecodeTurnNotices(bytes));
        }
    }
    private static CommandId OpenInvitedCouncil(SinglePlayerGame game, SessionRuntime runtime)
    {
        if (!game.NeedsInput) OwnedCommand(game, LocalGameplaySession.Advance);
        int actor = game.Player.Identity.Observer.Value;
        runtime.World.Globals.Turn = 50; runtime.World.Globals.NextHistoryTurn = short.MaxValue;
        runtime.World.Globals.GameOptions.Council = true; runtime.World.Globals.GameOptions.Tutorial = false;
        runtime.World.Civilizations[actor].Government = Government.Monarchy;
        var command = game.Player.Submit(new(LocalGameplaySession.EndTurn, new([]))).Correlation.Command;
        for (int i = 0; i < 2000; ++i)
        {
            var update = game.Player.Result(command)!;
            if (update.Interaction is { } prompt)
            {
                if (prompt.Spec.Prompt.Contains("Consult your advisors?", StringComparison.Ordinal)) return command;
                Equal(true, game.Player.Reply(prompt.Id, prompt.Spec.Choices[0]).Accepted);
            }
            else if (update.Status.Terminal()) command = game.Player.Submit(new(LocalGameplaySession.Advance, new([]))).Correlation.Command;
            game.AdvanceOne();
        }
        throw new InvalidOperationException("Council invitation did not arrive");
    }
    public static void WithInvitedCouncil(bool native, int boundary, Action<SinglePlayerGame, SessionRuntime> run)
    {
        void Open(SinglePlayerGame game, SessionRuntime runtime)
        {
            var command = OpenInvitedCouncil(game, runtime);
            if (boundary > 0) ForeignReply(game, command, 0);
            if (boundary > 1 && native) ForeignReply(game, command, 1);
            run(game, runtime);
        }
        if (native) WithNativeCouncilOwner(Open); else WithOrdinaryOwner(Open);
    }
    public static void RestoreInvitedCouncil(SinglePlayerGame game, bool native, Action<SinglePlayerGame, SessionRuntime, CommandId> run)
    {
        using var f = new LoadedOwnerFixture(); var services = NativeOwnerRestoreServices(f); var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        SinglePlayerGame restored; CommandId command;
        if (native)
        {
            var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
            command = saved.PendingPlayerCommand!.Value;
            restored = SinglePlayerGame.RestoreNativeScenarioOwner(saved, services, _ => { }, _ => { }, saved.Authorizations, clock).Game;
        }
        else
        {
            var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
            command = saved.PendingPlayerCommand!.Value;
            restored = SinglePlayerGame.RestoreNativeOwner(saved, services, clock).Game;
        }
        using (restored) { run(restored, f.Candidate!, command); }
    }
    private static void TurnNoticeCheckpointCancel()
    {
        foreach (bool native in new[] { false, true })
            foreach (int boundary in new[] { 0, 1 })
                foreach (bool cancel in new[] { false, true })
                    WithInvitedCouncil(native, boundary, (game, runtime) =>
                    {
                        var command = (native ? game.CaptureNativeScenarioOwner().PendingPlayerCommand : game.CaptureNativeOwner().PendingPlayerCommand)!.Value;
                        if (cancel) Equal(true, game.Player.Cancel(command).Accepted);
                        else Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, boundary == 0 ? 1 : native ? 5 : 0).Accepted);
                        RestoreInvitedCouncil(game, native, (restored, target, id) =>
                        {
                            Equal(command, id); SameGovernmentOwners(game, runtime, restored, target, id);
                            for (int i = 0; i < 100 && !game.Player.Result(id)!.Status.Terminal(); ++i)
                            { Equal(game.AdvanceOne(), restored.AdvanceOne()); }
                            Equal(true, game.Player.Result(id)!.Status.Terminal());
                            SameGovernmentOwners(game, runtime, restored, target, id); Equal(game.Stopped, restored.Stopped);
                        });
                    });
    }
    private static void TurnNoticeCheckpointOwners()
    {
        foreach (bool native in new[] { false, true })
            foreach (int boundary in new[] { 0, 1, 2 })
                foreach (bool accepted in new[] { false, true })
                {
                    void Run(SinglePlayerGame game, SessionRuntime runtime)
                    {
                        var id = OpenInvitedCouncil(game, runtime);
                        if (boundary > 0) ForeignReply(game, id, 0);
                        if (boundary > 1 && native) ForeignReply(game, id, 1);
                        int choice = boundary == 0 ? 0 : native ? 5 : 0;
                        var prompt = game.Player.Result(id)!.Interaction!;
                        if (accepted) Equal(true, game.Player.Reply(prompt.Id, choice).Accepted);
                        using var f = new LoadedOwnerFixture(); var services = NativeOwnerRestoreServices(f); var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
                        SinglePlayerGame restored;
                        if (native)
                        {
                            Equal(true, game.CanCaptureNativeScenarioOwner);
                            var bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                            Equal("OC2OWN17", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
                            var saved = NativeScenarioOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(saved));
                            restored = SinglePlayerGame.RestoreNativeScenarioOwner(saved, services, _ => { }, _ => { }, saved.Authorizations, clock).Game;
                        }
                        else
                        {
                            Equal(true, game.CanCaptureNativeOwner);
                            var bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner());
                            Equal("OC2ONE13", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
                            var saved = NativeSinglePlayerOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(saved));
                            restored = SinglePlayerGame.RestoreNativeOwner(saved, services, clock).Game;
                        }
                        using (restored)
                        {
                            SameGovernmentOwners(game, runtime, restored, f.Candidate!, id);
                            if (accepted) { game.AdvanceOne(); restored.AdvanceOne(); }
                            else { Equal(prompt, restored.Player.Result(id)!.Interaction); ForeignReply(game, id, choice); ForeignReply(restored, id, choice); }
                            SameGovernmentOwners(game, runtime, restored, f.Candidate!, id);
                            if (boundary == 0) { ForeignReply(game, id, native ? 5 : 0); ForeignReply(restored, id, native ? 5 : 0); }
                            Equal(CommandStatus.Completed, restored.Player.Result(id)!.Status);
                            Equal(true, restored.NeedsInput); SameGovernmentOwners(game, runtime, restored, f.Candidate!, id);
                        }
                    }
                    if (native) WithNativeCouncilOwner(Run); else WithOrdinaryOwner(Run);
                }
    }
}
