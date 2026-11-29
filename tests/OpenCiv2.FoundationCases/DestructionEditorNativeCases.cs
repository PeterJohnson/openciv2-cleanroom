using System.Buffers.Binary;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §3; native owner identity, private replies and one-time removal/recreation.
    public static void WithDesktopDestruction(bool ordinary, bool pretext, bool civilization,
        Action<SinglePlayerGame, SessionRuntime, MapPoint, CivilizationSlot?> run)
        => WithUnitEditorOwner(ordinary, (game, runtime, point) =>
        {
            CivilizationSlot? target = civilization ? PrepareDestructionCivilization(game, runtime) : null;
            if (pretext) PrepareDestructionPretext(game, runtime, point);
            run(game, runtime, point, target);
        });
    public static void WithDestructionFileCheckpoint(int boundary, Action<NativeSinglePlayerOwnerState> run)
        => WithUnitEditorOwner(true, (game, runtime, point) =>
        {
            PrepareDestructionPretext(game, runtime, point);
            var command = SubmitNativeDestruction(game, point);
            if (boundary > 0) game.AdvanceOne();
            if (boundary == 2) game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 1);
            if (boundary == 3) game.Player.Cancel(command);
            run(game.CaptureNativeOwner());
        });
    private static CommandId SubmitNativeDestruction(SinglePlayerGame game, MapPoint point)
    {
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var update = game.Editor.SubmitDestruction(DestructionDraft(game, point));
        Equal(CommandStatus.Pending, update.Status); return update.Correlation.Command;
    }
    private static void RestoreDestructionEditorOwner(SinglePlayerGame game, bool ordinary, OwnedList<ClientIdentity> players,
        Action<SinglePlayerGame, SessionRuntime, OwnedList<IPlayerClient>> run)
    {
        using var fixture = new LoadedOwnerFixture(); var services = NativeOwnerRestoreServices(fixture);
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            var saved = game.CaptureNativeOwner(players); Equal(true, saved.PendingPlayerCommand is not null);
            byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(saved); Equal("OC2ONE09", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeSinglePlayerOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(decoded));
            Equal(saved.PendingPlayerCommand, decoded.PendingPlayerCommand);
            var updates = game.Player.Updates();
            var restoration = SinglePlayerGame.RestoreNativeOwner(decoded, services, clock, players);
            using var restored = restoration.Game;
            Equal(updates, restored.Player.Updates()); run(restored, fixture.Candidate!, restoration.Players);
        }
        else
        {
            Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
            var saved = game.CaptureNativeScenarioOwner(players); Equal(true, saved.PendingPlayerCommand is not null);
            byte[] bytes = NativeScenarioOwnerStateCodec.Encode(saved); Equal("OC2OWN12", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeScenarioOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(decoded));
            Equal(saved.PendingPlayerCommand, decoded.PendingPlayerCommand);
            var updates = game.Player.Updates();
            var restoration = SinglePlayerGame.RestoreNativeScenarioOwner(decoded, services, _ => { }, _ => { }, decoded.Authorizations, clock, authorizedPlayers: players);
            using var restored = restoration.Game;
            Equal(updates, restored.Player.Updates()); run(restored, fixture.Candidate!, restoration.Players);
        }
    }
    private static void SameDestructionEditorOwners(SinglePlayerGame game, SessionRuntime runtime, SinglePlayerGame restored, SessionRuntime target, CommandId command)
    {
        Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
        Equal(game.Player.Result(command), restored.Player.Result(command));
        Equal(game.Player.ObserveNotices(), restored.Player.ObserveNotices());
        SameNativeReplayWorld(runtime, target);
        Equal(false, restored.Player.Commands().Any(c => c.Name == "editor.destruction"));
    }
    private static void DestructionEditorNativeQueued()
    {
        foreach (bool ordinary in new[] { false, true }) foreach (bool cancel in new[] { false, true })
            foreach (bool automation in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                if (!ordinary) TechnologyClient(game);
                var task = automation ? game.Bind(ControllerKind.Automation) : null;
                OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                var point = new MapPoint(-20, -20);
                var command = SubmitNativeDestruction(game, point);
                if (cancel) Equal(true, game.Player.Cancel(command).Accepted);
                RestoreDestructionEditorOwner(game, ordinary, players, (restored, target, tasks) =>
                {
                    if (task is not null) Equal(task.Updates(), tasks.Single().Updates());
                    SameDestructionEditorOwners(game, runtime, restored, target, command);
                    Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                    SameDestructionEditorOwners(game, runtime, restored, target, command);
                    Equal(cancel ? CommandStatus.Cancelled : CommandStatus.Completed, restored.Player.Result(command)!.Status);
                    Equal(true, restored.Editor.Status.Available); Equal(false, restored.AdvanceOne());
                });
            });
    }
    private static void DestructionEditorNativePrivate()
    {
        foreach (bool ordinary in new[] { false, true }) foreach (bool accepted in new[] { false, true })
            foreach (bool cancel in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, point) =>
            {
                PrepareDestructionPretext(game, runtime, point);
                var task = game.Bind(ControllerKind.Automation); var command = SubmitNativeDestruction(game, point);
                Equal(true, game.AdvanceOne()); var prompt = game.Player.Result(command)!.Interaction!;
                Equal(true, prompt is not null); uint next = runtime.Process.Tokens.NextUnit;
                if (accepted) Equal(true, cancel ? task.Cancel(command).Accepted : task.Reply(prompt!.Id, 1).Accepted);
                RestoreDestructionEditorOwner(game, ordinary, new([task.Identity]), (restored, target, tasks) =>
                {
                    Equal(task.Updates(), tasks.Single().Updates()); SameDestructionEditorOwners(game, runtime, restored, target, command);
                    if (!accepted)
                    {
                        Equal(false, restored.AdvanceOne()); Equal(prompt, restored.Player.Result(command)!.Interaction);
                        Equal(false, restored.Player.Reply(prompt!.Id, 999).Accepted);
                        Equal(true, cancel ? task.Cancel(command).Accepted : task.Reply(prompt.Id, 1).Accepted);
                        Equal(true, cancel ? tasks.Single().Cancel(command).Accepted : tasks.Single().Reply(prompt.Id, 1).Accepted);
                    }
                    Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                    SameDestructionEditorOwners(game, runtime, restored, target, command);
                    Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                    Equal(EndReason.Defeat, target.World.PendingEndReason); Equal(next, target.Process.Tokens.NextUnit);
                    Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "editor.destruction.completed"));
                    Equal(false, restored.Player.Reply(prompt!.Id, 1).Accepted);
                });
            });
    }
    private static void DestructionEditorNativeSearch()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            var owner = PrepareDestructionCivilization(game, runtime);
            runtime.Process.Rules.Leaders[2].Color = owner.Value; runtime.Process.Rules.Leaders[2].TimesUsed = 0;
            foreach (ref var tile in runtime.World.Map.Tiles) tile.Terrain = Terrain.Ocean;
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var command = game.Editor.SubmitDestruction(DestructionDraft(game, civilization: owner)).Correlation.Command;
            Equal(true, game.AdvanceOne()); Equal(CommandStatus.Pending, game.Player.Result(command)!.Status);
            Equal(null, game.Player.Result(command)!.Interaction); Equal(false, game.Player.Cancel(command).Accepted);
            int history = runtime.World.Eliminations.Count;
            RestoreDestructionEditorOwner(game, ordinary, new([]), (restored, target, _) =>
            {
                SameDestructionEditorOwners(game, runtime, restored, target, command);
                Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                SameDestructionEditorOwners(game, runtime, restored, target, command);
                Equal(history, target.World.Eliminations.Count); Equal(CommandStatus.Pending, restored.Player.Result(command)!.Status);
                RestoreDestructionEditorOwner(restored, ordinary, new([]), (again, final, _) =>
                { SameDestructionEditorOwners(restored, target, again, final, command); });
                for (int step = 0; step < 40 && !game.Player.Result(command)!.Status.Terminal(); ++step)
                { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                SameDestructionEditorOwners(game, runtime, restored, target, command);
                Equal(history, target.World.Eliminations.Count);
            });
        });
    }
    private static void DestructionEditorNativeHolds()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, point) =>
            {
                runtime.World.Civilizations[game.Player.Identity.Observer.Value].Government = Government.Republic;
                var rates = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                game.AdvanceOne(); ResearchReply(game, rates, 5); ResearchReply(game, rates, 2);
                Equal(true, game.Player.Cancel(rates).Accepted); game.AdvanceOne();
                var command = SubmitNativeDestruction(game, point);
                RestoreDestructionEditorOwner(game, ordinary, new([]), (restored, target, _) =>
                {
                    game.AdvanceOne(); restored.AdvanceOne(); SameDestructionEditorOwners(game, runtime, restored, target, command);
                    var originalRates = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                    var restoredRates = restored.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                    Equal(originalRates, restoredRates); game.AdvanceOne(); restored.AdvanceOne();
                    SameDestructionEditorOwners(game, runtime, restored, target, originalRates);
                    Equal(true, restored.Player.Result(restoredRates)!.Interaction!.Spec.Prompt.Contains("Hold: Science", StringComparison.Ordinal));
                });
            });
    }
    private static void DestructionEditorNativeValidation()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, point) =>
        {
            PrepareDestructionPretext(game, runtime, point);
            var command = SubmitNativeDestruction(game, point); game.AdvanceOne();
            byte[] image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()) : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
            int start = image.AsSpan().IndexOf("OC2CON01"u8), length = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(start - 4));
            Equal(true, start > 5);
            var child = NativeContactStateCodec.DecodeDestruction(image.AsSpan(start, length));
            var changed = NativeContactStateCodec.Encode(child with { Cursor = new(child.Cursor.X + 1, child.Cursor.Y) });
            Equal(length, changed.Length); Reject(bytes => changed.CopyTo(bytes, start));
            Reject(bytes => bytes[start - 5] = 0);
            Reject(bytes => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(start - 4), int.MaxValue));
            Reject(bytes => bytes[start + 9] ^= 1);
            int prepared = image.AsSpan().LastIndexOf(Encoding.Unicode.GetBytes(game.Player.Result(command)!.Interaction!.Spec.Prompt));
            Equal(true, prepared > start); Reject(bytes => bytes[prepared] = (byte)'X');
            foreach (int version in Enumerable.Range(1, ordinary ? 8 : 11))
                Reject(bytes => Encoding.ASCII.GetBytes(version.ToString("D2")).CopyTo(bytes, 6));
            DecodeRejected(NativeRecordSeal(image[..^33])); DecodeRejected(NativeRecordSeal(image[..^32].Concat(new byte[1]).ToArray()));
            Equal(CommandStatus.AwaitingInteraction, game.Player.Result(command)!.Status);
            void Reject(Action<byte[]> change) { var bytes = image[..^32]; change(bytes); DecodeRejected(NativeRecordSeal(bytes)); }
            void DecodeRejected(byte[] bytes)
            {
                if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(bytes));
                else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(bytes));
            }
        });
    }
    private static void DestructionEditorNativeReplay()
    {
        foreach (int boundary in Enumerable.Range(0, 4)) WithUnitEditorOwner(false, (game, runtime, point) =>
        {
            PrepareDestructionPretext(game, runtime, point);
            var command = SubmitNativeDestruction(game, point);
            if (boundary > 0) game.AdvanceOne();
            if (boundary == 2) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 1).Accepted);
            if (boundary == 3) Equal(true, game.Player.Cancel(command).Accepted);
            using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
            if (boundary == 0) game.AdvanceOne();
            if (boundary < 2) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 1).Accepted);
            Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            var document = NativeReplayRoundTrip(recording.Capture()); Equal("OC2OWN12", Encoding.ASCII.GetString(document.Owner.ToArray(), 0, 8));
            WithReplayedNativeScenario(document, (restored, target) => SameDestructionEditorOwners(game, runtime, restored, target, command));
        });
    }
}
