using OpenCiv2.Base.Randomness;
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
    private static ContinuationFixture CloneContinuation(ContinuationFixture f) => new(CloneDrop(f.Drop), CombatWorkspace.Restore(f.State.Capture()), f.Prepared)
    { FailRedraw = f.FailRedraw, FailNuclearNotice = f.FailNuclearNotice };
    private static void EqualContinuationWorld(ContinuationFixture f, ContinuationFixture clone)
    { EqualDropWorld(f.Drop, clone.Drop); Equal(f.State.Capture(), clone.State.Capture()); }
    // U06 survivor/nuclear branches: native-cloned entry and terminal restoration must be inert.
    private static void ContinuationCheckpointEntry()
    {
        foreach (int variant in Enumerable.Range(0, 7))
        {
            var f = new ContinuationFixture();
            if (variant < 3) { f.Data.AddUnit(2, 3, 0, new(18, 10)); f.World.Globals.MovingUnit = new(2); f.Air((byte)variant, slot: 2); }
            if (variant is 3 or 4) { f.ClearDefender(); f.World.Globals.HumanPlayers = CivilizationSet.Only(2); f.Air(2, (byte)(variant - 2)); }
            if (variant >= 5) { f.Missile(); f.Ocean(); f.FailRedraw = true; f.FailNuclearNotice = true; }
            if (variant == 5) BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.SdiDefense, true);
            using var op = variant >= 5 ? f.Continuation.Nuclear(f.Prepared, "finish") : f.Continuation.Survive(f.Prepared, "finish");
            var saved = op.Capture(); var clone = CloneContinuation(f); using var restored = clone.Continuation.Restore(saved);
            Equal(saved, restored.Capture()); EqualContinuationWorld(f, clone); Equal(0, clone.Calls.Count + clone.Notices.Count);
            Equal(op.Resume(new(99)), restored.Resume(new(99))); Equal(true, restored.Completed);
            Equal(op.Capture(), restored.Capture()); EqualContinuationWorld(f, clone); Sequence(f.Calls, clone.Calls); Sequence(f.Notices, clone.Notices);
            if (variant < 3) { Equal(1, restored.Result); Equal(variant == 1 ? (byte)2 : (byte)9, clone.Data.Unit(2).MovesUsed); }
            var done = restored.Capture(); clone.World.Civilizations[1].AggressionCounter[2] = 77; clone.World.Globals.MovingUnit = null;
            var before = NativeWorldCodec.Encode(clone.World, clone.Data.Process); int effects = clone.Calls.Count + clone.Notices.Count;
            using var terminal = clone.Continuation.Restore(done); Equal(null, terminal.Resume(new(0))); Equal(done, terminal.Capture());
            Sequence(before, NativeWorldCodec.Encode(clone.World, clone.Data.Process)); Equal(effects, clone.Calls.Count + clone.Notices.Count);
            f.Life.Random.RequireChoicesConsumed(); clone.Life.Random.RequireChoicesConsumed();
        }
    }
    private static void ContinuationCheckpointDeletionAndNuclear()
    {
        foreach (bool nuclear in new[] { false, true })
            foreach (bool aiCity in new[] { false, true })
            {
                if (nuclear && aiCity) continue;
                var f = NestedCombatContinuation(); f.Ocean();
                if (aiCity)
                {
                    f.ClearDefender(); f.World.Globals.HumanPlayers = CivilizationSet.Only(3); f.World.Multiplayer.LocalHuman = 3;
                    f.Data.AddUnit(3, 3, 20, new(18, 10)); f.World.Globals.MovingUnit = new(3);
                    f.Data.AddUnit(2, 4, 4, new(24, 10)); f.Data.Unit(2).Flags.SpyMission = true; f.Data.Unit(2).Counter = 3;
                    f.World.Civilizations[3].Treaties[4].Peace = true;
                }
                f.World.Civilizations[1].AggressionCounter[2] = 19;
                using var op = nuclear ? f.Continuation.Nuclear(f.Prepared, "finish") : f.Continuation.Survive(f.Prepared, "finish");
                Equal(true, op.Resume() is CombatContinuationDecision.Lifecycle);
                Equal(false, f.Data.Unit(aiCity ? 3 : 0).Token.Occupied); Equal((sbyte)5, f.World.Entities.Cities.Storage[0].Size);
                // Survivor operands are captured; nuclear's response eligibility is deliberately read after the blast.
                f.World.Globals.MovingUnit = null; f.State.City = null;
                if (aiCity) f.World.Globals.HumanPlayers = CivilizationSet.Only(3);
                var saved = op.Capture(); var clone = CloneContinuation(f); using var restored = clone.Continuation.Restore(saved);
                Equal(nuclear ? CombatContinuationPhase.Nuclear : CombatContinuationPhase.Deletion, saved.Phase);
                Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualContinuationWorld(f, clone);
                f.Calls.Clear(); f.Notices.Clear(); f.Life.Order.Clear();
                Equal(op.Resume(new(0)), restored.Resume(new(0))); f.Complete(op); clone.Complete(restored);
                Equal(op.Capture(), restored.Capture()); EqualContinuationWorld(f, clone); Sequence(f.Calls, clone.Calls); Sequence(f.Life.Order, clone.Life.Order);
                Equal(nuclear ? (byte)0 : (byte)19, clone.World.Civilizations[1].AggressionCounter[2]);
                Equal(nuclear ? (sbyte)3 : (sbyte)5, clone.World.Entities.Cities.Storage[0].Size);
                Equal(!nuclear && aiCity, clone.Calls.Any(call => call.StartsWith("neighbors:")));
                Equal(9, clone.State.KillCount);
            }
    }
    private static void ContinuationCheckpointResponse()
    {
        var choices = Enumerable.Range(0, 8).Select(i => Choice.Create(new("U05.paradrop-approach", "finish/response/paradrop", i),
            new SamplingLaw.PrimaryModulo(6), ChoiceCode.Primary(0))).ToList();
        choices.Add(Choice.Create(new("C09.capture.building-parity", "finish/response/paradrop/capture"), new SamplingLaw.PrimaryModulo(2), ChoiceCode.Primary(0)));
        var f = new ContinuationFixture(choices, retainGrants: true); f.ClearDefender(); f.World.Globals.HumanPlayers = CivilizationSet.Only(2); f.World.Multiplayer.LocalHuman = 2;
        f.Air(2); f.Data.Unit(0).Flags.Garrison = true; f.Data.Rules.Units[20] = f.Data.Rules.Units[20] with { Abilities = new() { Paradrop = true } };
        f.Data.AddCity(2, 1, f.Prepared.Origin); f.World.Civilizations[1].CityCount = 1;
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Palace, true);
        f.World.Entities.Cities.Storage[0].Size = 10; f.World.Entities.Cities.Storage[1].Size = 9;
        f.World.Civilizations[2].Gold = 1500; f.World.Civilizations[2].TotalCitySize = 19;
        using var op = f.Continuation.Survive(f.Prepared, "finish");
        Equal(true, op.Resume() is CombatContinuationDecision.Response { Decision: ParadropDecision.Capture { Decision: CityCaptureDecision.Palace } });
        Equal((byte)1, f.Data.Unit(0).Counter); Equal((byte)9, f.Data.Unit(0).MovesUsed);
        f.World.Globals.MovingUnit = null; f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); f.State.City = null;
        var saved = op.Capture(); var clone = CloneContinuation(f); using var restored = clone.Continuation.Restore(saved);
        Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualContinuationWorld(f, clone); ClearDropEffects(f.Drop);
        foreach (var bad in new[] { saved with { Response = null }, saved with { AiCity = false }, saved with { Call = "changed" },
            saved with { Response = saved.Response! with { Target = new(2, 2) } } })
        { Throws<ArgumentException>(() => clone.Continuation.Restore(bad)); }
        Equal(op.Resume(new(0)), restored.Resume(new(0)));
        Equal(true, restored.Pending is CombatContinuationDecision.Response { Decision: ParadropDecision.Capture { Decision: CityCaptureDecision.Window } });
        foreach (var data in new[] { f.Data, clone.Data })
        { data.AddUnit(3, 1, 4, f.Prepared.Target); data.Unit(3).Flags.Garrison = true; data.World.Globals.MovingUnit = new(3); }
        var held = restored.Capture(); using var resumed = clone.Continuation.Restore(held); restored.Dispose();
        Equal(op.Resume(new(0)), resumed.Resume(new(0))); Equal(true, resumed.Completed); Equal(0, resumed.Result);
        Equal(new UnitSlot(0), resumed.Capture().Actor); Equal((byte)1, clone.Data.Unit(0).Counter); Equal(false, clone.Data.Unit(3).Flags.Garrison);
        Equal(op.Capture(), resumed.Capture()); EqualContinuationWorld(f, clone); EqualDropEffects(f.Drop, clone.Drop);
        f.Life.Random.RequireChoicesConsumed(); clone.Life.Random.RequireChoicesConsumed();
    }
    private static void ContinuationCheckpointRecreation()
    {
        foreach (bool nuclear in new[] { false, true })
        {
            var research = new RestartGrantFixture(later: true, placement: true);
            var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
            life.Data.AddUnit(0, 2, 0, new(0, 0)); life.World.Civilizations[2].UnitsActive[0] = 1; life.World.Globals.MovingUnit = new(0);
            life.Data.Rules.Units[0] = life.Data.Rules.Units[0] with { Abilities = new() { DestroyedAfterAttack = true } };
            var prepared = new ContinuationFixture().Prepared with { AttackerOwner = 2, DefenderOwner = 3, Origin = new(0, 0), Target = new(-2, 0) };
            var f = new ContinuationFixture(new ParadropFixture(new CityCaptureFixture(new TheftFixture(new CityDamageFixture(life)))), new(), prepared);
            using var op = nuclear ? f.Continuation.Nuclear(prepared, "finish") : f.Continuation.Survive(prepared, "finish");
            Equal(true, op.Resume() is CombatContinuationDecision.Lifecycle { Decision: ResearchGrantDecision.Government });
            var saved = op.Capture(); Equal(1, life.Restarts);
            if (nuclear)
            {
                foreach (var bad in new[] { saved with { Nuclear = null }, saved with { Actor = new(0) },
                    saved with { Nuclear = saved.Nuclear! with { CheckSdi = false } }, saved with { Call = "changed" } })
                { Throws<ArgumentException>(() => f.Continuation.Restore(bad)); }
            }
            var grants = RestoreGrantFixture(research.Research);
            var copyLife = new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false);
            var clone = new ContinuationFixture(new ParadropFixture(new CityCaptureFixture(new TheftFixture(new CityDamageFixture(copyLife)))),
                CombatWorkspace.Restore(f.State.Capture()), prepared);
            Throws<ArgumentException>(() => clone.Continuation.Restore(saved));
            // A previously reported cosmetic failure belongs to the child even after restoration.
            var diagnostic = saved with
            {
                Deletion = saved.Deletion is { } deletion ? deletion with { PresentationFailures = new(["Retained child presentation failure"]) } : null,
                Nuclear = saved.Nuclear is { } blast ? blast with { PresentationFailures = new(["Retained child presentation failure"]) } : null
            };
            using var restored = clone.Continuation.Restore(diagnostic, child =>
            { using var factory = Creation(clone.Data, child.Civilization, clone.Life.Random, grants: grants.Grants); return factory.Restore(child); });
            Equal(diagnostic, restored.Capture()); Equal(op.Pending, restored.Pending); EqualContinuationWorld(f, clone); Equal(0, clone.Life.Restarts);
            Equal(op.Resume(new(1)), restored.Resume(new(1))); f.Complete(op); clone.Complete(restored);
            Equal(0, restored.Result); EqualContinuationWorld(f, clone); Equal(0, clone.Life.Restarts); Equal(1, clone.Life.MapRefreshes);
            Equal(1, restored.PresentationFailures.Count); Equal("Retained child presentation failure", restored.PresentationFailures[0].Message);
            Equal(op.Capture() with { PresentationFailures = new(["Retained child presentation failure"]) }, restored.Capture());
        }
    }
    private static void ContinuationCheckpointAdmission()
    {
        var f = NestedCombatContinuation(); using var op = f.Continuation.Survive(f.Prepared, "finish"); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { initial with { Call = "" }, initial with { Result = 0 }, initial with { Actor = new(0) },
            initial with { AiCity = true }, initial with { PresentationFailures = new(["unexpected"]) }, saved with { Actor = null },
            saved with { Actor = new(1) }, saved with { Deletion = null }, saved with { Call = "wrong" }, saved with { NuclearDelivery = true },
            saved with { Result = 2 }, saved with { Phase = CombatContinuationPhase.Response }, saved with { PresentationFailures = new([null!]) } })
        { Throws<ArgumentException>(() => f.Continuation.Restore(bad)); }
        f.State.KillCount++; Throws<ArgumentException>(() => f.Continuation.Restore(saved)); f.State.KillCount--;
        Throws<ArgumentNullException>(() => f.Continuation.Restore(null!)); op.Dispose(); Equal(false, op.CanCapture);
        Throws<InvalidOperationException>(() => op.Capture()); Throws<ObjectDisposedException>(() => op.Resume(new(0)));
        var absent = new ContinuationFixture(); absent.World.Globals.MovingUnit = null; using var failed = absent.Continuation.Survive(absent.Prepared, "finish");
        Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guard = new ContinuationFixture(); guard.Missile(); guard.Ocean(); CombatContinuation.Operation? active = null;
        guard.Observe = () => { Equal(false, active!.CanCapture); Throws<InvalidOperationException>(() => active.Capture()); Throws<InvalidOperationException>(() => active.Resume()); };
        using (active = guard.Continuation.Nuclear(guard.Prepared, "finish")) { guard.Complete(active); Equal(0, active.PresentationFailures.Count); Equal(true, active.CanCapture); }
    }
}
