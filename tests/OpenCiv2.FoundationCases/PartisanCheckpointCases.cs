using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class PartisanCheckpointEffects(CaptureContinuationFixture target, Action sound) : ICapturePartisansEffects
    {
        public void InfantrySound() { sound(); target.InfantrySound(); }
        public void Redraw(MapPoint point) => target.Redraw(point);
        public void Notice(CapturePartisansNotice notice) => target.Notice(notice);
    }
    private static CapturePartisans.Operation ReplacePartisans(RetainedPartisanFixture f, CapturePartisans.Operation operation)
    {
        var saved = operation.Capture(); var before = NativeWorldCodec.Encode(f.World, f.Data.Process);
        var random = f.F.Loss.Lifecycle.Random.Capture(); operation.Dispose();
        var restored = f.Service.Restore(saved); Equal(saved, restored.Capture());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.F.Loss.Lifecycle.Random.Capture());
        return restored;
    }
    // C09 Partisans: an actual S02 contact separates retained parameters from later live placement queries.
    private static void PartisansCheckpointContact()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new RetainedPartisanFixture([PartisanChoice(0, 3, 1), PartisanChoice(1, 3, 0)]);
            f.World.Civilizations[1].Reputation = 6; var op = f.Begin();
            if (restore) op = ReplacePartisans(f, op);
            var pending = op.Resume(); Equal(true, pending is DiplomaticContactDecision.Scenario);
            int first = f.First; var token = f.Data.Unit(first).Token; var saved = op.Capture();
            Equal(CapturePartisansPhase.Creation, saved.Phase); Equal(2, saved.Count); Equal(2, saved.Threshold);
            Equal(0, saved.Attempt); Equal(0, saved.Made); Equal(new MapPoint(11, 9), saved.Best);
            if (restore) op = ReplacePartisans(f, op);
            Equal(pending, op.Pending); Equal(pending, op.Resume()); Equal(token, f.Data.Unit(first).Token);
            Equal(0, f.F.Sounds + f.F.Draws.Count); Equal(0UL, f.F.Loss.Lifecycle.Random.Draws);
            f.World.Civilizations[2].Government = Government.Democracy; f.World.Civilizations[2].Advances = default;
            f.World.Civilizations[1].Reputation = 250; f.World.Map.TileAt(new(8, 10)).Features = MapFeatures.Road | MapFeatures.Fortification;
            using (op)
            {
                Equal(null, op.Resume(new(0))); Equal(2, op.Result);
                Equal(UnitOrder.Fortified, f.Data.Unit(first).Orders); Equal(true, f.Data.Unit(first).Flags.Veteran);
                int second = f.Data.Stacks.FirstAt(new(8, 10)); Equal(true, second >= 0); Equal(false, f.Data.Unit(second).Flags.Veteran);
                Sequence(new[] { new MapPoint(11, 9), new MapPoint(8, 10) }, f.F.Draws); Equal(1, f.F.Sounds);
                Equal(new UnitSlot((ushort)second), f.F.Notices.Single().LastCreation);
                using var terminal = f.Service.Restore(op.Capture()); Equal(null, terminal.Resume(new(0)));
                Equal(op.Capture(), terminal.Capture()); Equal(1, f.F.Notices.Count); Equal(1, f.F.Sounds);
                var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); if (expected is null) expected = bytes; else Sequence(expected, bytes);
                f.Consumed();
            }
        }
    }
    private static void PartisansCheckpointFailureAndLastResult()
    {
        foreach (bool capacity in new[] { false, true })
        {
            var f = new RetainedPartisanFixture();
            if (capacity) f.World.Civilizations[2].MilitaryCount = 1948;
            f.F.FailPartisanRedraw = f.F.FailPartisanSound = true;
            var op = f.Begin(); op.Resume(); op = ReplacePartisans(f, op);
            using (op)
            {
                op.Resume(new(0)); Equal(capacity ? 1 : 2, op.Result); Equal(capacity ? 2 : 3, op.PresentationFailures.Count);
                if (capacity) Equal(null, f.F.Notices.Single().LastCreation);
                var saved = op.Capture(); using var terminal = f.Service.Restore(saved);
                Equal(saved, terminal.Capture()); terminal.Resume(); Equal(capacity ? 2 : 3, terminal.PresentationFailures.Count);
                Equal(1, f.F.Sounds); Equal(1, f.F.Notices.Count); f.Consumed();
            }
        }
        var none = new RetainedPartisanFixture(); none.World.Entities.Cities.Storage[0].Size = -22;
        using var negative = none.Begin(); negative.Resume(); Equal(0, negative.Result);
        Equal(-2, negative.Capture().Count); Equal(0, negative.Capture().Attempt);
        using var copy = none.Service.Restore(negative.Capture()); Equal(negative.Capture(), copy.Capture());
        Equal(null, copy.Resume()); Equal(0, none.F.Sounds); none.Consumed();
    }
    private static void PartisansCheckpointLaterContact()
    {
        var f = new RetainedPartisanFixture([PartisanChoice(0, 3, 1), PartisanChoice(1, 3, 0)]);
        f.World.Events.Collection.At(0).Values.Actions.JustOnce = false;
        f.World.Civilizations[1].Reputation = 6; f.F.FailPartisanRedraw = f.F.FailPartisanSound = true;
        var op = f.Begin(); op.Resume(); var pending = op.Resume(new(0));
        Equal(true, pending is DiplomaticContactDecision.Scenario);
        var saved = op.Capture(); Equal(1, saved.Attempt); Equal(1, saved.Made); Equal(2, saved.PresentationFailures.Count);
        Equal(1, f.F.Loss.Lifecycle.Random.Capture().Trace!.Events.Count); Equal(1, f.F.Sounds); Equal(1, f.F.Draws.Count);
        op = ReplacePartisans(f, op);
        using (op)
        {
            Equal(pending, op.Resume()); Equal(1, f.F.Sounds); Equal(1, f.F.Loss.Lifecycle.Random.Capture().Trace!.Events.Count);
            Equal(null, op.Resume(new(0))); Equal(2, op.Result); Equal(3, op.PresentationFailures.Count);
            Equal(1, f.F.Sounds); Equal(2, f.F.Draws.Count); Equal(2, f.F.Loss.Lifecycle.Random.Capture().Trace!.Events.Count); f.Consumed();
        }
    }
    private static void PartisansCheckpointAdmission()
    {
        var f = new RetainedPartisanFixture(); using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var pending = op.Capture();
        foreach (var invalid in new[] { initial with { NewOwner = 8 }, initial with { OldOwner = -1 }, initial with { Call = "" },
            initial with { OriginalName = null! }, initial with { Phase = (CapturePartisansPhase)99 }, initial with { Count = 1 },
            initial with { Result = 0 }, pending with { Count = 0 }, pending with { Threshold = -1 }, pending with { Made = 1 },
            pending with { Creation = null }, pending with { Best = new(12, 10) }, pending with { Phase = CapturePartisansPhase.Completed },
            pending with { Creation = pending.Creation! with { Owner = new(1) } },
            pending with { Creation = pending.Creation! with { Type = new(0) } },
            pending with { Creation = pending.Creation! with { Call = "other" } } })
        { Throws<ArgumentException>(() => f.Service.Restore(invalid)); }
        Throws<ArgumentNullException>(() => f.Service.Restore(null!)); op.Dispose(); Equal(false, op.CanCapture);
        Throws<InvalidOperationException>(() => op.Capture()); Equal(0, f.F.Sounds);
        var broken = new RetainedPartisanFixture(); broken.F.FailPartisanNotice = true;
        using var fault = broken.Begin(); fault.Resume(); Throws<IOException>(() => fault.Resume(new(0)));
        Equal(false, fault.CanCapture); Throws<InvalidOperationException>(() => fault.Capture());

        var reentry = new RetainedPartisanFixture(); CapturePartisans.Operation? current = null;
        var effects = new PartisanCheckpointEffects(reentry.F, () =>
        {
            Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture());
            Throws<InvalidOperationException>(() => current.Resume());
        });
        var creation = new UnitCreation(reentry.World, reentry.Data.Process, reentry.Data.Stacks,
            new UnitRevelation(reentry.World, reentry.Data.Rules, reentry.Data.Stacks, reentry.Diplomacy.Services.Contact, reentry.Data), reentry.Data);
        var service = new CapturePartisans(reentry.World, reentry.Data.Process.Rules, creation, reentry.F.Loss.Lifecycle.Random, effects);
        using (current = service.Begin(new(0), 1, 2, new(10, 10), 0, "Original name", "partisans"))
        {
            current.Resume(); current.Resume(new(0)); Equal(2, current.Result); Equal(true, current.CanCapture);
            Equal(0, current.PresentationFailures.Count); Equal(1, reentry.F.Sounds); reentry.Consumed();
        }
    }
}
