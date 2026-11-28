using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private const string NativePlayerMessage = """{"version":1,"kind":"message","prompt":"Player checkpoint 世界","options":[{"id":"ack","label":"OK"}],"timeout_ms":600000,"default":"ack"}""";
    private const string NativePlayerText = """{"version":1,"kind":"choose","prompt":"Name 世界","options":[{"id":"send","label":"Submit"}],"text":{"label":"Name","initial":"Initial","maximum_length":32,"submit":"send"},"timeout_ms":600000,"default":"send"}""";

    private static void NativePlayerOwnerDialogs()
    {
        foreach (string stage in new[] { "new", "new-cancel", "waiting", "accepted", "text", "cancel", "own-cancel", "timeout" })
        {
            using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
            OwnedCommand(game, SinglePlayerSession.Advance);
            var scenario = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All,
                [SessionRuntime.ScenarioMoney], new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer)));
            var earlier = scenario.Submit(ScenarioMoneyRequest(19)); Equal(true, game.AdvanceOne());
            var player = game.Bind(ControllerKind.Automation); var other = game.Bind(ControllerKind.Automation);
            var players = new OwnedList<ClientIdentity>([player.Identity, other.Identity]);
            var pending = player.Submit(PlayerDialog.Request(stage == "text" ? NativePlayerText : NativePlayerMessage));
            Equal(CommandStatus.Pending, pending.Status);
            if (stage is not ("new" or "new-cancel")) { Equal(true, game.AdvanceOne()); }
            var interaction = player.Result(pending.Correlation.Command)!.Interaction;
            if (stage is "accepted" or "text")
            {
                Equal(false, other.Reply(interaction!.Id, 0).Accepted);
                Equal(true, (stage == "text" ? game.Player.Reply(interaction.Id, 0, "Saved 世界") : game.Player.Reply(interaction.Id, 0)).Accepted);
            }
            if (stage is "new-cancel" or "own-cancel") { Equal(true, player.Cancel(pending.Correlation.Command).Accepted); }
            if (stage == "cancel") { Equal(true, game.Player.Cancel(pending.Correlation.Command).Accepted); }
            if (stage == "timeout") { Equal(1, f.Candidate!.ExpireInteractions(interaction!.Spec.Deadline!.Value)); }
            Equal(false, game.CanCaptureNativeScenarioOwner);
            Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
            var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner(players));
            Equal(pending.Correlation.Command, saved.PendingPlayerCommand);
            Equal(players, saved.PlayerAuthorizations);
            using var next = new LoadedOwnerFixture();
            var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch); clock.Advance(1000);
            var restoration = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                saved.Authorizations, clock, authorizedPlayers: players);
            Equal(scenario.Result(earlier.Correlation.Command), restoration.Scenarios.Single().Result(earlier.Correlation.Command));
            using var restored = restoration.Game; var resumed = restoration.Players[0];
            Equal(player.Identity, resumed.Identity); Equal(player.SubmissionCursor, resumed.SubmissionCursor);
            Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
            Sequence(OpenCiv2.Formats.NativeWorldCodec.Encode(f.Candidate!.World, f.Candidate.Process),
                OpenCiv2.Formats.NativeWorldCodec.Encode(next.Candidate!.World, next.Candidate.Process));
            Equal(f.Candidate.GameplayRandom.Capture(), next.Candidate.GameplayRandom.Capture());
            Equal(f.Candidate.PresentationRandom.Capture(), next.Candidate.PresentationRandom.Capture());
            var before = player.Updates(); var after = resumed.Updates();
            Equal(before.Count, after.Count);
            for (int i = 0; i < before.Count; ++i)
            { Equal(before[i] with { Interaction = after[i].Interaction }, after[i]); }
            if (stage == "new") { Equal(true, restored.AdvanceOne()); }
            if (stage is "new" or "waiting")
            {
                var prompt = resumed.Result(pending.Correlation.Command)!.Interaction!;
                if (stage == "new") { Equal(601000UL, prompt.Spec.Deadline); }
                else { Equal(interaction!.Id, prompt.Id); }
                Equal(true, prompt.Spec.Deadline >= 1000 && prompt.Spec.Deadline <= 601000);
                clock.Advance(checked((uint)(prompt.Spec.Deadline!.Value - clock.Milliseconds - 1)));
                Equal(0, next.Candidate!.ExpireInteractions(clock.Milliseconds));
                clock.Advance(1); Equal(1, next.Candidate!.ExpireInteractions(clock.Milliseconds));
            }
            Equal(true, restored.AdvanceOne());
            var result = resumed.Result(pending.Correlation.Command)!;
            Equal(CommandStatus.Completed, result.Status);
            Equal(stage is "new" or "waiting" or "timeout" ? "TimedOut" : stage is "cancel" or "new-cancel" or "own-cancel" ? "Cancelled" : "Accepted",
                ((CommandValue.Text)CommandDescriptor.Value(result.Result, "outcome")).Value);
            if (stage == "text") { Equal("Saved 世界", ((CommandValue.Text)CommandDescriptor.Value(result.Result, "text")).Value); }
            Equal(false, restored.AdvanceOne());
            Equal(result, resumed.Result(pending.Correlation.Command));
            Equal(null, restored.CaptureNativeScenarioOwner(players).PendingPlayerCommand);
        }
    }

    private static LoadedSinglePlayerServices NativeProductionDeliveryServices(LoadedSinglePlayerServices services)
    {
        var present = services.Present;
        return services with
        {
            Present = (runtime, current, recipient, gameplay) =>
        {
            runtime.RegisterCommand(new(new(1, "test.production-delivery", "Queue fixture production notifications", AccessClass.Player,
                new([]), new([])), (_, _, _) => new(), _ => new TestContinuation((context, _) =>
                {
                    var city = Enumerable.Range(0, context.World.Entities.Cities.End).Select(i => new CitySlot((ushort)i)).First(slot => context.World.Entities.Cities.Live(slot) && context.World.Entities.Cities.At(slot).Owner == context.Actor.Civilization);
                    var target = new CityTarget(city, context.World.Entities.Cities.At(city).Token);
                    for (int i = 0; i < 35; ++i)
                    { context.Effect("fixture.production", new([])); context.CityProductionCompleted!(target, i); }
                    return new();
                })));
            return present(runtime, current, recipient, gameplay);
        }
        };
    }
    private static void NativePlayerOwnerDelivery()
    {
        using var f = new LoadedOwnerFixture(); f.Services = NativeProductionDeliveryServices(f.Services);
        using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
        OwnedCommand(game, SinglePlayerSession.Advance);
        var a = game.Bind(ControllerKind.Automation); var b = game.Bind(ControllerKind.Automation);
        var settler = a.OwnUnits().Records.First(u => u.Type.Value == 0);
        var founded = DriveOwnedGame(game, a, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
        Equal(CommandStatus.Completed, founded.Status); Equal(true, founded.Committed.Count > 0);
        var produced = DriveOwnedGame(game, a, new("test.production-delivery", new([])));
        Equal(CommandStatus.Completed, produced.Status);
        var baseline = b.TakeCityProductionEvents(); Equal(32, baseline.Events.Count); Equal(3, baseline.Dropped);
        // Drain only one binding, leaving the other private delivery queue intact.
        var expected = a.Updates(); Equal(true, expected.Count > 0);
        var players = new OwnedList<ClientIdentity>([a.Identity, b.Identity]);
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner(players));
        using var next = new LoadedOwnerFixture(); next.Services = NativeProductionDeliveryServices(next.Services);
        var restoration = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), _ => { }, _ => { },
            saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch), authorizedPlayers: players);
        using var restored = restoration.Game; var first = restoration.Players[0]; var second = restoration.Players[1];
        SameNativeOwners(f.Candidate!, next.Candidate!);
        Equal(a.SubmissionCursor, first.SubmissionCursor); Equal(b.SubmissionCursor, second.SubmissionCursor);
        Equal(produced, first.Result(produced.Correlation.Command));
        Equal(0, first.Updates().Count); Equal(b.Updates(), second.Updates());
        Equal(baseline, first.TakeCityProductionEvents()); Equal(CityProductionEvents.Empty, second.TakeCityProductionEvents());
        Equal(CityProductionEvents.Empty, first.TakeCityProductionEvents());
        // Continued deliveries contain only the newly committed command's effects.
        var continued = DriveOwnedGame(restored, first, new("test.production-delivery", new([])));
        Equal(CommandStatus.Completed, continued.Status);
        Equal(true, first.Updates().All(u => u.Correlation == continued.Correlation));
        Equal(continued.Correlation, first.TakeCityProductionEvents().Events[0].Cause);
    }

    private static void NativePlayerOwnerAdmission()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
        OwnedCommand(game, SinglePlayerSession.Advance);
        var player = game.Bind(ControllerKind.Automation); var players = new OwnedList<ClientIdentity>([player.Identity]);
        Equal(false, game.CanCaptureNativeScenarioOwnerWithPlayers(new([game.Player.Identity])));
        Equal(false, game.CanCaptureNativeScenarioOwnerWithPlayers(new([player.Identity, player.Identity])));
        Equal(false, game.CanCaptureNativeScenarioOwnerWithPlayers(new([player.Identity with { Observer = new(1) }])));
        Throws<InvalidOperationException>(() => game.CaptureNativeScenarioOwner());
        using (f.Candidate!.PinWorld()) { Equal(false, game.CanCaptureNativeScenarioOwnerWithPlayers(players)); }
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner(players));
        using var next = new LoadedOwnerFixture();
        Throws<InvalidDataException>(() => SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), _ => { }, _ => { },
            saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch)));
        Throws<InvalidDataException>(() => SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), _ => { }, _ => { },
            saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch), authorizedPlayers: new([player.Identity with { Access = AccessClass.Developer }])));
        Equal(null, next.Candidate); // Authority rejection precedes creation or binding.
        var extra = game.Bind(ControllerKind.Scripted);
        Equal(false, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
        game.Revoke(extra.Identity);
        var pending = player.Submit(new(SinglePlayerSession.EndTurn, new([])));
        Equal(false, game.CanCaptureNativeScenarioOwnerWithPlayers(players)); // Arbitrary queued mechanics still guarded.
        game.Player.Cancel(pending.Correlation.Command); game.AdvanceOne();
        Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
        game.Revoke(player.Identity); Equal(false, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
        var legacy = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        WithRestoredNativeOwnerState(legacy, (restored, _) =>
        {
            Equal(game.Player.SubmissionCursor, restored.Game.Player.SubmissionCursor);
            var fresh = restored.Game.Bind(ControllerKind.Automation);
            var upgraded = RoundTripNativeOwner(restored.Game.CaptureNativeScenarioOwner(new OwnedList<ClientIdentity>([fresh.Identity])));
            Equal(fresh.Identity, upgraded.PlayerAuthorizations.Single());
        });
    }

    private static void NativePlayerOwnerCodecAdmission()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
        OwnedCommand(game, SinglePlayerSession.Advance);
        var player = game.Bind(ControllerKind.Automation);
        byte[] bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner(new OwnedList<ClientIdentity>([player.Identity])));
        Equal("OC2OWN04", System.Text.Encoding.ASCII.GetString(bytes.AsSpan(0, 8)));
        // Empty player queues yield a fixed 79-byte player extension after the absent round.
        int extension = bytes.Length - 32 - 79;
        Equal(1, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(extension + 8)));
        Equal((byte)1, bytes[extension + 12]); // ClientIdentity presence.
        Equal((int)ControllerKind.Automation, BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(extension + 46)));
        Reject(b => b[7] = (byte)'1');
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(extension + 8), 0));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(extension + 8), 129));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(extension + 46), (int)ControllerKind.Frontend));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(extension + 50), (int)AccessClass.Developer));
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(extension + 13), 999));
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(extension + 54), ulong.MaxValue));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(extension + 70), -1));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(extension + 74), 33));
        Reject(b => b[^33] = 2);
        void Reject(Action<byte[]> edit)
        {
            var invalid = (byte[])bytes.Clone(); edit(invalid);
            SHA256.HashData(invalid.AsSpan(0, invalid.Length - 32)).CopyTo(invalid, invalid.Length - 32);
            Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(invalid));
        }
    }
}
