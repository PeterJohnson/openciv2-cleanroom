using System.Buffers.Binary;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static void WithDesktopUnitCreation(bool ordinary, bool contact, Action<SinglePlayerGame, SessionRuntime, MapPoint> run)
        => WithUnitEditorOwner(ordinary, (game, runtime, point) =>
        {
            if (contact) PrepareScenarioCreationContact(runtime.World, game.Player.Identity.Observer.Value, point);
            run(game, runtime, point);
        });
    public static void WithUnitCreationFileCheckpoint(int boundary, Action<NativeSinglePlayerOwnerState> run)
        => WithDesktopUnitCreation(true, true, (game, _, point) =>
        {
            var command = SubmitNativeUnit(game, point);
            if (boundary > 0) game.AdvanceOne();
            if (boundary == 2) game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 1);
            if (boundary == 3) game.Player.Cancel(command);
            run(game.CaptureNativeOwner());
        });
    private static CommandId SubmitNativeUnit(SinglePlayerGame game, MapPoint point)
    {
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var update = game.Editor.SubmitUnitCreation(UnitEditorDraft(game, point));
        Equal(CommandStatus.Pending, update.Status); return update.Correlation.Command;
    }
    private static void RestoreUnitEditorOwner(SinglePlayerGame game, bool ordinary, OwnedList<ClientIdentity> players,
        Action<SinglePlayerGame, SessionRuntime, OwnedList<IPlayerClient>> run)
    {
        using var fixture = new LoadedOwnerFixture(); var services = NativeOwnerRestoreServices(fixture);
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            var saved = game.CaptureNativeOwner(players); Equal(true, saved.PendingPlayerCommand is not null);
            byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(saved); Equal("OC2ONE08", Encoding.ASCII.GetString(bytes, 0, 8));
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
            byte[] bytes = NativeScenarioOwnerStateCodec.Encode(saved); Equal("OC2OWN11", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeScenarioOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(decoded));
            Equal(saved.PendingPlayerCommand, decoded.PendingPlayerCommand);
            var updates = game.Player.Updates();
            var restoration = SinglePlayerGame.RestoreNativeScenarioOwner(decoded, services, _ => { }, _ => { }, decoded.Authorizations, clock, authorizedPlayers: players);
            using var restored = restoration.Game;
            Equal(updates, restored.Player.Updates()); run(restored, fixture.Candidate!, restoration.Players);
        }
    }
    private static void SameUnitEditorOwners(SinglePlayerGame game, SessionRuntime runtime, SinglePlayerGame restored, SessionRuntime target, CommandId command)
    {
        Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
        Equal(game.Player.Result(command), restored.Player.Result(command));
        Equal(game.Player.ObserveNotices(), restored.Player.ObserveNotices());
        SameNativeReplayWorld(runtime, target);
        Equal(false, restored.Player.Commands().Any(c => c.Name == "editor.unit-creation"));
    }
    private static void UnitEditorNativeQueued()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool cancel in new[] { false, true })
                foreach (bool automation in new[] { false, true })
                    WithUnitEditorOwner(ordinary, (game, runtime, point) =>
                    {
                        if (!ordinary) TechnologyClient(game); // Retain independent scenario authority and its command ledger.
                        var task = automation ? game.Bind(ControllerKind.Automation) : null;
                        OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                        uint next = runtime.Process.Tokens.NextUnit;
                        var command = SubmitNativeUnit(game, point);
                        Equal("editor_busy", game.Editor.SubmitUnitCreation(new(0, game.Player.Identity.Observer, 0, point, false)).Code);
                        if (cancel) Equal(true, game.Player.Cancel(command).Accepted);
                        RestoreUnitEditorOwner(game, ordinary, players, (restored, target, tasks) =>
                        {
                            if (task is not null) Equal(task.Updates(), tasks.Single().Updates());
                            SameUnitEditorOwners(game, runtime, restored, target, command);
                            Equal(next, target.Process.Tokens.NextUnit);
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            SameUnitEditorOwners(game, runtime, restored, target, command);
                            Equal(cancel ? CommandStatus.Cancelled : CommandStatus.Completed, restored.Player.Result(command)!.Status);
                            Equal(next + (cancel ? 0u : 1u), target.Process.Tokens.NextUnit);
                            Equal(true, restored.Editor.Status.Available); Equal(false, restored.AdvanceOne());
                        });
                    });
    }
    private static void UnitEditorNativeContact()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                foreach (bool cancel in new[] { false, true })
                    WithUnitEditorOwner(ordinary, (game, runtime, point) =>
                    {
                        PrepareScenarioCreationContact(runtime.World, game.Player.Identity.Observer.Value, point);
                        var task = game.Bind(ControllerKind.Automation); var command = SubmitNativeUnit(game, point);
                        uint next = runtime.Process.Tokens.NextUnit; Equal(true, game.AdvanceOne());
                        var prompt = game.Player.Result(command)!.Interaction!; Equal(true, prompt is not null);
                        int slot = Enumerable.Range(0, runtime.World.Entities.Units.End).Single(i => runtime.World.Entities.Units.Storage[i].Token.Value == next);
                        Equal(false, runtime.World.Entities.Units.Storage[slot].Flags.Veteran);
                        Equal("editor_busy", game.Editor.SubmitUnitCreation(new(0, game.Player.Identity.Observer, 0, point, false)).Code);
                        if (accepted) Equal(true, cancel ? task.Cancel(command).Accepted : task.Reply(prompt!.Id, 1).Accepted);
                        RestoreUnitEditorOwner(game, ordinary, new([task.Identity]), (restored, target, tasks) =>
                        {
                            Equal(task.Updates(), tasks.Single().Updates()); SameUnitEditorOwners(game, runtime, restored, target, command);
                            Equal(false, target.World.Entities.Units.Storage[slot].Flags.Veteran);
                            if (!accepted)
                            {
                                Equal(false, restored.AdvanceOne()); Equal(prompt, restored.Player.Result(command)!.Interaction);
                                Equal(true, cancel ? task.Cancel(command).Accepted : task.Reply(prompt!.Id, 1).Accepted);
                                Equal(true, cancel ? tasks.Single().Cancel(command).Accepted : tasks.Single().Reply(prompt!.Id, 1).Accepted);
                            }
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            SameUnitEditorOwners(game, runtime, restored, target, command);
                            Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                            Equal(true, target.World.Entities.Units.Storage[slot].Flags.Veteran); Equal(next + 1, target.Process.Tokens.NextUnit);
                            Equal(false, restored.Player.Reply(prompt!.Id, 1).Accepted);
                        });
                    });
        // Walk real intelligence, audience and gift choices. Each boundary is independently restored
        // both while waiting and after the reply has been accepted, before consuming it once.
        WithScenarioCreationOwner((game, runtime, point) =>
        {
            for (int other = 1; other < EntityLimits.Civilizations; ++other)
                runtime.World.Civilizations[game.Player.Identity.Observer.Value].Treaties[other].Embassy = true;
            var command = SubmitNativeUnit(game, point); uint next = runtime.Process.Tokens.NextUnit; game.AdvanceOne();
            bool intelligence = false, gift = false; int decisions = 0;
            for (int step = 0; step < 50 && !game.Player.Result(command)!.Status.Terminal(); ++step)
            {
                if (game.Player.Result(command)!.Interaction is not { } prompt) { Equal(true, game.AdvanceOne()); continue; }
                ++decisions; int reply = prompt.Spec.Choices[0];
                if (prompt.Spec.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal) && !intelligence && prompt.Spec.Choices.Contains(2))
                { reply = 2; intelligence = true; }
                else if (prompt.Spec.Prompt.StartsWith("Speak with", StringComparison.Ordinal) && !gift && prompt.Spec.Choices.Contains(8))
                { reply = 8; gift = true; }
                RestoreUnitEditorOwner(game, false, new([]), (restored, target, _) =>
                {
                    SameUnitEditorOwners(game, runtime, restored, target, command);
                    Equal(true, game.Player.Reply(prompt.Id, reply).Accepted); Equal(true, restored.Player.Reply(prompt.Id, reply).Accepted);
                    RestoreUnitEditorOwner(restored, false, new([]), (again, final, _) =>
                    {
                        Equal(true, game.AdvanceOne()); Equal(true, again.AdvanceOne());
                        SameUnitEditorOwners(game, runtime, again, final, command); Equal(next + 1, final.Process.Tokens.NextUnit);
                    });
                });
            }
            Equal(true, intelligence); Equal(true, gift); Equal(true, decisions > 1);
            Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            var unit = ((CommandValue.Unit)CommandDescriptor.Value(game.Player.Result(command)!.Result, "unit")).Value;
            Equal(true, runtime.World.Entities.Units.At(unit.Slot).Flags.Veteran);
        }, contact: true);
    }
    private static void UnitEditorNativeHolds()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, point) =>
            {
                runtime.World.Civilizations[game.Player.Identity.Observer.Value].Government = Government.Republic;
                var rates = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                game.AdvanceOne(); ResearchReply(game, rates, 5); ResearchReply(game, rates, 2);
                Equal(true, game.Player.Cancel(rates).Accepted); game.AdvanceOne();
                var command = SubmitNativeUnit(game, point);
                RestoreUnitEditorOwner(game, ordinary, new([]), (restored, target, _) =>
                {
                    game.AdvanceOne(); restored.AdvanceOne(); SameUnitEditorOwners(game, runtime, restored, target, command);
                    var originalRates = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                    var restoredRates = restored.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                    Equal(originalRates, restoredRates); game.AdvanceOne(); restored.AdvanceOne();
                    SameUnitEditorOwners(game, runtime, restored, target, originalRates);
                    Equal(true, restored.Player.Result(restoredRates)!.Interaction!.Spec.Prompt.Contains("Hold: Science", StringComparison.Ordinal));
                });
            });
    }
    private static void UnitEditorNativeValidation()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, point) =>
            {
                PrepareScenarioCreationContact(runtime.World, game.Player.Identity.Observer.Value, point);
                var command = SubmitNativeUnit(game, point); game.AdvanceOne();
                byte[] image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()) : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                string call = $"editor-unit/{game.Player.Identity.Session.Value}/{command.Value}";
                int text = image.AsSpan().IndexOf(Encoding.Unicode.GetBytes(call)); Equal(true, text > 5);
                int childLength = text + call.Length * 2, childStart = childLength + 4;
                int length = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(childLength));
                var child = NativeContactStateCodec.DecodeUnitCreation(image.AsSpan(childStart, length));
                byte[] changedChild = NativeContactStateCodec.Encode(child with { Type = new((byte)(child.Type.Value + 1)) }); Equal(length, changedChild.Length);
                Reject(bytes => changedChild.CopyTo(bytes, childStart)); // Valid child codec, wrong accepted type.
                Reject(bytes => bytes[text] = (byte)'X'); // Parent correlation/child call.
                Reject(bytes => bytes[text - 5] = 0); // A queued command cannot carry the retained tail.
                Reject(bytes => BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(childLength), int.MaxValue));
                int prepared = image.AsSpan().LastIndexOf(Encoding.Unicode.GetBytes(game.Player.Result(command)!.Interaction!.Spec.Prompt));
                Equal(true, prepared > childStart); Reject(bytes => bytes[prepared] = (byte)'X');
                foreach (int version in Enumerable.Range(1, ordinary ? 7 : 10))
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
    private static void UnitEditorNativeReplay()
    {
        foreach (int boundary in Enumerable.Range(0, 4))
            WithScenarioCreationOwner((game, runtime, point) =>
            {
                var command = SubmitNativeUnit(game, point);
                if (boundary > 0) game.AdvanceOne();
                if (boundary == 2) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 1).Accepted);
                if (boundary == 3) Equal(true, game.Player.Cancel(command).Accepted);
                using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                if (boundary == 0) game.AdvanceOne();
                if (boundary < 2) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 1).Accepted);
                Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                var document = NativeReplayRoundTrip(recording.Capture()); Equal("OC2OWN11", Encoding.ASCII.GetString(document.Owner.ToArray(), 0, 8));
                WithReplayedNativeScenario(document, (restored, target) => SameUnitEditorOwners(game, runtime, restored, target, command));
            }, contact: true);
    }
}
