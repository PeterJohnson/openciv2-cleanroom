using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // U05 Landfall selection: selection and the zeroed bound survive a cold world before the reply.
    private static void LandfallCheckpointSelection()
    {
        foreach (int answer in new[] { 0, 1, -1, 9 })
        {
            var f = new TransportFixture(1, 0, 0); using var op = f.Transport.BeginLandfall(new(0), f.Movement);
            var choice = op.Resume(); var saved = op.Capture(); Equal((UnitSlot?)new UnitSlot(1), saved.Passenger); Equal(0, saved.Movement.UnitBound);
            // This passenger would no longer qualify in a new scan. Its accepted slot still owns the reply.
            f.Data.Unit(1).Type = new(2); f.Data.Unit(1).MovesUsed = 255; f.Data.Unit(1).Orders = UnitOrder.Sleeping; f.Data.Unit(1).Carrier = new(2);
            f.World.Multiplayer.Saved.AutoplayActive = true;
            var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); var image = NativeWorldCodec.Decode(bytes);
            var data = new RevelationFixture(image.Process, image.World, initialize: false); var movement = MovementContinuation.Restore(saved.Movement);
            var service = new TransportMovement(data.World, data.Rules, data.Stacks, new(data.World, data.Rules, data.Stacks), f);
            using var restored = service.RestoreLandfall(saved, movement); Equal(saved, restored.Capture()); Equal(choice, restored.Resume());
            Sequence(bytes, NativeWorldCodec.Encode(data.World, data.Process)); Equal(0, f.Effects.Count);
            op.Resume(answer); restored.Resume(answer); Equal(op.Capture(), restored.Capture()); Equal(answer != 0, restored.Restart);
            Equal(answer, movement.Answer); Equal(new UnitSlot((ushort)(answer == 0 ? 0 : 1)), movement.Unit); Equal(0, movement.UnitBound);
            Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(data.World, data.Process));
            using var terminal = service.RestoreLandfall(restored.Capture(), movement); Equal(null, terminal.Resume(1)); Equal(restored.Capture(), terminal.Capture());
        }
    }
    private static void LandfallCheckpointAdmission()
    {
        foreach (int variant in Enumerable.Range(0, 3))
        {
            var f = new TransportFixture(1, 0); if (variant == 0) f.Movement.LocalHuman = false;
            if (variant == 1) f.World.Multiplayer.Saved.AutoplayActive = true;
            using var op = f.Transport.BeginLandfall(new(0), f.Movement); var initial = op.Capture();
            using var restored = f.Transport.RestoreLandfall(initial, f.Movement); Equal(initial, restored.Capture()); restored.Resume();
            var saved = restored.Capture();
            foreach (var invalid in new[] { initial with { Ship = new(ushort.MaxValue) }, initial with { Completed = true }, initial with { Restart = true },
                initial with { Passenger = new(1) }, initial with { Started = true }, saved with { Passenger = new(ushort.MaxValue) } })
            { Throws<ArgumentException>(() => f.Transport.RestoreLandfall(invalid, f.Movement)); }
        }
        var held = new TransportFixture(1, 0); using var pending = held.Transport.BeginLandfall(new(0), held.Movement); pending.Resume(); var state = pending.Capture();
        foreach (var invalid in new[] { state with { Passenger = null }, state with { Pending = null }, state with { Pending = state.Pending! with { Ship = new(new(1), new(1)) } } })
        { Throws<ArgumentException>(() => held.Transport.RestoreLandfall(invalid, held.Movement)); }
        var wrong = MovementContinuation.Restore(state.Movement); wrong.UnitBound = 10;
        Throws<ArgumentException>(() => held.Transport.RestoreLandfall(state, wrong)); Throws<ArgumentNullException>(() => TransportMovement.ValidateLandfallState(null!));
        pending.Dispose(); Equal(false, pending.CanCapture); Throws<InvalidOperationException>(() => pending.Capture());
        var broken = new TransportFixture(1, 0) { FailDenial = true }; broken.Data.Unit(1).MovesUsed = 6;
        using var failed = broken.Transport.BeginLandfall(new(0), broken.Movement); Throws<InvalidOperationException>(() => failed.Resume());
        Equal(0, broken.Movement.UnitBound); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guarded = new TransportFixture(1, 0); guarded.Data.Unit(1).MovesUsed = 6; TransportMovement.LandfallOperation? current = null;
        guarded.OnDenial = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guarded.Transport.BeginLandfall(new(0), guarded.Movement)) { current.Resume(); Equal(true, current.CanCapture); }
    }
}
