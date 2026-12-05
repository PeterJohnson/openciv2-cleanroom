using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // C09 population loss and F05 retention: exact signed size and conditional draw survive restoration.
    private static void CapturePopulationCheckpointEntry()
    {
        foreach (int roll in new[] { 0, 1 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new CaptureLossFixture([PopulationChoice(roll)]); var op = f.Begin();
                if (restore)
                {
                    var entry = op.Capture(); Equal(CapturePopulationPhase.Initial, entry.Phase); op.Dispose();
                    op = f.Population.Restore(entry); Equal(entry, op.Capture());
                }
                using (op)
                {
                    op.Resume(1); Equal(true, op.Completed);
                    Equal(roll == 0 ? new CitySlot(0) : (CitySlot?)null, op.RemainingCity);
                    var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Lifecycle.Random.Capture();
                    using var terminal = f.Population.Restore(op.Capture()); Equal(null, terminal.Resume(1));
                    Equal(op.Capture(), terminal.Capture()); Equal(random, f.Lifecycle.Random.Capture());
                    Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process));
                    if (expected is null) expected = bytes; else Sequence(expected, bytes);
                    f.Lifecycle.Random.RequireChoicesConsumed();
                }
            }
        }
    }
    private static void CapturePopulationCheckpointDeletion()
    {
        var f = CaptureNestedLoss(); using var op = f.Begin(1); var pending = op.Resume(); var saved = op.Capture();
        Equal(CapturePopulationPhase.Deletion, saved.Phase); Equal(new CitySlot(0), saved.RemainingCity);
        Equal((sbyte)0, f.World.Entities.Cities.Storage[0].Size); Equal(true, f.World.CityDeletionActive);
        f.Lifecycle.Order.Clear(); var clone = CloneElimination(f.Lifecycle);
        clone.Recreate = c => Creation(clone.Data, c, clone.Random);
        var incidents = new IncidentFixture(clone.Random, clone.Data, initialize: false); int removed = 0;
        var removal = new CityRemoval(clone.World, clone.Data.Rules, clone.Data.Stacks, clone.Loss, _ => ++removed);
        var service = new CapturePopulationLoss(clone.World, clone.Random, removal, clone.Elimination, incidents.Incidents);
        using var restored = service.Restore(saved);
        Equal(saved, restored.Capture()); Equal(pending, restored.Pending); Equal(pending, restored.Resume());
        EqualEliminationWorld(f.Lifecycle, clone); Equal(0, removed); Equal(0, clone.Destructions.Count);
        Equal(null, op.Resume(0)); Equal(null, restored.Resume(0)); Equal(true, restored.Completed);
        Equal(null, restored.RemainingCity); Equal(1, removed); Equal(1, f.Removed.Count);
        Equal(false, clone.World.CityDeletionActive); Equal((byte)0, clone.World.Entities.Cities.Storage[1].RouteCount);
        Equal((short)-2, clone.World.Globals.WonderCity[0]); EqualEliminationWorld(f.Lifecycle, clone);
        using var terminal = service.Restore(restored.Capture()); terminal.Resume(); Equal(1, removed);
        EqualEliminationWorld(f.Lifecycle, clone); f.Lifecycle.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        var root = (EliminationCityFrame)saved.Deletion!.Frames[0];
        foreach (var changed in new[] { root with { Call = "other" }, root with { City = root.City with { Slot = 1 } } })
        {
            var frames = saved.Deletion.Frames.ToArray(); frames[0] = changed;
            Throws<ArgumentException>(() => service.Restore(saved with { Deletion = saved.Deletion with { Frames = new(frames) } }));
        }
    }
    private static void CapturePopulationCheckpointAdmission()
    {
        var f = new CaptureLossFixture(); using var op = f.Begin(); var saved = op.Capture();
        foreach (var invalid in new[] { saved with { City = new(ushort.MaxValue) }, saved with { NewOwner = 8 }, saved with { OldOwner = -1 },
            saved with { Call = "" }, saved with { Phase = (CapturePopulationPhase)99 }, saved with { Phase = CapturePopulationPhase.Deletion },
            saved with { RemainingCity = null }, saved with { RemainingCity = new(1) } })
        { Throws<ArgumentException>(() => f.Population.Restore(invalid)); }
        Throws<ArgumentNullException>(() => f.Population.Restore(null!));
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        var broken = new CaptureLossFixture { FailRemoved = true }; using var fault = broken.Begin(1);
        Throws<InvalidOperationException>(() => fault.Resume()); Equal(false, fault.CanCapture);
        Throws<InvalidOperationException>(() => fault.Capture());

        var reentrant = new CaptureLossFixture(); CapturePopulationLoss.Operation? current = null;
        var removal = new CityRemoval(reentrant.World, reentrant.Data.Rules, reentrant.Data.Stacks, reentrant.Lifecycle.Loss, _ =>
        {
            Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture());
            Throws<InvalidOperationException>(() => current.Resume());
        });
        var service = new CapturePopulationLoss(reentrant.World, reentrant.Lifecycle.Random, removal, reentrant.Lifecycle.Elimination, reentrant.Incidents.Incidents);
        using (current = service.Begin(new(0), 1, 2, new(10, 10), "population"))
        { current.Resume(); Equal(true, current.Completed); Equal(true, current.CanCapture); }
    }
}
