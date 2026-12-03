using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P07 §10, S02 Negotiation and V05: native owners retain the accepted command,
    // actual child, private prompt and effects across the same scheduler boundary.
    private static void WithForeignOwner(bool ordinary, Action<SinglePlayerGame, SessionRuntime> run)
    { if (ordinary) WithOrdinaryOwner(run); else WithNativeEncyclopediaOwner(run); }
    private static (int Actor, int Other) PrepareForeignOwner(SinglePlayerGame game, SessionRuntime runtime, bool ordinary)
    {
        if (ordinary) return PrepareForeignContact(game, runtime);
        if (!game.NeedsInput) OwnedCommand(game, SinglePlayerSession.Advance);
        var world = runtime.World; int actor = game.Player.Identity.Observer.Value;
        int other = Enumerable.Range(1, 7).First(c => c != actor && world.Globals.CivsAlive.Contains(c));
        // Preserve the package's event handles and media binding. Its entry event is consumed.
        world.Globals.WonderCity[WonderIds.UnitedNations] = BuildingQueries.Destroyed;
        world.Civilizations[actor].Treaties[other] = world.Civilizations[other].Treaties[actor] = default;
        world.Multiplayer.Saved.AutoplayActive = false;
        return (actor, other);
    }
    private static void RestoreForeignOwner(SinglePlayerGame game, bool ordinary, OwnedList<ClientIdentity> players,
        Action<SinglePlayerGame, SessionRuntime, OwnedList<IPlayerClient>> run)
    {
        using var fixture = new LoadedOwnerFixture();
        var services = NativeOwnerRestoreServices(fixture);
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner(players));
            Equal("OC2ONE11", Encoding.ASCII.GetString(bytes, 0, 8));
            var saved = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
            Equal(true, saved.PendingPlayerCommand is { } pending && !game.Player.Result(pending)!.Status.Terminal());
            BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(saved));
            var restored = SinglePlayerGame.RestoreNativeOwner(saved, services, clock, players);
            using var candidate = restored.Game;
            run(candidate, fixture.Candidate!, restored.Players);
        }
        else
        {
            Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
            byte[] bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner(players));
            Equal("OC2OWN15", Encoding.ASCII.GetString(bytes, 0, 8));
            var saved = NativeScenarioOwnerStateCodec.Decode(bytes);
            Equal(true, saved.PendingPlayerCommand is { } pending && !game.Player.Result(pending)!.Status.Terminal());
            BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(saved));
            var restored = SinglePlayerGame.RestoreNativeScenarioOwner(saved, services, _ => { }, _ => { }, saved.Authorizations, clock, authorizedPlayers: players);
            using var candidate = restored.Game;
            run(candidate, fixture.Candidate!, restored.Players);
        }
    }
    private static void ForeignOwnerNavigation()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool automation in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                    WithForeignOwner(ordinary, (game, runtime) =>
                    {
                        var (actor, other) = PrepareForeignOwner(game, runtime, ordinary);
                        if (!ordinary) TechnologyClient(game);
                        runtime.World.Civilizations[actor].Treaties[other].Embassy = true;
                        runtime.World.Civilizations[other].Advances = default(AdvanceSet).With(1);
                        var task = automation ? game.Bind(ControllerKind.Automation) : null;
                        var client = task ?? game.Player;
                        OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                        var command = client.Submit(new(LocalGameplaySession.Foreign, new([]))).Correlation.Command;
                        Equal(true, game.AdvanceOne());
                        foreach (int choice in new[] { other, 3, 101, 0, 0, 0, 8 + other, -2, 8 + other, 6, 0, -1 })
                        {
                            var prompt = game.Player.Result(command)!.Interaction!;
                            Equal(false, client.Reply(prompt.Id, 999).Accepted);
                            if (accepted) Equal(true, client.Reply(prompt.Id, choice).Accepted);
                            RestoreForeignOwner(game, ordinary, players, (restored, target, tasks) =>
                            {
                                SameGovernmentOwners(game, runtime, restored, target, command);
                                Equal(game.Player.Updates(), restored.Player.Updates());
                                if (task is not null)
                                { Equal(task.Updates(), tasks.Single().Updates()); Equal(task.SubmissionCursor, tasks.Single().SubmissionCursor); }
                                if (accepted)
                                { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                                else
                                {
                                    Equal(false, restored.AdvanceOne()); Equal(prompt, restored.Player.Result(command)!.Interaction);
                                    ForeignReply(game, command, choice); ForeignReply(restored, command, choice);
                                }
                                SameGovernmentOwners(game, runtime, restored, target, command);
                            });
                        }
                        Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                        Equal((byte)82, runtime.World.Civilizations[actor].Attitude[other]);
                        // The restored action tail must release input, with unchanged submission identity.
                        var next = game.Player.Submit(new(LocalGameplaySession.Foreign, new([])));
                        Equal(CommandStatus.Pending, next.Status); Equal(true, game.AdvanceOne());
                        ForeignReply(game, next.Correlation.Command, -1);
                    });
    }
    private static void ForeignOwnerQueuedAndCancel()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool automation in new[] { false, true })
                foreach (bool started in new[] { false, true })
                    foreach (bool cancel in new[] { false, true })
                        WithForeignOwner(ordinary, (game, runtime) =>
                        {
                            PrepareForeignOwner(game, runtime, ordinary);
                            var task = automation ? game.Bind(ControllerKind.Automation) : null;
                            OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                            var command = (task ?? game.Player).Submit(new(LocalGameplaySession.Foreign, new([]))).Correlation.Command;
                            if (started) Equal(true, game.AdvanceOne());
                            if (cancel) Equal(true, game.Player.Cancel(command).Accepted);
                            RestoreForeignOwner(game, ordinary, players, (restored, target, _) =>
                            {
                                SameGovernmentOwners(game, runtime, restored, target, command);
                                if (!started || cancel) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                                if (!cancel) { ForeignReply(game, command, -1); ForeignReply(restored, command, -1); }
                                Equal(cancel && !started ? CommandStatus.Cancelled : CommandStatus.Completed, restored.Player.Result(command)!.Status);
                                SameGovernmentOwners(game, runtime, restored, target, command);
                                var next = game.Player.Submit(new(LocalGameplaySession.Foreign, new([])));
                                Equal(next, restored.Player.Submit(new(LocalGameplaySession.Foreign, new([]))));
                                Equal(CommandStatus.Pending, next.Status);
                                Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                                SameGovernmentOwners(game, runtime, restored, target, next.Correlation.Command);
                            });
                        });
    }
    private static void ForeignOwnerVeto()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                foreach (bool deny in new[] { false, true })
                    WithForeignOwner(ordinary, (game, runtime) =>
                    {
                        var (actor, other) = PrepareForeignOwner(game, runtime, ordinary);
                        var entry = ordinary ? NegotiationEvent(runtime.World, actor, other, deny: deny) : runtime.World.Events.Collection.At(0);
                        entry.Values = new()
                        {
                            Trigger = EventTrigger.Negotiation,
                            WhoCiv = actor,
                            WhomCiv = other,
                            TalkerType = 4,
                            ListenerType = 4,
                            DenyNegotiation = deny
                        };
                        entry.Values.Actions = new() { ChangeMoney = true, Text = true, JustOnce = deny };
                        entry.Values.MoneyReceiverCiv = actor; entry.Values.MoneyAmount = 11;
                        entry.SetString(4, new("Retained owner permission"));
                        int gold = runtime.World.Civilizations[actor].Gold;
                        var command = OpenForeignContact(game); ForeignReply(game, command, 16 + other);
                        Equal(gold + 11, runtime.World.Civilizations[actor].Gold);
                        if (!deny) entry.Values.DenyNegotiation = true; // The second, independent gate sees this change.
                        foreach (int boundary in new[] { 0, 1 })
                        {
                            if (accepted) Equal(true, game.Player.Reply(RequiredInteraction(game.Player, command), 0).Accepted);
                            RestoreForeignOwner(game, ordinary, new([]), (restored, target, _) =>
                            {
                                SameGovernmentOwners(game, runtime, restored, target, command);
                                if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                                else { ForeignReply(game, command, 0); ForeignReply(restored, command, 0); }
                                SameGovernmentOwners(game, runtime, restored, target, command);
                                Equal(gold + (deny ? 11 : 22), target.World.Civilizations[actor].Gold);
                            });
                        }
                        Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                        Equal(!deny, runtime.World.Civilizations[actor].Treaties[other].Contact);
                        if (deny) Equal(true, entry.Values.Actions.Consumed);
                    });
    }
    private static void ForeignOwnerAudience()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                WithForeignOwner(ordinary, (game, runtime) =>
                {
                    var (actor, other) = PrepareForeignOwner(game, runtime, ordinary); var world = runtime.World;
                    if (ordinary) world.Events.Loaded = false;
                    world.Civilizations[actor].Treaties[other] = world.Civilizations[other].Treaties[actor] = new() { Alliance = true, Peace = true };
                    world.Civilizations[other].Attitude[actor] = 0; world.Civilizations[other].DiploRequestCount = 0;
                    world.Civilizations[actor].Gold = 200; world.Civilizations[other].Gold = 300;
                    var command = OpenForeignContact(game); ForeignReply(game, command, 16 + other);
                    for (int i = 0; i < 100 && !game.Player.Result(command)!.Interaction!.Spec.Prompt.StartsWith("Speak with"); ++i)
                    { Step(game.Player.Result(command)!.Interaction!.Spec.Choices.Contains(0) ? 0 : game.Player.Result(command)!.Interaction!.Spec.Choices[0]); }
                    Equal(true, game.Player.Result(command)!.Interaction!.Spec.Prompt.StartsWith("Speak with"));
                    Step(8); Step(2);
                    int amount = game.Player.Result(command)!.Interaction!.Spec.Choices.First(c => c > 0);
                    int before = world.Civilizations[actor].Gold;
                    Step(amount); Equal(before - amount, world.Civilizations[actor].Gold);
                    Step(0); Equal(before - amount, world.Civilizations[actor].Gold);
                    Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                    Equal(false, world.Diplomacy.AiMeetingActive);
                    void Step(int choice)
                    {
                        if (accepted) Equal(true, game.Player.Reply(RequiredInteraction(game.Player, command), choice).Accepted);
                        RestoreForeignOwner(game, ordinary, new([]), (restored, target, _) =>
                        {
                            SameGovernmentOwners(game, runtime, restored, target, command);
                            if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                            else { ForeignReply(game, command, choice); ForeignReply(restored, command, choice); }
                            SameGovernmentOwners(game, runtime, restored, target, command);
                        });
                    }
                });
    }
    private static void ForeignOwnerValidation()
    {
        foreach (bool ordinary in new[] { false, true })
            WithForeignOwner(ordinary, (game, runtime) =>
            {
                PrepareForeignOwner(game, runtime, ordinary);
                var command = OpenForeignContact(game);
                byte[] image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())
                    : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                int offset = image.AsSpan().LastIndexOf("OC2FOR01"u8); Equal(true, offset > 4);
                int length = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(offset - 4));
                var component = NativeScenarioOwnerStateCodec.DecodeForeignMinister(image.AsSpan(offset, length));
                Reject(component with { Foreign = component.Foreign! with { Actor = 0 } });
                var prompt = component.Prompt! with { Recipient = new ParticipantId(999) };
                Reject(component with { Chooser = prompt, Prompt = prompt });
                prompt = component.Prompt! with { Prompt = new string('X', component.Prompt.Prompt.Length) };
                Reject(component with { Chooser = prompt, Prompt = prompt });
                var oldVersion = image[..^32]; Encoding.ASCII.GetBytes(ordinary ? "OC2ONE07" : "OC2OWN10").CopyTo(oldVersion, 0);
                DecodeRejected(NativeRecordSeal(oldVersion));
                DecodeRejected(NativeRecordSeal(image[..^33]));
                DecodeRejected(NativeRecordSeal(image[..^32].Concat(new byte[1]).ToArray()));
                ForeignReply(game, command, -1);
                void Reject(ForeignMinisterOperationState state)
                {
                    var bytes = NativeScenarioOwnerStateCodec.EncodeForeignMinister(state);
                    Equal(length, bytes.Length);
                    var changed = image[..^32]; bytes.CopyTo(changed, offset);
                    DecodeRejected(NativeRecordSeal(changed));
                }
                void DecodeRejected(byte[] bytes)
                {
                    if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(bytes));
                    else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(bytes));
                }
            });
    }
    private static void ForeignOwnerReplay()
    {
        foreach (bool accepted in new[] { false, true })
            WithForeignOwner(false, (game, runtime) =>
            {
                var (actor, other) = PrepareForeignOwner(game, runtime, false);
                var entry = runtime.World.Events.Collection.At(0);
                entry.Values = new()
                {
                    Trigger = EventTrigger.Negotiation,
                    WhoCiv = actor,
                    WhomCiv = other,
                    TalkerType = 4,
                    ListenerType = 4,
                    DenyNegotiation = true,
                    Actions = new() { Text = true, ChangeMoney = true, JustOnce = true },
                    MoneyReceiverCiv = actor,
                    MoneyAmount = 11
                };
                entry.SetString(4, new("Replay retained veto"));
                var command = OpenForeignContact(game); ForeignReply(game, command, 16 + other);
                if (accepted) Equal(true, game.Player.Reply(RequiredInteraction(game.Player, command), 0).Accepted);
                using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                if (accepted) Equal(true, game.AdvanceOne()); else ForeignReply(game, command, 0);
                ForeignReply(game, command, 0);
                Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                var document = recording.Capture();
                Equal("OC2OWN15", Encoding.ASCII.GetString(document.Owner.ToArray(), 0, 8));
                WithReplayedNativeScenario(document, (restored, target) => SameGovernmentOwners(game, runtime, restored, target, command));
            });
    }
    public static void WithRestoredForeignOwner(bool ordinary, Action<SinglePlayerGame, SessionRuntime, CommandId> run)
        => WithForeignOwner(ordinary, (game, runtime) =>
        {
            var (_, other) = PrepareForeignOwner(game, runtime, ordinary);
            var command = OpenForeignContact(game); ForeignReply(game, command, 8 + other);
            RestoreForeignOwner(game, ordinary, new([]), (restored, target, _) =>
            {
                var pending = ordinary ? restored.CaptureNativeOwner().PendingPlayerCommand : restored.CaptureNativeScenarioOwner().PendingPlayerCommand;
                Equal((CommandId?)command, pending);
                run(restored, target, pending!.Value);
            });
        });

}
