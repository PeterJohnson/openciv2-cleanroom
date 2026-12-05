using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // U04 Long-move handling: accepted timer/reversal is not repeated when the warning is restored.
    private static void LongMoveCheckpointReplies()
    {
        foreach (int answer in new[] { -1, 0, 1, 9 })
        {
            var f = new RevelationFixture(); f.AddUnit(0, 1, 0, new(10, 8)); f.Unit(0).Orders = UnitOrder.GoTo;
            f.Unit(0).Flags.Automated = true; f.Unit(0).AuxiliaryTimer = 32; f.Unit(0).LastDirection = 255;
            using var op = new LongMove(f.World).Begin(new(0), -5, true); var question = op.Resume(); Equal((byte)48, f.Unit(0).AuxiliaryTimer);
            var saved = op.Capture(); f.Unit(0).AuxiliaryTimer = 200; f.Unit(0).Orders = UnitOrder.Sleeping; f.Unit(0).Owner = new(2);
            var image = NativeWorldCodec.Decode(NativeWorldCodec.Encode(f.World, f.Process)); var bytes = NativeWorldCodec.Encode(image.World, image.Process);
            using var restored = new LongMove(image.World).Restore(saved);
            Equal(saved, restored.Capture()); Equal(question, restored.Resume()); Equal(1, restored.Pending!.Actor);
            Sequence(bytes, NativeWorldCodec.Encode(image.World, image.Process));
            op.Resume(answer); restored.Resume(answer);
            Sequence(NativeWorldCodec.Encode(f.World, f.Process), NativeWorldCodec.Encode(image.World, image.Process));
            Equal((byte)0, image.World.Entities.Units.At(new(0)).AuxiliaryTimer);
            Equal(answer == 0 ? UnitOrder.Sleeping : UnitOrder.None, image.World.Entities.Units.At(new(0)).Orders);
            using var terminal = new LongMove(image.World).Restore(restored.Capture()); terminal.Resume(1); Equal(op.Capture(), terminal.Capture());
            Sequence(NativeWorldCodec.Encode(f.World, f.Process), NativeWorldCodec.Encode(image.World, image.Process));
        }
    }
    private static void LongMoveCheckpointAdmission()
    {
        foreach (bool local in new[] { false, true })
        {
            var f = new RevelationFixture(); f.AddUnit(0, 1, 0, new(10, 8)); f.Unit(0).AuxiliaryTimer = 47;
            using var initial = new LongMove(f.World).Begin(new(0), 251, local); var saved = initial.Capture();
            using var restored = new LongMove(f.World).Restore(saved); Equal(saved, restored.Capture()); restored.Resume();
            Equal(local ? (byte)0 : (byte)47, f.Unit(0).AuxiliaryTimer); Equal(true, restored.Completed);
        }
        var data = new RevelationFixture(); data.AddUnit(0, 1, 0, new(10, 8)); data.Unit(0).Orders = UnitOrder.GoTo; data.Unit(0).AuxiliaryTimer = 47;
        using var op = new LongMove(data.World).Begin(new(0), 1, true); op.Resume(); var state = op.Capture();
        foreach (var invalid in new[] { state with { Started = false }, state with { Completed = true }, state with { Pending = null },
            state with { LocalHuman = false }, state with { Unit = new(1) }, state with { Pending = state.Pending! with { Actor = 8 } } })
        { Throws<ArgumentException>(() => new LongMove(data.World).Restore(invalid)); }
        Throws<ArgumentNullException>(() => LongMove.ValidateState(null!));
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        data.World.Globals.Multiplayer = GameMode.Tcp; using var failed = new LongMove(data.World).Begin(new(0), 1, true);
        Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
    }
}
