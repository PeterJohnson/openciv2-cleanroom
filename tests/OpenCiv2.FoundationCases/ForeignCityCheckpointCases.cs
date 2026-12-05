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
    private static ForeignCityMovement.Operation ReplaceForeignCity(ForeignCityFixture f, ForeignCityMovement.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.F.E.F.Life.Random.Capture();
        int notices = f.F.E.F.Notices.Count, redraws = f.Redraws.Count, warnings = f.AttackNotices.Count; op.Dispose();
        var restored = f.City.Restore(saved, f.F.Movement, child =>
        { using var factory = Creation(f.Data, child.Civilization, f.F.E.F.Life.Random); return factory.Restore(child); });
        Equal(saved, restored.Capture()); Equal(pending, restored.Pending); Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process));
        Equal(random, f.F.E.F.Life.Random.Capture()); Equal(notices, f.F.E.F.Notices.Count); Equal(redraws, f.Redraws.Count); Equal(warnings, f.AttackNotices.Count);
        return restored;
    }
    private static void ForeignCityCheckpointAttack()
    {
        foreach (int answer in new[] { 0, 1, 2 })
        {
            var f = new ForeignCityFixture(); f.World.Civilizations[1].Treaties[2].Peace = true;
            var op = f.Begin(); var question = op.Resume(); Equal(true, question is ForeignCityDecision.Attack); Equal(ForeignCityPhase.Attack, op.Capture().Phase);
            f.World.Entities.Cities.Storage[0].Owner = new(3); f.World.Civilizations[1].Treaties[2] = new() { War = true };
            op = ReplaceForeignCity(f, op);
            using (op)
            { Equal(question, op.Resume()); op.Resume(answer); f.Complete(op); Equal(answer == 1, op.Result!.Proceed); Equal(2, op.Capture().Victim); }
        }
    }
    private static void ForeignCityCheckpointNuclearAndLoss()
    {
        foreach (bool intercept in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new ForeignCityFixture() { FailRedraw = true }; f.LastSettler();
                BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.SdiDefense, intercept);
                var op = f.Begin(); Equal(true, op.Resume() is ForeignCityDecision.Lifecycle);
                Equal(intercept ? ForeignCityPhase.Intercept : ForeignCityPhase.Nuclear, op.Capture().Phase);
                Equal((sbyte)5, f.World.Entities.Cities.Storage[0].Size); Equal(0, f.Redraws.Count);
                // The aggression reset belongs to the victim captured at admission, despite a later owner change.
                f.World.Entities.Cities.Storage[0].Owner = new(3); f.World.Civilizations[1].AggressionCounter[3] = 27;
                if (restore) op = ReplaceForeignCity(f, op);
                using (op)
                {
                    op.Resume(0); f.Complete(op); Equal(new ForeignCityResult(false, 0), op.Result);
                    Equal(intercept ? (byte)13 : (byte)0, f.World.Civilizations[1].AggressionCounter[2]); Equal((byte)27, f.World.Civilizations[1].AggressionCounter[3]);
                    Equal(new UnitSlot(0), f.F.Movement.Unit); Equal(intercept ? 1 : 0, f.Redraws.Count); Equal(intercept ? 1 : 0, op.PresentationFailures.Count);
                    var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); if (expected is null) expected = bytes; else Sequence(expected, bytes);
                    using var terminal = f.City.Restore(op.Capture(), f.F.Movement); terminal.Resume(1); Equal(op.Capture(), terminal.Capture());
                    Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process));
                }
            }
        }
    }
    private static void ForeignCityCheckpointAdmission()
    {
        foreach (int variant in Enumerable.Range(0, 4))
        {
            var entry = new ForeignCityFixture();
            if (variant is 1 or 2) entry.F.Step = entry.F.Step with { Domain = RuleDomain.Sea };
            if (variant == 2) { entry.Data.Rules.Units[0] = entry.Data.Rules.Units[0] with { Attack = 99 }; entry.F.Movement.Options = new(true, false); }
            if (variant == 3) entry.World.Civilizations[1].Treaties[2].Alliance = true;
            using var active = ReplaceForeignCity(entry, entry.Begin()); entry.Complete(active);
            Equal(new ForeignCityResult(variant == 0, variant == 2 ? 1 : 0), active.Result);
            var bytes = NativeWorldCodec.Encode(entry.World, entry.Data.Process);
            using var terminal = entry.City.Restore(active.Capture(), entry.F.Movement); terminal.Resume(1);
            Equal(active.Capture(), terminal.Capture()); Sequence(bytes, NativeWorldCodec.Encode(entry.World, entry.Data.Process));
        }
        var f = new ForeignCityFixture(); f.World.Civilizations[1].Treaties[2].Peace = true;
        var op = f.Begin(); var initial = op.Capture(); op = ReplaceForeignCity(f, op); op.Resume(); var saved = op.Capture();
        foreach (var invalid in new[] { initial with { Original = new(ushort.MaxValue) }, initial with { Victim = 2 }, initial with { Step = initial.Step with { City = null } },
            initial with { Call = "" }, saved with { Attack = null }, saved with { Victim = 3 }, saved with { Attack = saved.Attack! with { ProtectedFlags = default } },
            saved with { Phase = ForeignCityPhase.Completed }, saved with { Result = new(true, 1) } })
        { Throws<ArgumentException>(() => f.City.Restore(invalid, f.F.Movement)); }
        var wrong = MovementContinuation.Restore(saved.Movement); wrong.UnitBound++;
        Throws<ArgumentException>(() => f.City.Restore(saved, wrong)); Throws<ArgumentNullException>(() => ForeignCityMovement.ValidateState(null!));
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        var child = new ForeignCityFixture(); child.LastSettler(); using var pending = child.Begin(); pending.Resume(); var loss = pending.Capture();
        Throws<ArgumentException>(() => child.City.Restore(loss with { Loss = null }, child.F.Movement));
        Throws<ArgumentException>(() => child.City.Restore(loss with { Call = "other" }, child.F.Movement));
        var broken = new ForeignCityFixture() { FailNotice = true }; broken.F.Step = broken.F.Step with { Domain = RuleDomain.Sea };
        using var failed = broken.Begin(); Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guarded = new ForeignCityFixture(); guarded.F.Step = guarded.F.Step with { Domain = RuleDomain.Sea }; ForeignCityMovement.Operation? current = null;
        guarded.OnDenial = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guarded.Begin()) { guarded.Complete(current); Equal(true, current.CanCapture); }
    }
}
