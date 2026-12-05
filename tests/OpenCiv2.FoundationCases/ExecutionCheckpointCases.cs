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
    private static ExecutionFixture CloneExecution(ExecutionFixture f) => new(CloneContinuation(f.F)) { Failure = f.Failure };
    private static void EqualExecutionWorld(ExecutionFixture f, ExecutionFixture clone) => EqualContinuationWorld(f.F, clone.F);
    private static void ClearExecutionEffects(ExecutionFixture f)
    {
        f.Calls.Clear(); f.Notices.Clear(); f.Emissaries.Clear(); f.RoundEffects.Calls.Clear();
        f.WarEffects.Notices.Clear(); f.WarEffects.Redraws.Clear(); f.WarEffects.Cursors.Clear();
        f.F.Calls.Clear(); f.F.Notices.Clear(); f.F.Life.Order.Clear(); ClearDropEffects(f.F.Drop);
    }
    private static void EqualExecutionEffects(ExecutionFixture f, ExecutionFixture clone)
    {
        Sequence(f.Calls, clone.Calls); Sequence(f.Notices, clone.Notices); Sequence(f.Emissaries, clone.Emissaries); Sequence(f.RoundEffects.Calls, clone.RoundEffects.Calls);
        Sequence(f.WarEffects.Notices, clone.WarEffects.Notices); Sequence(f.WarEffects.Redraws, clone.WarEffects.Redraws); Sequence(f.WarEffects.Cursors, clone.WarEffects.Cursors);
        Sequence(f.F.Calls, clone.F.Calls); Sequence(f.F.Notices, clone.F.Notices); Sequence(f.F.Life.Order, clone.F.Life.Order); EqualDropEffects(f.F.Drop, clone.F.Drop);
    }
    private static void CompleteExecutionPair(ExecutionFixture f, CombatExecution.Operation op, ExecutionFixture clone, CombatExecution.Operation restored)
    {
        for (int i = 0; i < 100 && !op.Completed; ++i)
        { Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualExecutionWorld(f, clone); }
        Equal(true, op.Completed && restored.Completed); EqualExecutionEffects(f, clone);
        f.F.Life.Random.RequireChoicesConsumed(); clone.F.Life.Random.RequireChoicesConsumed();
    }
    // U06 execution: every real child remains ordered under the same admitted combat and workspace.
    private static void ExecutionCheckpointEntry()
    {
        foreach (int variant in Enumerable.Range(0, 6))
        {
            var f = new ExecutionFixture(variant == 1 ? ExecutionWin() : variant is 2 or 3 ? [ExecutionPromotion()] : []);
            if (variant == 0) f.F.ClearDefender();
            if (variant is 2 or 3)
            { f.F.Data.Rules.Units[0] = f.F.Data.Rules.Units[0] with { Firepower = 0 }; f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Firepower = 0 }; }
            if (variant == 3) f.Failure = "opening";
            if (variant >= 4) { f.F.Missile(); f.F.Ocean(); }
            if (variant == 4) BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.SdiDefense, true);
            using var op = f.Begin(); var saved = op.Capture(); var clone = CloneExecution(f); using var restored = clone.Combat.Restore(saved);
            Equal(saved, restored.Capture()); EqualExecutionWorld(f, clone); Equal(0, clone.Calls.Count); CompleteExecutionPair(f, op, clone, restored);
            Equal(variant == 0 ? 999 : variant == 1 ? 1 : 0, restored.Result); Equal(variant == 3 ? 1 : 0, restored.PresentationFailures.Count);
            var done = restored.Capture(); clone.World.Globals.MovingUnit = null; clone.F.Data.Unit(0).MovesUsed = 77;
            var before = NativeWorldCodec.Encode(clone.World, clone.F.Data.Process); int calls = clone.Calls.Count;
            using var terminal = clone.Combat.Restore(done); Equal(null, terminal.Resume(new(1))); Equal(done, terminal.Capture());
            Sequence(before, NativeWorldCodec.Encode(clone.World, clone.F.Data.Process)); Equal(calls, clone.Calls.Count);
        }
    }
    private static void ExecutionCheckpointWarningAndRounds()
    {
        foreach (int variant in Enumerable.Range(0, 3))
        {
            var f = new ExecutionFixture(variant == 1 ? ExecutionWin() : []); f.World.Civilizations[1].Treaties[2].Peace = true;
            using var op = f.Begin(); Equal(true, op.Resume() is CombatDecision.Attack); Equal((byte)3, f.F.Data.Unit(0).MovesUsed);
            f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { RoadMovementMultiplier = 9 };
            f.F.Data.Rules.Units[0] = f.F.Data.Rules.Units[0] with { Attack = 1 };
            if (variant == 2) f.World.Civilizations[1].Treaties[2].Alliance = true;
            var saved = op.Capture(); var clone = CloneExecution(f); using var restored = clone.Combat.Restore(saved);
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualExecutionWorld(f, clone); ClearExecutionEffects(f);
            Equal(op.Resume(new(variant == 0 ? 0 : 1)), restored.Resume(new(variant == 0 ? 0 : 1)));
            CompleteExecutionPair(f, op, clone, restored); Equal(80, restored.Combat!.Attack); Equal((byte)3, clone.F.Data.Unit(0).MovesUsed);
            Equal(variant != 1, clone.F.Data.Unit(1).Token.Occupied); Equal(variant == 1 ? 1 : 0, clone.Calls.Count(c => c == "opening"));
        }
        var bounded = new ExecutionFixture([ExecutionRoll("attack", 80, 79), ExecutionRoll("defense", 4, 0),
            ExecutionRoll("attack", 80, 79, 1), ExecutionRoll("defense", 4, 0, 1), ExecutionPromotion()])
        { Failure = "opening" };
        bounded.F.Data.Rules.Units[0] = bounded.F.Data.Rules.Units[0] with { Firepower = 5 };
        using var rounds = bounded.Begin(budget: 1); Equal(null, rounds.Resume()); Equal((byte)5, bounded.F.Data.Unit(1).Damage);
        bounded.F.Data.Rules.Units[0] = bounded.F.Data.Rules.Units[0] with { Firepower = 1, Attack = 99 };
        var held = rounds.Capture(); RejectExecutionChildren(bounded, held); Equal(CombatExecutionPhase.Rounds, held.Phase); Equal(1, held.Rounds!.Rounds);
        var copy = CloneExecution(bounded); using var resumed = copy.Combat.Restore(held); Equal(held, resumed.Capture()); ClearExecutionEffects(bounded);
        Equal(null, rounds.Resume(new(99))); Equal(null, resumed.Resume(new(99))); Equal((byte)10, copy.F.Data.Unit(1).Damage);
        CompleteExecutionPair(bounded, rounds, copy, resumed); Equal(1, resumed.Result); Equal(1, resumed.PresentationFailures.Count); Equal(0, copy.Calls.Count(c => c == "opening"));
    }
    private static void ExecutionCheckpointLossAndContinuation()
    {
        foreach (int variant in Enumerable.Range(0, 3))
        {
            var f = new ExecutionFixture(variant == 0 ? [ExecutionPromotion()] : variant == 2 ? ExecutionWin() : []);
            f.World.Globals.HumanPlayers = CivilizationSet.Only(1); f.World.Civilizations[1].CityCount = 0;
            f.F.Data.AddUnit(2, 3, 4, new(24, 10)); f.F.Data.Unit(2).Flags.SpyMission = true; f.F.Data.Unit(2).Counter = 1;
            f.World.Civilizations[1].Treaties[3].Peace = true;
            if (variant == 0)
            { f.F.Data.Rules.Units[0] = f.F.Data.Rules.Units[0] with { Firepower = 0, Role = RuleRole.Settle }; f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Firepower = 0 }; }
            else
            { f.F.Missile(true); if (variant == 1) f.F.Ocean(); else f.F.Data.Rules.Units[20] = f.F.Data.Rules.Units[20] with { Attack = 10 }; }
            using var op = f.Begin(); Equal(true, op.Resume() is CombatDecision.Lifecycle or CombatDecision.Continuation);
            var saved = op.Capture(); RejectExecutionChildren(f, saved); Equal(variant == 0 ? CombatExecutionPhase.Resolution : variant == 1 ? CombatExecutionPhase.Nuclear : CombatExecutionPhase.Survivor, saved.Phase);
            f.World.Globals.MovingUnit = null; var clone = CloneExecution(f); using var restored = clone.Combat.Restore(saved);
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualExecutionWorld(f, clone); ClearExecutionEffects(f);
            Equal(op.Resume(new(0)), restored.Resume(new(0))); CompleteExecutionPair(f, op, clone, restored);
            Equal(0, restored.Result); Equal(0, clone.Calls.Count(c => c == "opening"));
            if (variant != 0) Equal(0, clone.Calls.Count(c => c == "publish"));
            Equal(EndReason.Defeat, clone.World.PendingEndReason);
        }
    }
    private static void ExecutionCheckpointAftermath()
    {
        foreach (int before in Enumerable.Range(0, 3))
        {
            var f = new ExecutionFixture([ExecutionPromotion(), GreetingChoice("combat/aftermath/help/emissary/greet")]); f.AllySituation();
            f.World.Civilizations[3].Treaties[2].Alliance = true; f.World.Civilizations[1].Treaties[2].Peace = true;
            f.F.Data.Rules.Units[0] = f.F.Data.Rules.Units[0] with { Firepower = 0 }; f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Firepower = 0 };
            using var op = f.Begin(); Equal(true, op.Resume() is CombatDecision.Help);
            for (int i = 0; i < before; ++i) Equal(true, op.Resume(new(0)) is CombatDecision.Help);
            f.World.Multiplayer.LocalHuman = 7; f.Failure = "advisor";
            var saved = op.Capture(); RejectExecutionChildren(f, saved); Equal(CombatExecutionPhase.Aftermath, saved.Phase); var clone = CloneExecution(f);
            using var restored = clone.Combat.Restore(saved); Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualExecutionWorld(f, clone); ClearExecutionEffects(f);
            for (int i = before; i < 3; ++i) Equal(op.Resume(new(i == 2 ? 1 : 0)), restored.Resume(new(i == 2 ? 1 : 0)));
            CompleteExecutionPair(f, op, clone, restored); Equal(0, restored.Result); Equal(500, clone.World.Civilizations[3].Gold);
            Equal(1, restored.PresentationFailures.Count); Equal(0, clone.Calls.Count(c => c is "opening" or "publish"));
            Equal(1, clone.State.KillCount); Equal(1, clone.World.Casualties[1].Count);
        }
    }
    private static void ExecutionCheckpointCapture()
    {
        var choices = ExecutionWin();
        choices.AddRange(Enumerable.Range(0, 8).Select(i => Choice.Create(new("U05.paradrop-approach", "combat/survivor/response/paradrop", i),
            new SamplingLaw.PrimaryModulo(6), ChoiceCode.Primary(0))));
        choices.Add(Choice.Create(new("C09.capture.building-parity", "combat/survivor/response/paradrop/capture"), new SamplingLaw.PrimaryModulo(2), ChoiceCode.Primary(0)));
        var f = new ExecutionFixture(choices); f.World.Globals.HumanPlayers = CivilizationSet.Only(2); f.World.Multiplayer.LocalHuman = 2;
        f.F.Air(2); f.F.Data.Unit(0).Flags.Garrison = true;
        f.F.Data.Rules.Units[20] = f.F.Data.Rules.Units[20] with { Abilities = new() { Paradrop = true } };
        f.F.Data.AddCity(2, 1, f.F.Prepared.Origin); f.World.Civilizations[1].CityCount = 1;
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Palace, true);
        f.World.Entities.Cities.Storage[0].Size = 10; f.World.Entities.Cities.Storage[1].Size = 9;
        f.World.Civilizations[2].Gold = 1500; f.World.Civilizations[2].TotalCitySize = 19;
        using var op = f.Begin();
        Equal(true, op.Resume() is CombatDecision.Continuation { Decision: CombatContinuationDecision.Response { Decision: ParadropDecision.Capture { Decision: CityCaptureDecision.Palace } } });
        Equal((byte)1, f.F.Data.Unit(0).Counter); Equal(1, f.State.KillCount);
        f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(1); f.World.Globals.MovingUnit = null;
        var saved = op.Capture(); var clone = CloneExecution(f); using var restored = clone.Combat.Restore(saved);
        Equal(CombatExecutionPhase.Survivor, saved.Phase); Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualExecutionWorld(f, clone); ClearExecutionEffects(f);
        Equal(op.Resume(new(0)), restored.Resume(new(0)));
        Equal(true, restored.Pending is CombatDecision.Continuation { Decision: CombatContinuationDecision.Response { Decision: ParadropDecision.Capture { Decision: CityCaptureDecision.Window } } });
        foreach (var data in new[] { f.F.Data, clone.F.Data })
        { data.AddUnit(3, 1, 4, f.F.Prepared.Target); data.Unit(3).Flags.Garrison = true; data.World.Globals.MovingUnit = new(3); }
        var held = restored.Capture(); using var resumed = clone.Combat.Restore(held); restored.Dispose();
        Equal(op.Resume(new(0)), resumed.Resume(new(0))); CompleteExecutionPair(f, op, clone, resumed);
        Equal(0, resumed.Result); Equal((byte)1, clone.F.Data.Unit(0).Counter); Equal(false, clone.F.Data.Unit(3).Flags.Garrison);
        Equal(0, clone.Calls.Count(c => c is "opening" or "publish"));
    }
    private static void ExecutionCheckpointRecreation()
    {
        foreach (int kind in Enumerable.Range(0, 3))
        {
            var research = new RestartGrantFixture(later: true, placement: true);
            var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
            MapPoint origin = new(32, 20), target = new(34, 20);
            research.Data.AddCity(1, 3, target); research.World.Civilizations[3].CityCount = 1;
            research.Data.Rules.Units[0] = research.Data.Rules.Units[0] with { Attack = (byte)(kind == 0 ? 0 : 99), Defense = 0, Firepower = 0 };
            research.Data.Rules.Units[4] = research.Data.Rules.Units[0] with { Role = RuleRole.Attack, Attack = 0 };
            research.Data.AddUnit(0, 2, 0, origin); research.Data.AddUnit(1, 3, 4, target);
            research.World.Civilizations[2].UnitsActive[0] = 1; research.World.Globals.MovingUnit = new(0);
            if (kind > 0)
            {
                foreach (var offset in MapNeighborhoods.Directions)
                { var point = MapNeighborhoods.Offset(research.World.Map.Geometry, target, offset, true); research.World.Map.TileAt(point).Terrain = Terrain.Ocean; }
                research.World.Map.TileAt(target).Terrain = Terrain.Ocean;
            }
            if (kind == 2) BuildingQueries.SetBuilding(research.World, new(1), BuildingIds.SdiDefense, true);
            var prepared = new PreparedCombat(new(0), new(1), 2, 3, origin, target, 0, 0, 0, 0, false, false, false, false, null);
            var f = new ExecutionFixture(new ContinuationFixture(new ParadropFixture(new CityCaptureFixture(new TheftFixture(new CityDamageFixture(life)))), new(), prepared));
            using var op = f.Begin(); var pending = op.Resume();
            Equal(true, pending is CombatDecision.Lifecycle { Decision: ResearchGrantDecision.Government }
                or CombatDecision.Continuation { Decision: CombatContinuationDecision.Lifecycle { Decision: ResearchGrantDecision.Government } });
            var saved = op.Capture(); Equal(kind == 0 ? CombatExecutionPhase.Resolution : CombatExecutionPhase.Nuclear, saved.Phase);
            var grants = RestoreGrantFixture(research.Research); var copyLife = new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false);
            var clone = new ExecutionFixture(new ContinuationFixture(new ParadropFixture(new CityCaptureFixture(new TheftFixture(new CityDamageFixture(copyLife)))),
                CombatWorkspace.Restore(saved.Workspace), prepared));
            Throws<ArgumentException>(() => clone.Combat.Restore(saved));
            using var restored = clone.Combat.Restore(saved, child =>
            { using var factory = Creation(clone.F.Data, child.Civilization, clone.F.Life.Random, grants: grants.Grants); return factory.Restore(child); });
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); EqualExecutionWorld(f, clone); ClearExecutionEffects(f);
            Equal(op.Resume(new(1)), restored.Resume(new(1))); CompleteExecutionPair(f, op, clone, restored);
            Equal(0, restored.Result); Equal(0, clone.F.Life.Restarts); Equal(1, clone.F.Life.MapRefreshes);
        }
    }
    private static void ExecutionCheckpointEvents()
    {
        byte[]? expected = null; CombatExecutionState? final = null;
        foreach (bool restore in new[] { false, true })
        {
            var seed = new ContinuationFixture(ExecutionWin()); var events = new EventFixture(seed.Data); var entry = events.Library();
            // Restore combat subjects after the shared scenario fixture installs its own subjects.
            seed.Data.Rules.Units[0] = seed.Data.Rules.Units[0] with { Attack = 10, Defense = 1, Firepower = 10, HitPoints = 10, Role = RuleRole.Attack };
            seed.Data.Rules.Units[4] = seed.Data.Rules.Units[0] with { Attack = 2, Firepower = 1 };
            seed.Data.AddUnit(0, 1, 0, new(10, 8)); seed.Data.AddUnit(1, 2, 4, new(12, 8)); seed.World.Globals.MovingUnit = new(0);
            seed.Data.AddCity(3, 2, new(12, 8), 5); seed.World.Civilizations[2].CityCount = 2;
            seed.World.Civilizations[1].Treaties[2] = default; seed.World.Civilizations[2].Treaties[1] = default;
            seed.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); seed.World.Multiplayer.LocalHuman = 1;
            entry.Values.Trigger = EventTrigger.UnitKilled; entry.Values.UnitType = 4; entry.Values.WhoCiv = entry.Values.WhomCiv = -2;
            entry.Values.Actions.Text = entry.Values.Actions.JustOnce = true; entry.SetString(Event.TextBegin, new("Battle event")); seed.World.Events.Loaded = true;
            var f = new ExecutionFixture(seed, events: events.Triggers); var op = f.Begin();
            Equal(true, op.Resume() is CombatDecision.Lifecycle { Decision: ResearchGrantDecision.Government });
            CombatExecution.Operation Replace(CombatExecution.Operation current)
            {
                var saved = current.Capture(); var pending = current.Pending; var bytes = NativeWorldCodec.Encode(f.World, seed.Data.Process);
                var random = seed.Life.Random.Capture(); var eventRandom = events.Grant.G.Random.Capture(); int effects = f.Calls.Count; current.Dispose();
                var next = f.Combat.Restore(saved); Equal(saved, next.Capture()); Equal(pending, next.Resume()); Equal(effects, f.Calls.Count);
                Sequence(bytes, NativeWorldCodec.Encode(f.World, seed.Data.Process)); Equal(random, seed.Life.Random.Capture()); Equal(eventRandom, events.Grant.G.Random.Capture()); return next;
            }
            if (restore) op = Replace(op);
            var text = op.Resume(new(0)); Equal(true, text is CombatDecision.Lifecycle { Decision: ScenarioText });
            entry.SetString(Event.TextBegin, new("Changed after publication")); f.World.Events.Loaded = false;
            if (restore) op = Replace(op);
            using (op)
            {
                Equal(text, op.Resume()); op.Resume(new(0)); f.Complete(op); events.Consumed();
                Equal(1, events.Texts.Count); Equal(1, f.State.KillCount); Equal(1, f.World.Casualties[2].Count); Equal(true, entry.Values.Actions.Consumed);
                var bytes = NativeWorldCodec.Encode(f.World, seed.Data.Process);
                if (expected is null) { expected = bytes; final = op.Capture(); }
                else { Sequence(expected, bytes); Equal(final, op.Capture()); }
            }
        }
    }
    private static void RejectExecutionChildren(ExecutionFixture f, CombatExecutionState saved)
    {
        Throws<ArgumentException>(() => f.Combat.Restore(saved with { Combat = saved.Combat! with { Attack = saved.Combat.Attack + 1 } }));
        if (saved.Rounds is { } rounds)
        {
            Throws<ArgumentException>(() => f.Combat.Restore(saved with { RoundBudget = saved.RoundBudget + 1 }));
            Throws<ArgumentException>(() => f.Combat.Restore(saved with { Rounds = rounds with { Call = "other" } }));
        }
        if (saved.Resolution is not null) Throws<ArgumentException>(() => f.Combat.Restore(saved with { Won = !saved.Won }));
        if (saved.Aftermath is not null) Throws<ArgumentException>(() => f.Combat.Restore(saved with { ForceWar = !saved.ForceWar }));
        if (saved.Continuation is { } child)
            Throws<ArgumentException>(() => f.Combat.Restore(saved with { Continuation = child with { NuclearDelivery = !child.NuclearDelivery } }));
    }
    private static void ExecutionCheckpointAdmission()
    {
        var f = new ExecutionFixture(); f.World.Civilizations[1].Treaties[2].Peace = true;
        using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { initial with { Attacker = new(ushort.MaxValue) }, initial with { RoundBudget = 0 }, initial with { Argument = null! },
            initial with { Call = "" }, initial with { Won = true }, initial with { ForceWar = true }, initial with { Result = 0 },
            initial with { Combat = f.F.Prepared }, initial with { PresentationFailures = new(["unexpected"]) },
            saved with { Entry = null }, saved with { Combat = null }, saved with { Attacker = new(2) }, saved with { Movement = new(true, false) },
            saved with { Call = "changed" }, saved with { ForceWar = true }, saved with { Phase = CombatExecutionPhase.Rounds } })
        { Throws<ArgumentException>(() => f.Combat.Restore(bad)); }
        f.State.KillCount++; Throws<ArgumentException>(() => f.Combat.Restore(saved)); f.State.KillCount--;
        Throws<ArgumentNullException>(() => f.Combat.Restore(null!)); op.Dispose(); Equal(false, op.CanCapture);
        Throws<InvalidOperationException>(() => op.Capture()); Throws<ObjectDisposedException>(() => op.Resume(new(0)));
        var broken = new ExecutionFixture(); using var failed = broken.Begin(); Throws<ChoiceException>(() => failed.Resume());
        Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture()); Throws<InvalidOperationException>(() => failed.Resume());
        var guard = new ExecutionFixture(ExecutionWin()); CombatExecution.Operation? current = null;
        void Check() { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); }
        guard.Observe = Check; guard.RoundEffects.OnEffect = Check;
        using (current = guard.Begin()) { guard.Complete(current); Equal(true, current.CanCapture); Equal(0, current.PresentationFailures.Count); }
    }
}
