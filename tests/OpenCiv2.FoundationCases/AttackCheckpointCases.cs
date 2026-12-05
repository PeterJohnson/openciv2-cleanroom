using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V04 §4: captured warning text, followed by live senate/allowance rules in a native-cloned world.
    private static void AttackCheckpointWarning()
    {
        foreach (int kind in Enumerable.Range(0, 4))
            foreach (int answer in new[] { -1, 0, 1, 2 })
            {
                var f = new AttackFixture(); f.World.Civilizations[1].Treaties[2] = new()
                { Contact = true, Peace = kind == 0, Ceasefire = kind is 1 or 2, Tribute = kind == 1 };
                using var op = f.Begin(new() { Contact = true }); var warning = op.Resume(); var saved = op.Capture();
                f.World.Civilizations[1].Treaties[2].War = true; f.World.Globals.CivsAlive = default;
                f.World.Civilizations[1].Government = kind == 0 ? Government.Democracy : Government.Republic;
                f.World.Names[2] = new() { Tribe = "Later name", Adjective = "Later" }; CustomCivilizationNames(f.World, f.Data.Process.Rules, 2);
                var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); var clone = NativeWorldCodec.Decode(bytes);
                var notices = new List<AttackNotice>(); var service = new AttackConfirmation(clone.World, clone.Process.Rules, notices.Add);
                using var restored = service.Restore(saved); Equal(saved, restored.Capture()); Equal(warning, restored.Resume());
                Sequence(bytes, NativeWorldCodec.Encode(clone.World, clone.Process)); Equal(0, notices.Count);
                op.Resume(answer); restored.Resume(answer); Equal(op.Capture(), restored.Capture());
                Equal(answer != 1 || kind == 0, restored.Blocked); Sequence(f.Notices, notices);
                Sequence(NativeWorldCodec.Encode(f.World, f.Data.Process), NativeWorldCodec.Encode(clone.World, clone.Process));
                using var terminal = service.Restore(restored.Capture()); Equal(null, terminal.Resume(1)); Equal(restored.Capture(), terminal.Capture());
            }
    }
    private static void AttackCheckpointAdmission()
    {
        foreach (bool alliance in new[] { false, true })
        {
            var f = new AttackFixture(); f.World.Civilizations[1].Treaties[2].Alliance = alliance;
            using var op = f.Begin(); var saved = op.Capture(); var image = NativeWorldCodec.Decode(NativeWorldCodec.Encode(f.World, f.Data.Process));
            var notices = new List<AttackNotice>(); var service = new AttackConfirmation(image.World, image.Process.Rules, notices.Add);
            using var restored = service.Restore(saved); Equal(saved, restored.Capture()); Equal(op.Resume(), restored.Resume());
            Equal(op.Capture(), restored.Capture()); Sequence(f.Notices, notices);
            foreach (var invalid in new[] { saved with { Actor = 8 }, saved with { Victim = -1 }, saved with { Blocked = false }, saved with { Completed = true },
                saved with { Started = true }, restored.Capture() with { Pending = new((AttackWarningKind)99, new(1, "", ""), new(2, "", "")) } })
            { Throws<ArgumentException>(() => service.Restore(invalid)); }
        }
        var held = new AttackFixture(); using var pending = held.Begin(); pending.Resume(); var state = pending.Capture();
        Throws<ArgumentException>(() => held.Confirmation.Restore(state with { Pending = state.Pending! with { Actor = new(2, "", "") } }));
        Throws<ArgumentNullException>(() => AttackConfirmation.ValidateState(null!)); pending.Dispose(); Equal(false, pending.CanCapture);
        Throws<InvalidOperationException>(() => pending.Capture());
        var broken = new AttackFixture() { FailNotice = true }; broken.World.Civilizations[1].Treaties[2].Alliance = true;
        using var failed = broken.Begin(); Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guarded = new AttackFixture(); guarded.World.Civilizations[1].Treaties[2].Alliance = true; AttackConfirmation.Operation? current = null;
        var guard = new AttackConfirmation(guarded.World, guarded.Data.Process.Rules, _ =>
        { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); });
        using (current = guard.Begin(1, 2, ProtectedAttack)) { current.Resume(); Equal(true, current.CanCapture); }
    }
}
