using OpenCiv2.Base;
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
    private static HutFixture CloneHut(HutFixture f)
    {
        var copy = CloneRecreation(f.Data, f.Random);
        return new(copy.Data, copy.Random, MovementContinuation.Restore(f.Movement.Capture()), f.Retained is not null)
        { FailDraw = f.FailDraw };
    }
    private static void EqualHutWorld(HutFixture first, HutFixture second)
    {
        Sequence(NativeWorldCodec.Encode(first.World, first.Data.Process), NativeWorldCodec.Encode(second.World, second.Data.Process));
        Equal(first.Random.Capture(), second.Random.Capture()); Equal(first.Movement.Capture(), second.Movement.Capture());
    }
    private static HutEntry.Operation ReplaceHut(HutFixture f, HutEntry.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending;
        var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Random.Capture();
        int notices = f.Notices.Count, draws = f.Draws.Count, neighbors = f.NeighborDraws; op.Dispose();
        var result = f.Huts.Restore(saved, f.Movement); Equal(saved, result.Capture()); Equal(pending, result.Pending);
        Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Random.Capture());
        Equal(notices, f.Notices.Count); Equal(draws, f.Draws.Count); Equal(neighbors, f.NeighborDraws); return result;
    }
    // W06: every entry outcome and ignored entry compared over native-cloned world/RNG state.
    private static void HutCheckpointEntryAndCompletion()
    {
        for (int outcome = -2; outcome < 5; ++outcome)
        {
            var choices = outcome < 0 ? [] : HutStart(outcome);
            if (outcome == 1) choices.AddRange([HutDraw("mounted", 3, 0), HutDraw("mercenary-type", 2, 1)]);
            if (outcome == 2) choices.Add(HutDraw("metals-size", 3, 1));
            if (outcome == 4) choices.Add(HutDraw("scroll-start", 100, 2));
            var f = new HutFixture(choices);
            f.Data.Rules.Advances[2] = f.Data.Rules.Advances[2] with { Enabled = true };
            if (outcome == -2) f.Data.Unit(0).Owner = new(0);
            if (outcome == -1) f.Data.Rules.Units[9] = f.Data.Rules.Units[9] with { Domain = RuleDomain.Sea };
            using var op = f.Begin(); var clone = CloneHut(f); using var restored = clone.Huts.Restore(op.Capture(), clone.Movement);
            Equal(op.Capture(), restored.Capture()); EqualHutWorld(f, clone);
            f.Complete(op); clone.Complete(restored); EqualHutWorld(f, clone); Equal(op.Capture(), restored.Capture());
            Sequence(f.Notices, clone.Notices); Sequence(f.Draws, clone.Draws); Equal(f.NeighborDraws, clone.NeighborDraws);
            using var done = clone.Huts.Restore(restored.Capture(), clone.Movement); done.Resume(1); EqualHutWorld(f, clone);
        }
    }
    private static void HutCheckpointRedirectCycle()
    {
        var f = new HutFixture(HutStart(0, HutDraw("scroll-start", 100, 99, 2), HutDraw("scroll-start", 100, 0, 5)));
        f.World.Map.TileAt(f.Point).Fertility = 0; f.Data.AddUnit(1, 1, 0, new(4, 4));
        var op = f.Begin();
        for (int i = 0; i < 6; ++i)
        {
            Equal(null, op.Resume()); var saved = op.Capture(); Equal(HutPhase.Outcome, saved.Phase); Equal(i + 1, saved.Redirect);
            if (i == 1) { f.Data.Unit(0).Owner = new(2); f.Data.Unit(0).Position = new(20, 12); }
            var clone = CloneHut(f); var resumed = clone.Huts.Restore(saved, clone.Movement); Equal(saved, resumed.Capture()); EqualHutWorld(f, clone);
            op.Dispose(); op = resumed; f = clone;
        }
        using (op)
        {
            Equal(0, f.Notices.Count); Equal(0, f.World.Civilizations[1].Gold); f.Random.RequireChoicesConsumed();
            f.World.Map.TileAt(f.Point).Fertility = 15;
            var visit = (HutCityVisit)op.Resume()!; Equal(1, visit.Actor); Equal(f.Point, f.World.Entities.Cities.At(visit.City.Slot).Position);
            op.Resume(0); Equal(true, op.Completed); Equal(1, f.Notices.Count); Equal(6, op.Capture().Redirect);
        }
    }
    private static void HutCheckpointUnitRewards()
    {
        foreach (bool nomad in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new RetainedHutFixture(nomad ? HutStart(0) : HutStart(1, HutDraw("mercenary-type", 2, 0)));
                f.F.Known(AdvanceIds.Chivalry); if (nomad) f.World.Map.TileAt(f.F.Point).Fertility = 1;
                var op = f.F.Begin(); var question = op.Resume(); if (question is null) question = op.Resume();
                Equal(true, question is HutDecision.Contact); Equal(nomad ? HutPhase.Nomad : HutPhase.Mercenary, op.Capture().Phase);
                var reward = op.Capture().Creation!.Created!.Value; f.F.Movement.LocalHuman = false;
                if (restore) op = ReplaceHut(f.F, op);
                using (op)
                {
                    Equal(question, op.Resume()); Equal(null, op.ResumeDecision(new(0))); Equal(true, op.Completed);
                    Equal(reward.Token, f.Data.Unit(reward.Slot.Value).Token); Equal(null, f.Data.Unit(reward.Slot.Value).Home);
                    Equal(1, f.F.Notices.Count); Equal(0, f.F.NeighborDraws); f.Consumed();
                    var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); if (expected is null) expected = bytes; else Sequence(expected, bytes);
                }
            }
        }
    }
    private static void HutCheckpointCityAwardsAndWindow()
    {
        var f = new RetainedHutFixture([HutDraw("outcome", 5, 0), HutDraw("city-size", 4, 1),
            HutDraw("city-marketplace", 2, 1), HutDraw("city-granary", 3, 0), HutDraw("city-library", 4, 1)]);
        f.World.Globals.HumanPlayers = CivilizationSet.Only(2); f.World.Civilizations[1].CityCount = 0;
        f.Data.Rules.Units[3] = f.Data.Rules.Units[3] with { Role = RuleRole.Defend, Defense = 2, Prerequisite = AdvanceReference.None };
        var op = f.F.Begin(); Equal(true, op.Resume() is HutDecision.Contact); Equal(HutPhase.City, op.Capture().Phase);
        op = ReplaceHut(f.F, op); f.World.Globals.Year = 1000; f.F.FailDraw = true;
        var visit = (HutCityVisit)op.ResumeDecision(new(0))!; Equal(HutPhase.Window, op.Capture().Phase);
        Equal((sbyte)2, f.World.Entities.Cities.At(visit.City.Slot).Size); Equal(5, f.F.Random.Capture().Trace!.Events.Count);
        f.World.Entities.Cities.At(visit.City.Slot).Name = "Later name";
        op = ReplaceHut(f.F, op);
        using (op)
        {
            Equal(visit, op.Resume()); Equal(1, op.PresentationFailures.Count); var before = NativeWorldCodec.Encode(f.World, f.Data.Process);
            op.Resume(0); Equal(true, op.Completed); Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process));
            Equal(1, f.F.NeighborDraws); Equal(1, f.F.Notices.Count); f.Consumed();
        }
    }
    private static void HutCheckpointGrant()
    {
        var f = new HutFixture(HutStart(4, HutDraw("scroll-start", 100, AdvanceIds.Monarchy)), CreationFixture(), retainGrants: true);
        f.Data.Rules.Terrain[(int)Terrain.Grassland] = f.Data.Rules.Terrain[(int)Terrain.Grassland] with
        { Work = new(new(TerrainResult.ImproveInPlace, 1), new(TerrainResult.ImproveInPlace, 2)) };
        f.Data.Rules.Advances[AdvanceIds.Monarchy] = f.Data.Rules.Advances[AdvanceIds.Monarchy] with { Enabled = true };
        using var op = f.Begin(); var question = op.Resume(); Equal(true, question is HutDecision.Grant); var saved = op.Capture();
        var clone = CloneHut(f); using var restored = clone.Huts.Restore(saved, clone.Movement);
        Equal(saved, restored.Capture()); Equal(question, restored.Resume()); EqualHutWorld(f, clone); Equal(0, clone.Grant.Acquisitions.Count);
        op.ResumeDecision(new(1)); restored.ResumeDecision(new(1)); f.Complete(op); clone.Complete(restored); EqualHutWorld(f, clone);
        Equal((byte)1, clone.World.Civilizations[1].NumAdvances); Equal(Government.Anarchy, clone.World.Civilizations[1].Government);
        Equal(1, f.Notices.Count); Equal(0, clone.Notices.Count);
    }
    private static void HutCheckpointAdmission()
    {
        var f = new HutFixture(HutStart(0)); using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var window = op.Capture();
        foreach (var invalid in new[] { initial with { Unit = new(ushort.MaxValue) }, initial with { Call = "" }, initial with { Outcome = 0 },
            initial with { Actor = 8 }, initial with { Step = 1 }, window with { Window = null }, window with { Outcome = 2 },
            window with { Phase = HutPhase.Completed }, window with { Window = window.Window! with { Actor = 2 } } })
        { Throws<ArgumentException>(() => f.Huts.Restore(invalid, f.Movement)); }
        Throws<ArgumentNullException>(() => HutEntry.ValidateState(null!));
        var wrong = MovementContinuation.Restore(window.Movement); wrong.UnitBound++;
        Throws<ArgumentException>(() => f.Huts.Restore(window, wrong));
        var held = new RetainedHutFixture(HutStart(1, HutDraw("mercenary-type", 2, 0))); held.F.Known(AdvanceIds.Chivalry);
        using var reward = held.F.Begin(); reward.Resume(); var child = reward.Capture();
        foreach (var invalid in new[] { child with { Creation = null }, child with { Point = new(12, 8) },
            child with { Creation = child.Creation! with { Call = "other" } }, child with { Phase = HutPhase.Nomad, Outcome = 5 } })
        { Throws<ArgumentException>(() => held.F.Huts.Restore(invalid, held.F.Movement)); }
        reward.Dispose(); Equal(false, reward.CanCapture); Throws<InvalidOperationException>(() => reward.Capture());
        var broken = new HutFixture(HutStart(2, HutDraw("metals-size", 3, 1))) { FailNotice = true };
        using var failed = broken.Begin(); Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture);
        Throws<InvalidOperationException>(() => failed.Capture()); Equal(50, broken.World.Civilizations[1].Gold);
        var guarded = new HutFixture(HutStart(2, HutDraw("metals-size", 3, 1))); HutEntry.Operation? current = null;
        guarded.OnNotice = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guarded.Begin()) { guarded.Complete(current); Equal(true, current.CanCapture); }
    }
}
