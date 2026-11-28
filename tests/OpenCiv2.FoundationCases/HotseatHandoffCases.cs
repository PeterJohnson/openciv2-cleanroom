using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static GameState HandoffWorld()
    {
        var world = new GameState(new());
        world.Globals.Multiplayer = GameMode.Hotseat;
        world.Globals.PlayerCiv = 1;
        world.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        world.Globals.CivsAlive = world.Globals.HumanPlayers.With(3);
        world.Multiplayer.LocalHuman = 1;
        world.Multiplayer.HotseatParticipants = world.Globals.HumanPlayers;
        world.Multiplayer.Saved.Centers[1] = new(10, 12);
        world.Multiplayer.Saved.Centers[2] = new(20, 22);
        world.Multiplayer.Saved.TurnTimeLimit = -1999;
        world.Entities.Cities.SetEnd(4);
        world.Entities.Cities.Storage[0] = new() { Owner = new(2), Position = new(1, 1) }; // free
        world.Entities.Cities.Storage[1] = new() { Token = new(1), Owner = new(3), Position = new(2, 2) };
        world.Entities.Cities.Storage[2] = new() { Token = new(2), Owner = new(2), Position = new(4, 6) };
        world.Entities.Cities.Storage[3] = new() { Token = new(3), Owner = new(2), Position = new(8, 10) };
        return world;
    }
    private static void HotseatIntroductionState()
    {
        short[] values = [short.MinValue, -1, 0, 1, 2, short.MaxValue, 127, -2];
        var stored = new MultiplayerRecord { Introduced = new(values) };
        var live = StateConversion.ToLive(ClassicRecords.DecodeMultiplayerRecord(ClassicRecords.Encode(stored)));
        Sequence(values, StateConversion.ToStored(live).Introduced);
        var world = HandoffWorld();
        byte[] legacy = NativeWorldRecordCodec.Encode(world);
        Equal(true, legacy.AsSpan().StartsWith("OC2REC01"u8));
        var old = new GameState(new()); NativeWorldRecordCodec.Decode(legacy).Apply(old);
        Sequence(legacy, NativeWorldRecordCodec.Encode(old));
        world.Multiplayer.Saved = live;
        byte[] extended = NativeWorldRecordCodec.Encode(world);
        Equal(true, extended.AsSpan().StartsWith("OC2REC02"u8));
        var restored = new GameState(new()); NativeWorldRecordCodec.Decode(extended).Apply(restored);
        Sequence(values, StateConversion.ToStored(restored.Multiplayer.Saved).Introduced);
        Sequence(extended, NativeWorldRecordCodec.Encode(restored));
        var container = NativeWorldCodec.Decode(NativeWorldCodec.Encode(world, new()));
        Sequence(values, StateConversion.ToStored(container.World.Multiplayer.Saved).Introduced);
        restored.Multiplayer.Saved.Introduced = default;
        Equal(true, NativeWorldRecordCodec.Encode(restored).AsSpan().StartsWith("OC2REC01"u8));
    }
    private static void HotseatHandoffViews()
    {
        foreach (short introduced in new short[] { 0, 1, 2, -1 })
        {
            var world = HandoffWorld(); world.Multiplayer.Saved.Introduced[2] = introduced;
            int reads = 0;
            using var handoff = new HotseatHandoff(world, () => { ++reads; return new(30, 32); }).Begin(2);
            Equal(HotseatHandoffPhase.PassComputer, handoff.Resume()!.Phase);
            Equal((sbyte)2, world.Globals.PlayerCiv); Equal(1, world.Multiplayer.LocalHuman); Equal(0, reads);
            Equal(new MapPoint(10, 12), world.Multiplayer.Saved.Centers[1]);
            Equal(handoff.Pending, handoff.Resume()); Equal(0, reads);
            var decision = handoff.Resume(new(false)); // HOTSEATTURN dismissal does not cancel handoff.
            Equal(1, reads); Equal(new MapPoint(30, 32), world.Multiplayer.Saved.Centers[1]);
            if (introduced != 1)
            {
                Equal(HotseatHandoffPhase.Introduction, decision!.Phase); Equal(1, world.Multiplayer.LocalHuman);
                handoff.Resume(new(true));
            }
            Equal(new HotseatHandoffResult(2, true, introduced == 1 ? new(20, 22) : new(4, 6), true, -1), handoff.Result);
            Equal((short)1, world.Multiplayer.Saved.Introduced[2]); Equal(2, world.Multiplayer.LocalHuman);
            Equal(CivilizationSet.Only(1).With(2), world.Globals.HumanPlayers);
            Equal(world.Globals.HumanPlayers, world.Multiplayer.HotseatParticipants);
            Equal(null, handoff.Resume()); Equal(1, reads);
        }
        foreach (int resume in new[] { 0, 2 })
        {
            var world = HandoffWorld(); world.Multiplayer.LocalHuman = 2; world.Multiplayer.ResumeCiv = resume;
            world.Entities.Cities.SetEnd(0);
            world.Entities.Units.SetEnd(1);
            world.Entities.Units.Storage[0] = new() { Token = new(1), Owner = new(2), Position = new(50, 52) };
            using var handoff = new HotseatHandoff(world, () => new(40, 42)).Begin(2);
            handoff.Resume(); handoff.Resume(new(true)); handoff.Resume(new(true));
            Equal(new HotseatHandoffResult(2, true, null, resume != 0, resume == 0 ? null : -1), handoff.Result);
            Equal(new MapPoint(40, 42), world.Multiplayer.Saved.Centers[2]);
        }
        foreach (bool deleted in new[] { false, true })
        {
            var world = HandoffWorld();
            using var handoff = new HotseatHandoff(world, () => new(70, 72)).Begin(2);
            handoff.Resume();
            world.Multiplayer.LocalHuman = 3;
            Equal(HotseatHandoffPhase.Introduction, handoff.Resume(new(true))!.Phase);
            if (deleted) { world.Entities.Cities.Storage[2].Token = default; }
            else { world.Entities.Cities.Storage[2].Owner = new(3); }
            handoff.Resume(new(true));
            Equal(new MapPoint(8, 10), handoff.Result!.CenterAndCursor);
            Equal(new MapPoint(70, 72), world.Multiplayer.Saved.Centers[3]);
            Equal(new MapPoint(10, 12), world.Multiplayer.Saved.Centers[1]);
        }
    }
    private static void HotseatHandoffPasswords()
    {
        foreach (bool cancel in new[] { false, true })
        {
            var world = HandoffWorld();
            world.Multiplayer.Saved.Passwords = new(Enumerable.Range(0, 8).Select(c => c == 2 ? "Case 世界" : ""));
            MultiplayerOperations.RefreshPasswordFlags(ref world.Multiplayer);
            using var handoff = new HotseatHandoff(world, () => new(30, 32)).Begin(2);
            Equal(new HotseatHandoffDecision(HotseatHandoffPhase.Password, 2), handoff.Resume());
            Throws<ArgumentException>(() => handoff.Resume(new(true)));
            Throws<ArgumentException>(() => handoff.Resume(new(true, new string('x', 32))));
            Equal(true, handoff.CanCapture);
            Equal(new HotseatHandoffDecision(HotseatHandoffPhase.Password, 2, true), handoff.Resume(new(true, "case 世界")));
            Equal(true, world.TurnLoopActive); Equal(true, world.Multiplayer.Passwords.Pending[2]);
            Equal(HotseatHandoffPhase.PassComputer, handoff.Resume(new(!cancel, cancel ? null : "Case 世界"))!.Phase);
            Equal(!cancel, world.TurnLoopActive); Equal(cancel, world.Multiplayer.Passwords.Pending[2]);
            handoff.Resume(new(true)); handoff.Resume(new(true));
            Equal(true, handoff.Completed); Equal(!cancel, handoff.Result!.PasswordAccepted);
            Equal(2, world.Multiplayer.LocalHuman); Equal((short)1, world.Multiplayer.Saved.Introduced[2]);
            Equal(new MapPoint(30, 32), world.Multiplayer.Saved.Centers[1]);
            Equal(!cancel, world.TurnLoopActive); // Cancellation retains the prescribed state-change prefix.
            Equal("Case 世界", world.Multiplayer.Saved.Passwords[2]);
        }
    }
    private static void HotseatHandoffRestoration()
    {
        foreach (int steps in Enumerable.Range(0, 5))
        {
            var world = HandoffWorld(); world.Multiplayer.Passwords.Pending[2] = true;
            world.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("secret", 8));
            int sourceReads = 0, targetReads = 0;
            using var original = new HotseatHandoff(world, () => { ++sourceReads; return new(60, 62); }).Begin(2);
            HotseatHandoffReply?[] replies = [null, new(true, "secret"), new(true), new(true)];
            for (int i = 0; i < Math.Min(steps, replies.Length); ++i) { original.Resume(replies[i]); }
            var saved = original.Capture();
            var target = new GameState(new()); NativeWorldRecordCodec.Decode(NativeWorldRecordCodec.Encode(world)).Apply(target);
            NativeEntityCodec.Decode(NativeEntityCodec.Encode(world.Entities)).Apply(target.Entities);
            target.TurnLoopActive = world.TurnLoopActive; // The enclosing workspace component owns this flag.
            using var restored = new HotseatHandoff(target, () => { ++targetReads; return new(60, 62); }).Restore(saved);
            Equal(saved, restored.Capture()); Equal(0, targetReads); Equal(original.Pending, restored.Pending);
            for (int i = steps; i < replies.Length; ++i) { Equal(original.Resume(replies[i]), restored.Resume(replies[i])); }
            Equal(original.Result, restored.Result); Equal(true, original.Completed);
            Sequence(NativeWorldRecordCodec.Encode(world), NativeWorldRecordCodec.Encode(target));
            Equal(1, sourceReads); Equal(steps > 2 ? 0 : 1, targetReads);
            Throws<ArgumentException>(() => HotseatHandoff.ValidateState(saved with { Civilization = 8 }));
        }
        var invalid = HandoffWorld(); invalid.Globals.Multiplayer = GameMode.SinglePlayer;
        using var failed = new HotseatHandoff(invalid, () => throw new Exception("unused cursor")).Begin(2);
        Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture);
        Equal((sbyte)1, invalid.Globals.PlayerCiv);
        var interrupted = HandoffWorld();
        using var broken = new HotseatHandoff(interrupted, () => throw new IOException("cursor unavailable")).Begin(2);
        broken.Resume(); Throws<IOException>(() => broken.Resume(new(true)));
        Equal((sbyte)2, interrupted.Globals.PlayerCiv); Equal(1, interrupted.Multiplayer.LocalHuman);
        Equal(new MapPoint(10, 12), interrupted.Multiplayer.Saved.Centers[1]);
        Equal(false, broken.CanCapture); Throws<InvalidOperationException>(() => broken.Capture());
    }
}
