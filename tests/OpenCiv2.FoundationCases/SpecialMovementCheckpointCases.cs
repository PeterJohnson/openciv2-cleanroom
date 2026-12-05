using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static SpecialMovementFixture CloneSpecial(SpecialMovementFixture original) =>
        new(CloneElimination(original.Life), MovementContinuation.Restore(original.Movement.Capture()));
    private static void EqualSpecial(SpecialMovementFixture expected, SpecialMovementFixture actual)
    {
        EqualEliminationWorld(expected.Life, actual.Life);
        Equal(expected.Movement.Capture(), actual.Movement.Capture());
        Sequence(expected.Effects, actual.Effects); Sequence(expected.Notices, actual.Notices);
    }
    // U05 Aircraft/Coast-bound continuation; core checkpoints over native-cloned world and random state.
    private static void SpecialMovementCheckpointEntryAndCompletion()
    {
        foreach (int variant in Enumerable.Range(0, 5))
        {
            bool coast = variant >= 3;
            var f = new SpecialMovementFixture(coast ? [CoastRoll(3, variant == 3 ? 1 : 0)] : [], coast ? 1 : 2);
            f.Movement.Answer = -9; f.Movement.Options = new(true, false); f.Movement.AttackDone = true;
            f.Data.Unit(0).MovesUsed = 6; f.Data.Rules.Cosmic = f.Data.Rules.Cosmic with { TriremeLossDenominator = 3 };
            f.Data.Rules.Units[2] = f.Data.Rules.Units[2] with { Range = 1 };
            if (variant == 0) f.World.Map.TileAt(CargoPoint).Features |= MapFeatures.CitySite;
            if (variant == 1) f.Data.Unit(0).MovesUsed = 0;
            using var op = coast ? f.Coast() : f.Aircraft(); var saved = op.Capture(); var clone = CloneSpecial(f);
            using var restored = clone.Finish.Restore(saved, clone.Movement);
            Equal(saved, restored.Capture()); EqualSpecial(f, clone);
            f.Complete(op, variant is 2 or 4); clone.Complete(restored, variant is 2 or 4); EqualSpecial(f, clone);
            Equal(op.Capture(), restored.Capture());
            using var terminal = clone.Finish.Restore(restored.Capture(), clone.Movement);
            Equal(null, terminal.Resume(1)); EqualSpecial(f, clone);
        }
    }
    private static SpecialMovementFixture NestedSinking()
    {
        var f = new SpecialMovementFixture([CoastRoll(3, 0)], 1, 0); CreationFixture(f.Data);
        f.Data.Rules.Cosmic = f.Data.Rules.Cosmic with { TriremeLossDenominator = 3 };
        f.Data.Unit(0).MovesUsed = 6; f.Data.Unit(1).Orders = UnitOrder.Sleeping; f.Data.Unit(1).Carrier = new(0);
        f.Data.AddUnit(2, 3, 4, new(24, 10)); f.Data.Unit(2).Flags.SpyMission = true; f.Data.Unit(2).Counter = 1;
        f.World.Civilizations[1].Treaties[3].Peace = true; f.Life.Recreate = c => Creation(f.Data, c, f.Life.Random);
        return f;
    }
    private static void SpecialMovementCheckpointLoss()
    {
        foreach (bool coast in new[] { false, true })
        {
            var f = coast ? NestedSinking() : NestedFlight(); f.FailSound = true;
            using var op = coast ? f.Coast() : f.Aircraft(); var question = op.Resume(); Equal(true, question is EspionagePretext);
            var saved = op.Capture(); Equal(SpecialMovementPhase.Loss, saved.Phase); Equal(1, saved.PresentationFailures.Count);
            CivilizationEliminationFrame unstarted = coast
                ? new EliminationLossFrame(saved.Call + "/loss", new(UnitLossKind.Cargo, saved.LossSlot, true))
                : new EliminationDeletionFrame(saved.Call + "/loss", new(saved.LossSlot, true));
            Throws<ArgumentException>(() => SpecialMovementFinish.ValidateState(saved with { Loss = saved.Loss! with { Frames = new([unstarted]) } }));
            Equal(false, f.Data.Unit(0).Token.Occupied); Equal(false, op.Stopped); Equal(0, f.Notices.Count);
            // The captured type survives a changed dead record. Its display name and viewer remain live at the tail.
            var type = saved.Type!.Value;
            f.Data.Unit(0).Type = new(4); f.Data.Rules.Units[type.Value] = f.Data.Rules.Units[type.Value] with { Identity = new("retained", "Updated type name") };
            f.World.Multiplayer.LocalHuman = 2;
            var clone = CloneSpecial(f); f.Life.Order.Clear(); f.Effects.Clear();
            var bytes = NativeWorldCodec.Encode(clone.World, clone.Data.Process); var random = clone.Life.Random.Capture();
            using var restored = clone.Finish.Restore(saved, clone.Movement, state =>
            { using var factory = Creation(clone.Data, state.Civilization, clone.Life.Random); return factory.Restore(state); });
            Equal(saved, restored.Capture()); Equal(question, restored.Resume()); EqualSpecial(f, clone);
            Sequence(bytes, NativeWorldCodec.Encode(clone.World, clone.Data.Process)); Equal(random, clone.Life.Random.Capture());
            op.Resume(0); restored.Resume(0); f.Complete(op, true); clone.Complete(restored, true);
            EqualSpecial(f, clone); Equal(op.Capture(), restored.Capture());
            Equal(new MovementLossNotice(type, "Updated type name", coast, 2), clone.Notices.Single());
            Sequence(new[] { "draw:10,10", "notice" }, clone.Effects); Equal(1, restored.PresentationFailures.Count);
        }
    }
    private static void SpecialMovementCheckpointAdmission()
    {
        var f = NestedFlight(); using var op = f.Aircraft(); var initial = op.Capture(); op.Resume(); var loss = op.Capture();
        foreach (var invalid in new[] { initial with { Call = "" }, initial with { Owner = 1 }, initial with { LossSlot = 0 },
            initial with { Stopped = true }, initial with { Type = new(2) }, loss with { Loss = null }, loss with { Coast = true },
            loss with { Type = new(byte.MaxValue) }, loss with { Phase = SpecialMovementPhase.Completed }, loss with { LossSlot = 1 },
            loss with { Call = "other" }, loss with { PresentationFailures = new([null!]) } })
        { Throws<ArgumentException>(() => SpecialMovementFinish.ValidateState(invalid)); }
        Throws<ArgumentNullException>(() => SpecialMovementFinish.ValidateState(null!));
        var wrong = MovementContinuation.Restore(loss.Movement); wrong.Answer++;
        Throws<ArgumentException>(() => f.Finish.Restore(loss, wrong)); Equal(0, f.Notices.Count);
        Throws<ArgumentException>(() => MovementContinuation.Restore(loss.Movement with { UnitBound = -1 }));
        Throws<ArgumentException>(() => MovementContinuation.Restore(loss.Movement with { Unit = new(ushort.MaxValue) }));
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        var broken = new SpecialMovementFixture { FailNotice = true }; broken.Data.Unit(0).MovesUsed = 6; broken.Data.Unit(0).Counter = 1;
        using var failed = broken.Aircraft(); Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture);
        Throws<InvalidOperationException>(() => failed.Capture());
        var guarded = NestedFlight(); SpecialMovementFinish.Operation? current = null;
        guarded.OnSound = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guarded.Aircraft()) { current.Resume(); Equal(true, current.CanCapture); Equal(0, current.PresentationFailures.Count); }
    }
    private static void SpecialMovementCheckpointRecreation()
    {
        var research = new RestartGrantFixture(later: true, placement: true);
        var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
        life.Data.Rules.Units[2] = life.Data.Rules.Units[0] with { Domain = RuleDomain.Air, Range = 1, Movement = 2 };
        life.Data.AddUnit(0, 2, 2, new(18, 8)); life.Data.Unit(0).MovesUsed = 6; life.World.Civilizations[2].UnitsActive[2] = 1;
        var f = new SpecialMovementFixture(life, new(new(0), 1, new(16, 8)) { LocalHuman = true });
        using var op = f.Finish.BeginAircraft(f.Movement, new(18, 8), "recreate"); research.Pending(op.Resume());
        var saved = op.Capture(); Equal(1, life.Restarts); Equal(SpecialMovementPhase.Loss, saved.Phase);
        var grants = RestoreGrantFixture(research.Research);
        var clone = new SpecialMovementFixture(new(data: grants.G.Data, random: grants.G.Random, initialize: false), MovementContinuation.Restore(saved.Movement));
        life.Order.Clear(); f.Effects.Clear();
        Throws<ArgumentException>(() => clone.Finish.Restore(saved, clone.Movement));
        using var restored = clone.Finish.Restore(saved, clone.Movement, child =>
        { using var factory = Creation(clone.Data, child.Civilization, clone.Life.Random, grants: grants.Grants); return factory.Restore(child); });
        Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); EqualSpecial(f, clone); Equal(0, clone.Life.Restarts);
        op.Resume(1); restored.Resume(1); f.Complete(op, true); clone.Complete(restored, true); EqualSpecial(f, clone);
        Equal(op.Capture(), restored.Capture()); Equal(0, clone.Life.Restarts); Equal(1, clone.Life.MapRefreshes);
        Equal(1, clone.Notices.Count); Equal(1, grants.G.Acquisitions.Count);
    }
}
