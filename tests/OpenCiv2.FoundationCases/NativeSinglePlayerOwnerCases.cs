using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static void WithOrdinaryOwner(Action<SinglePlayerGame, SessionRuntime> run)
    {
        using var f = new LoadedOwnerFixture();
        run(f.Active, f.Source.Loaded!);
    }
    public static void WithRestoredOrdinaryOwner(NativeSinglePlayerOwnerState saved,
        Action<NativeSinglePlayerOwnerRestoration, SessionRuntime> run, Func<LoadedSinglePlayerServices, LoadedSinglePlayerServices>? configure = null)
    {
        using var f = new LoadedOwnerFixture();
        var services = NativeOwnerRestoreServices(f);
        var restored = SinglePlayerGame.RestoreNativeOwner(saved, configure?.Invoke(services) ?? services,
            new ManualPlatformClock(DateTimeOffset.UnixEpoch), saved.PlayerAuthorizations);
        using var game = restored.Game;
        run(restored, f.Candidate!);
    }
    // M5 explicit task-owner foundations, F04 input, F06 retained data and S02 events.
    // Authored cleanroom fixtures; these are not original-game observations.
    private static NativeSinglePlayerOwnerState RoundTripSingleOwner(NativeSinglePlayerOwnerState saved)
    {
        byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(saved);
        Equal("OC2ONE01", System.Text.Encoding.ASCII.GetString(bytes.AsSpan(0, 8)));
        var decoded = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
        Sequence(bytes, NativeSinglePlayerOwnerStateCodec.Encode(decoded));
        Equal(saved.ReadGameplay(), decoded.ReadGameplay());
        Array.Fill(bytes, (byte)0);
        return decoded;
    }

    private static void NativeSingleOwnerResume()
    {
        foreach (bool custom in new[] { false, true })
            foreach (bool loaded in new[] { false, true })
            {
                using var source = new LoadedOwnerFixture();
                SinglePlayerGame game;
                SessionRuntime runtime;
                if (loaded)
                {
                    if (custom) { source.Services = source.Services with { Bundle = CustomFortressBundle() }; }
                    game = source.Load().Game!; runtime = source.Candidate!;
                    OwnedCommand(game, SinglePlayerSession.Advance);
                }
                else if (custom)
                {
                    source.Source.Services = source.Source.Services with { Bundle = CustomFortressBundle() };
                    game = source.Source.Start(914)!; runtime = source.Source.Loaded!;
                }
                else { game = source.Active; runtime = source.Source.Loaded!; }
                using var owned = game;
                if (!game.NeedsInput) { OwnedCommand(game, SinglePlayerSession.Advance); }
                var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
                var founded = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Found,
                    new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
                Equal(CommandStatus.Completed, founded.Status);
                var prepared = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.PrepareAdvisor,
                    new([new("kind", new CommandValue.Integer((int)AdvisorKind.Military))])));
                Equal(CommandStatus.Completed, prepared.Status);
                var report = game.Player.ObserveAdvisor(AdvisorKind.Military); Equal(true, report is not null);
                var rejected = game.Player.Submit(new("not-a-command", new([])));
                Equal(CommandStatus.Rejected, rejected.Status);
                game.Player.Updates(); Equal(true, game.RetireCommand(prepared.Correlation.Command));
                ulong cursor = game.Player.SubmissionCursor;
                Equal(rejected.Correlation.Command.Value, cursor);
                var saved = RoundTripSingleOwner(game.CaptureNativeOwner());
                using var target = new LoadedOwnerFixture(); target.Source.Views.Clear();
                using var restored = SinglePlayerGame.RestoreNativeOwner(saved, NativeOwnerRestoreServices(target),
                    new ManualPlatformClock(DateTimeOffset.UnixEpoch)).Game;
                Equal(0, target.Reads); Equal(0, target.Parses); Equal(0, target.Music); Equal(0, target.Source.Views.Count);
                Equal(cursor, restored.Player.SubmissionCursor); Equal(game.Player.Identity, restored.Player.Identity);
                Equal(null, restored.Player.Result(rejected.Correlation.Command));
                Equal(founded, restored.Player.Result(founded.Correlation.Command));
                Equal(report, restored.Player.ObserveAdvisor(AdvisorKind.Military));
                Equal(game.RuleIdentity, restored.RuleIdentity); Equal(custom, restored.RuleIdentity.CustomMode);
                Equal(game.Player.ObserveSinglePlayer(), restored.Player.ObserveSinglePlayer());
                SameNativeOwners(runtime, target.Candidate!);
                foreach (var owner in new[] { game, restored })
                {
                    Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
                    Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
                }
                SameNativeOwners(runtime, target.Candidate!);
                Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
                var again = RoundTripSingleOwner(restored.CaptureNativeOwner());
                Equal(saved.ReadGameplay(), again.ReadGameplay());
            }
    }

    private static void NativeSingleOwnerAdmission()
    {
        using var f = new LoadedOwnerFixture(); var game = f.Active;
        var player = game.Bind(ControllerKind.Automation); var players = new OwnedList<ClientIdentity>([player.Identity]);
        Equal(false, game.CanCaptureNativeOwner); Throws<InvalidOperationException>(() => game.CaptureNativeOwner());
        Equal(false, game.CanCaptureNativeOwnerWithPlayers(new([game.Player.Identity])));
        Equal(false, game.CanCaptureNativeOwnerWithPlayers(new([player.Identity, player.Identity])));
        Equal(false, game.CanCaptureNativeOwnerWithPlayers(new([player.Identity with { Observer = new(1) }])));
        using (f.Source.Loaded!.PinWorld()) { Equal(false, game.CanCaptureNativeOwnerWithPlayers(players)); }
        var saved = RoundTripSingleOwner(game.CaptureNativeOwner(players));
        using var next = new LoadedOwnerFixture();
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        Throws<InvalidDataException>(() => SinglePlayerGame.RestoreNativeOwner(saved, NativeOwnerRestoreServices(next), clock));
        Throws<InvalidDataException>(() => SinglePlayerGame.RestoreNativeOwner(saved, NativeOwnerRestoreServices(next), clock,
            new([player.Identity with { Access = AccessClass.Developer }])));
        Equal(null, next.Candidate);
        var extra = game.Bind(ControllerKind.Scripted); Equal(false, game.CanCaptureNativeOwnerWithPlayers(players));
        game.Revoke(extra.Identity);
        var pending = player.Submit(new(SinglePlayerSession.EndTurn, new([])));
        Equal(false, game.CanCaptureNativeOwnerWithPlayers(players));
        game.Player.Cancel(pending.Correlation.Command); game.AdvanceOne();
        Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
        game.Revoke(player.Identity); Equal(false, game.CanCaptureNativeOwnerWithPlayers(players));
        var image = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner());
        void RejectWorld()
        {
            var output = new ByteWriter(); output.Append(image.AsSpan(0, 8));
            int offset = 8;
            for (int i = 0; i < 5; ++i)
            {
                int length = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(offset));
                var block = i == 0 ? NativeWorldCodec.Encode(f.Source.Loaded!.World, f.Source.Loaded.Process)
                    : image.AsSpan(offset + 4, length).ToArray();
                output.I32(block.Length); output.Append(block); offset += length + 4;
            }
            output.Append(SHA256.HashData(output.ToArray()));
            var changed = NativeSinglePlayerOwnerStateCodec.Decode(output.ToArray());
            Throws<InvalidDataException>(() => SinglePlayerGame.RestoreNativeOwner(changed, NativeOwnerRestoreServices(next), clock));
            Equal(null, next.Candidate);
        }
        var world = f.Source.Loaded!.World;
        world.Multiplayer.LocalHuman = 1; RejectWorld(); world.Multiplayer.LocalHuman = 4;
        var humans = world.Globals.HumanPlayers;
        world.Globals.HumanPlayers = humans.With(1); RejectWorld(); world.Globals.HumanPlayers = humans;
        world.Globals.Multiplayer = GameMode.Hotseat; RejectWorld(); world.Globals.Multiplayer = GameMode.SinglePlayer;
        using var nativeFixture = new LoadedOwnerFixture(); using var native = StartNativeOwner(nativeFixture, NativeOwnerSelection(nativeFixture, []));
        OwnedCommand(native, SinglePlayerSession.Advance);
        Equal(false, native.CanCaptureNativeOwner); Throws<InvalidOperationException>(() => native.CaptureNativeOwner());
        using var generated = new GeneratedOwnerFixture(); using var recording = generated.Start()!;
        recording.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(recording, SinglePlayerSession.Advance);
        Equal(false, recording.CanCaptureNativeOwner);
        // Mode changes cannot be captured as an ordinary owner.
        game.Player.Updates();
        world.Globals.Multiplayer = GameMode.Hotseat;
        Equal(false, game.CanCaptureNativeOwner);
        Throws<InvalidOperationException>(() => game.CaptureNativeOwner());
    }

    private static void NativeSingleOwnerClassicEvents()
    {
        foreach (bool custom in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
            {
                using var f = new LoadedOwnerFixture(); f.Scenario();
                if (custom) { f.Services = f.Services with { Bundle = CustomFortressBundle() }; }
                using var game = f.Load().Game!;
                OwnedCommand(game, SinglePlayerSession.Advance); // Finish classic load event, retaining its consumed state.
                int gold = f.Candidate!.World.Civilizations[4].Gold;
                var command = SuspendNativeRoundEvent(f, game, EventTrigger.Turn, "Classic checkpoint event");
                var prompt = game.Player.Result(command)!.Interaction!;
                Equal(gold + 7, f.Candidate.World.Civilizations[4].Gold);
                if (accepted) { Equal(true, game.Player.Reply(prompt.Id, 0).Accepted); }
                var saved = RoundTripSingleOwner(game.CaptureNativeOwner());
                Equal(command, saved.PendingPlayerCommand);
                using var target = new LoadedOwnerFixture();
                using var restored = SinglePlayerGame.RestoreNativeOwner(saved, NativeOwnerRestoreServices(target),
                    new ManualPlatformClock(DateTimeOffset.UnixEpoch)).Game;
                Equal(custom, restored.RuleIdentity.CustomMode); Equal(game.RuleIdentity, restored.RuleIdentity);
                Equal(custom ? AdvanceIds.Radio : AdvanceIds.Construction,
                    target.Candidate!.Process.Rules.Definitions.Behaviors!.Requirements[0].Reference);
                Equal(0, target.Reads); Equal(0, target.Parses); Equal(0, target.Music);
                Equal(game.Player.Result(command), restored.Player.Result(command));
                Equal(game.Player.Updates(), restored.Player.Updates());
                Sequence(NativeWorldCodec.Encode(f.Candidate.World, f.Candidate.Process), NativeWorldCodec.Encode(target.Candidate!.World, target.Candidate.Process));
                if (!accepted)
                {
                    Equal(false, restored.AdvanceOne());
                    Equal(true, game.Player.Reply(prompt.Id, 0).Accepted); Equal(true, restored.Player.Reply(prompt.Id, 0).Accepted);
                }
                for (int i = 0; i < 1000 && !game.Player.Result(command)!.Status.Terminal(); ++i)
                { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                Equal(game.Player.Result(command), restored.Player.Result(command));
                SameNativeOwners(f.Candidate, target.Candidate);
                Equal(gold + 7, target.Candidate.World.Civilizations[4].Gold);
                Equal(null, RoundTripSingleOwner(restored.CaptureNativeOwner()).PendingPlayerCommand);
            }
    }

    private static void NativeSingleOwnerCodecAdmission()
    {
        using var f = new LoadedOwnerFixture(); var game = f.Active;
        byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner());
        int[] blocks = new int[5]; int offset = 8;
        for (int i = 0; i < blocks.Length; ++i)
        { blocks[i] = offset; offset += 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset)); }
        Equal(bytes.Length - 32, offset);
        int metadata = blocks[4] + 4;
        Reject(b => b[7] = (byte)'2');
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(blocks[0]), int.MaxValue));
        Reject(b => b[blocks[0] + 20] ^= 1);
        Reject(b => b[blocks[1] + 5] = 0);
        Reject(b => b[metadata] = 2);
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(metadata + 2), 0));
        Reject(b => BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(metadata + 18), 0));
        Reject(b => b[metadata + 34] = 0);
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(metadata + 35), (int)ControllerKind.Automation));
        int archive = blocks[3] + 4;
        int resourceCount = archive + 4 + BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(archive));
        Reject(b => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(resourceCount), 65));
        var truncated = bytes[..^33].Concat(new byte[32]).ToArray(); Rehash(truncated);
        Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(truncated));
        var trailing = bytes[..^32].Concat(new byte[33]).ToArray(); Rehash(trailing);
        Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(trailing));
        var badHash = (byte[])bytes.Clone(); badHash[^1] ^= 1;
        Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(badHash));
        Sequence(bytes, NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
        void Reject(Action<byte[]> edit)
        {
            var invalid = (byte[])bytes.Clone(); edit(invalid); Rehash(invalid);
            Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(invalid));
        }
        static void Rehash(byte[] value) => SHA256.HashData(value.AsSpan(0, value.Length - 32)).CopyTo(value, value.Length - 32);
    }
    private static void NativeSingleOwnerDialogs()
    {
        foreach (string stage in new[] { "new", "new-cancel", "waiting", "accepted", "text", "cancel", "own-cancel", "timeout" })
        {
            using var f = new LoadedOwnerFixture(); using var game = f.Active;
            OwnedCommand(game, SinglePlayerSession.Advance);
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
            if (stage == "timeout") { Equal(1, f.Source.Loaded!.ExpireInteractions(interaction!.Spec.Deadline!.Value)); }
            Equal(false, game.CanCaptureNativeOwner);
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            var saved = RoundTripSingleOwner(game.CaptureNativeOwner(players));
            Equal(pending.Correlation.Command, saved.PendingPlayerCommand);
            Equal(players, saved.PlayerAuthorizations);
            using var next = new LoadedOwnerFixture();
            var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch); clock.Advance(1000);
            var restoration = SinglePlayerGame.RestoreNativeOwner(saved, NativeOwnerRestoreServices(next), clock, players);
            using var restored = restoration.Game; var resumed = restoration.Players[0];
            Equal(player.Identity, resumed.Identity); Equal(player.SubmissionCursor, resumed.SubmissionCursor);
            Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
            Sequence(OpenCiv2.Formats.NativeWorldCodec.Encode(f.Source.Loaded!.World, f.Source.Loaded!.Process),
                OpenCiv2.Formats.NativeWorldCodec.Encode(next.Candidate!.World, next.Candidate.Process));
            Equal(f.Source.Loaded!.GameplayRandom.Capture(), next.Candidate.GameplayRandom.Capture());
            Equal(f.Source.Loaded!.PresentationRandom.Capture(), next.Candidate.PresentationRandom.Capture());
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
            Equal(null, restored.CaptureNativeOwner(players).PendingPlayerCommand);
        }
    }

}
