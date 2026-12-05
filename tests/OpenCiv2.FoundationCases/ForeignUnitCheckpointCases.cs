using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ForeignFixture CloneForeign(ForeignFixture f) => new(CloneExecution(f.E), MovementContinuation.Restore(f.Movement.Capture()), f.Step)
    { FailEntry = f.FailEntry, FailNotice = f.FailNotice, FailRedraw = f.FailRedraw };
    private static void EqualForeignWorld(ForeignFixture f, ForeignFixture clone)
    { EqualExecutionWorld(f.E, clone.E); Equal(f.Movement.Capture(), clone.Movement.Capture()); }
    private static void ClearForeignEffects(ForeignFixture f)
    { ClearExecutionEffects(f.E); f.ExpulsionNotices.Clear(); f.Notices.Clear(); f.Redraws.Clear(); f.Lifted.Clear(); }
    private static void EqualForeignEffects(ForeignFixture f, ForeignFixture clone)
    {
        EqualExecutionEffects(f.E, clone.E); Sequence(f.ExpulsionNotices, clone.ExpulsionNotices); Sequence(f.Notices, clone.Notices);
        Sequence(f.Redraws, clone.Redraws); Sequence(f.Lifted, clone.Lifted);
    }
    private static void CompleteForeignPair(ForeignFixture f, ForeignUnitMovement.Operation op, ForeignFixture clone, ForeignUnitMovement.Operation restored)
    {
        for (int i = 0; i < 100 && !op.Completed; ++i)
        { Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualForeignWorld(f, clone); }
        Equal(true, op.Completed && restored.Completed); EqualForeignEffects(f, clone);
        f.E.F.Life.Random.RequireChoicesConsumed(); clone.E.F.Life.Random.RequireChoicesConsumed();
    }
    // U02 foreign-unit admission: ordered gates and terminal restoration over decoded worlds.
    private static void ForeignCheckpointEntry()
    {
        foreach (int variant in Enumerable.Range(0, 6))
        {
            var f = new ForeignFixture();
            if (variant == 1) f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Abilities = new() { Submarine = true } };
            if (variant == 2) { f.Data.Rules.Units[4] = f.Data.Rules.Units[4] with { Abilities = new() { Submarine = true } }; f.FailRedraw = true; }
            if (variant == 3)
            { f.Step = f.Step with { Owner = 3 }; f.World.Globals.HumanPlayers = CivilizationSet.Only(3); f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Role = RuleRole.Diplomacy }; }
            if (variant == 4) { f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Attack = 0 }; f.Data.Unit(0).Flags.Automated = true; }
            if (variant == 5)
            { f.Step = f.Step with { City = null }; f.World.Map.TileAt(f.Step.To).Features = default; f.Data.Rules.Units[4] = f.Data.Rules.Units[4] with { Domain = RuleDomain.Air, Range = 2 }; }
            using var op = f.Begin(variant == 0); var saved = op.Capture(); var clone = CloneForeign(f); using var restored = clone.Foreign.Restore(saved, clone.Movement);
            Equal(saved, restored.Capture()); EqualForeignWorld(f, clone); Equal(0, clone.Notices.Count); CompleteForeignPair(f, op, clone, restored);
            Equal(new ForeignUnitResult(variant == 3 ? 8 : 0, false, f.Step.To), restored.Result); Equal(variant == 2 ? 1 : 0, restored.PresentationFailures.Count);
            var done = restored.Capture();
            Throws<ArgumentException>(() => clone.Foreign.Restore(done with { Result = done.Result! with { Value = -1 } }, clone.Movement));
            Throws<ArgumentException>(() => clone.Foreign.Restore(done with { Result = done.Result! with { Destination = f.Step.From } }, clone.Movement));
            clone.Data.Unit(0).MovesUsed = 77; var before = NativeWorldCodec.Encode(clone.World, clone.Data.Process);
            int count = clone.Notices.Count + clone.Redraws.Count; using var terminal = clone.Foreign.Restore(done, clone.Movement);
            Equal(null, terminal.Resume(new(0))); Equal(done, terminal.Capture()); Sequence(before, NativeWorldCodec.Encode(clone.World, clone.Data.Process));
            Equal(count, clone.Notices.Count + clone.Redraws.Count);
        }
    }
    private static void ForeignCheckpointExpulsion()
    {
        foreach (int answer in new[] { 0, 1, 2, -1 })
        {
            var choices = answer == 0 ? new List<Choice> { Choice.Create(new("U02.expulsion-attitude", "foreign/expel"), new SamplingLaw.PrimaryModulo(4), ChoiceCode.Primary(0)) } : [];
            var f = new ForeignFixture(choices) { FailEntry = true, FailRedraw = true }; f.Diplomat(); f.Data.Unit(0).MovesUsed = 5;
            using var op = f.Begin(); Equal(true, op.Resume() is ForeignUnitDecision.Expel);
            f.World.Multiplayer.Saved.AutoplayActive = true; f.World.Names[2].Tribe = "Changed after offer";
            f.Data.Rules.Units[4] = f.Data.Rules.Units[4] with { Role = RuleRole.Attack };
            var saved = op.Capture(); var clone = CloneForeign(f); using var restored = clone.Foreign.Restore(saved, clone.Movement);
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualForeignWorld(f, clone); ClearForeignEffects(f);
            Equal(op.Resume(new(answer)), restored.Resume(new(answer)));
            if (answer is 1 or -1)
            {
                Equal(true, restored.Pending is ForeignUnitDecision.Fatigue);
                var fatigue = restored.Capture(); using var resumed = clone.Foreign.Restore(fatigue, clone.Movement); restored.Dispose();
                Equal(op.Resume(new(1)), resumed.Resume(new(1))); CompleteForeignPair(f, op, clone, resumed);
            }
            else CompleteForeignPair(f, op, clone, restored);
            Equal(answer, clone.Movement.Answer); Equal((byte)5, clone.Data.Unit(0).MovesUsed); Equal(0, clone.E.Calls.Count);
            if (answer == 0) { Equal(2, restored.PresentationFailures.Count); Equal(clone.World.Entities.Cities.Storage[1].Position, clone.Data.Unit(1).Position); }
        }
    }
    private static void ForeignCheckpointFatigue()
    {
        foreach (bool accept in new[] { false, true })
        {
            var f = new ForeignFixture(); f.Data.Unit(0).MovesUsed = 5; f.World.Civilizations[1].Treaties[2].Peace = true;
            using var op = f.Begin(); var question = (ForeignUnitDecision.Fatigue)op.Resume()!;
            Equal(new UnitSlot(0), question.Choice.Mover.Slot); Equal(1, question.Choice.MovementLeft); Equal(3, question.Choice.RoadMultiplier);
            f.Data.AddUnit(2, 1, 0, f.Step.From); f.Movement.Unit = new(2); f.Movement.LocalHuman = false; f.Movement.Options = new(false, true);
            f.Data.Rules.Cosmic = f.Data.Rules.Cosmic with { RoadMovementMultiplier = 9 };
            var saved = op.Capture(); var clone = CloneForeign(f); using var restored = clone.Foreign.Restore(saved, clone.Movement);
            Equal(saved, restored.Capture()); Equal(question, restored.Resume()); EqualForeignWorld(f, clone); ClearForeignEffects(f);
            Equal(op.Resume(new(accept ? 0 : 1)), restored.Resume(new(accept ? 0 : 1)));
            if (accept)
            {
                Equal(true, restored.Pending is ForeignUnitDecision.Combat { Decision: CombatDecision.Attack });
                Equal((byte)9, clone.Data.Unit(2).MovesUsed); var held = restored.Capture(); using var resumed = clone.Foreign.Restore(held, clone.Movement); restored.Dispose();
                Equal(op.Resume(new(0)), resumed.Resume(new(0))); CompleteForeignPair(f, op, clone, resumed); Equal(true, resumed.Result!.Finish);
            }
            else CompleteForeignPair(f, op, clone, restored);
            Equal(accept ? new UnitSlot(2) : new UnitSlot(0), clone.Movement.Unit); Equal((byte)5, clone.Data.Unit(0).MovesUsed);
        }
    }
    private static void ForeignCheckpointCombatReturn()
    {
        foreach (bool execute in new[] { false, true })
        {
            var f = new ForeignFixture(ForeignWin()); f.Movement.Options = new(false, execute); f.Data.Unit(0).Flags.Garrison = true;
            using var op = f.Begin(); Equal(null, op.Resume()); Equal(false, op.Completed); Equal((byte)10, f.Data.Unit(1).Damage);
            // U06 retains its admitted options; U02 consumes live shared operands when U06 returns.
            f.Movement.Options = new(false, !execute); f.Data.AddUnit(2, 3, 9, new(18, 10)); f.Movement.Unit = new(2); f.World.Globals.MovingUnit = new(2);
            f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Attack = 0, Role = RuleRole.Diplomacy };
            var saved = op.Capture(); var clone = CloneForeign(f); using var restored = clone.Foreign.Restore(saved, clone.Movement);
            Equal(execute, saved.Combat!.Movement.Execute); Equal(!execute, saved.Movement.Options.Execute);
            Equal(saved, restored.Capture()); EqualForeignWorld(f, clone); ClearForeignEffects(f); CompleteForeignPair(f, op, clone, restored);
            Equal(!execute, restored.Result!.Finish); Equal(!execute, clone.Movement.AttackDone); Equal(0, restored.Result.Value);
            Equal(execute ? new UnitSlot(0) : new UnitSlot(2), clone.Movement.Unit); Equal(execute ? f.Step.To : f.Step.From, restored.Result.Destination);
            Equal(execute ? (byte)3 : (byte)0, clone.Data.Unit(0).MovesUsed); Equal(false, clone.Data.Unit(0).Flags.Garrison);
            Equal(1, clone.World.Casualties[2].Count); Equal(0, clone.E.Calls.Count(c => c == "opening"));
        }
    }
    private static void ForeignCheckpointNestedLoss()
    {
        foreach (int variant in Enumerable.Range(0, 3))
        {
            var f = new ForeignFixture(variant == 0 ? [ForeignPromotion()] : variant == 2 ? ForeignWin() : []);
            f.World.Globals.HumanPlayers = CivilizationSet.Only(1); f.World.Civilizations[1].CityCount = 0;
            f.Data.AddUnit(2, 3, 4, new(24, 10)); f.Data.Unit(2).Flags.SpyMission = true; f.Data.Unit(2).Counter = 1;
            f.World.Civilizations[1].Treaties[3].Peace = true;
            if (variant == 0)
            { f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Firepower = 0, Role = RuleRole.Settle }; f.Data.Rules.Units[4] = f.Data.Rules.Units[4] with { Firepower = 0 }; }
            else { f.E.F.Missile(true); if (variant == 1) f.E.F.Ocean(); else f.Data.Rules.Units[20] = f.Data.Rules.Units[20] with { Attack = 10 }; }
            using var op = f.Begin(); for (int i = 0; i < 20 && op.Pending is null && !op.Completed; ++i) op.Resume();
            Equal(true, op.Pending is ForeignUnitDecision.Combat); var saved = op.Capture(); var clone = CloneForeign(f);
            using var restored = clone.Foreign.Restore(saved, clone.Movement); Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualForeignWorld(f, clone);
            ClearForeignEffects(f); Equal(op.Resume(new(0)), restored.Resume(new(0))); CompleteForeignPair(f, op, clone, restored);
            Equal(new ForeignUnitResult(0, false, f.Step.To), restored.Result); Equal(EndReason.Defeat, clone.World.PendingEndReason);
            Equal(0, clone.E.Calls.Count(c => c == "opening"));
        }
    }
    private static void ForeignCheckpointRecreation()
    {
        var research = new RestartGrantFixture(later: true, placement: true);
        var choices = research.Random.Capture().Controlled!.Records.Prepend(ForeignPromotion(8));
        research.Random.Restore(new GameplayRandom(new ControlledChoices(new(choices)), research.Random.Context).Capture(), 1_000_000);
        var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
        MapPoint origin = new(32, 20), target = new(34, 20);
        research.Data.AddCity(1, 3, target); research.World.Civilizations[3].CityCount = 1;
        research.Data.Rules.Units[0] = research.Data.Rules.Units[0] with { Attack = 1, Defense = 0, Firepower = 0 };
        research.Data.Rules.Units[4] = research.Data.Rules.Units[0] with { Role = RuleRole.Attack, Attack = 0 };
        research.Data.AddUnit(0, 2, 0, origin); research.Data.AddUnit(1, 3, 4, target);
        research.World.Civilizations[2].UnitsActive[0] = 1; research.World.Globals.MovingUnit = new(0);
        // U02 needs nonzero attack; U06 still makes its promotion draw for a veteran defender.
        research.Data.Unit(1).Flags.Veteran = true;
        var prepared = new PreparedCombat(new(0), new(1), 2, 3, origin, target, 0, 0, 0, 0, false, false, false, false, null);
        var execution = new ExecutionFixture(new ContinuationFixture(new ParadropFixture(new CityCaptureFixture(new TheftFixture(new CityDamageFixture(life)))), new(), prepared));
        var movement = new MovementContinuation(new(0), research.World.Entities.Units.End, origin) { Options = new(false, true) };
        var step = new MovementStep(2, RuleDomain.Land, origin, target, Terrain.Grassland, 1, new(1), 3, new(1));
        var f = new ForeignFixture(execution, movement, step); using var op = f.Begin();
        Equal(true, op.Resume() is ForeignUnitDecision.Combat { Decision: CombatDecision.Lifecycle { Decision: ResearchGrantDecision.Government } });
        var saved = op.Capture(); var grants = RestoreGrantFixture(research.Research);
        var copyLife = new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false);
        var copyExecution = new ExecutionFixture(new ContinuationFixture(new ParadropFixture(new CityCaptureFixture(new TheftFixture(new CityDamageFixture(copyLife)))),
            CombatWorkspace.Restore(saved.Combat!.Workspace), prepared));
        var clone = new ForeignFixture(copyExecution, MovementContinuation.Restore(saved.Movement), step);
        Throws<ArgumentException>(() => clone.Foreign.Restore(saved, clone.Movement));
        using var restored = clone.Foreign.Restore(saved, clone.Movement, child =>
        { using var factory = Creation(clone.Data, child.Civilization, clone.E.F.Life.Random, grants: grants.Grants); return factory.Restore(child); });
        Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualForeignWorld(f, clone); Equal(0, clone.E.F.Life.Restarts);
        ClearForeignEffects(f); Equal(op.Resume(new(1)), restored.Resume(new(1))); CompleteForeignPair(f, op, clone, restored);
        Equal(new ForeignUnitResult(0, false, target), restored.Result); Equal(0, clone.E.F.Life.Restarts); Equal(1, clone.E.F.Life.MapRefreshes);
    }
    private static void ForeignCheckpointEvents()
    {
        byte[]? expected = null; ForeignUnitState? final = null;
        foreach (bool restore in new[] { false, true })
        {
            var seed = new ContinuationFixture(ForeignWin()); var events = new EventFixture(seed.Data); var entry = events.Library();
            seed.Data.Rules.Units[0] = seed.Data.Rules.Units[0] with { Attack = 10, Defense = 1, Firepower = 10, HitPoints = 10, Role = RuleRole.Attack };
            seed.Data.Rules.Units[4] = seed.Data.Rules.Units[0] with { Attack = 2, Firepower = 1 };
            seed.Data.AddUnit(0, 1, 0, new(10, 8)); seed.Data.AddUnit(1, 2, 4, new(12, 8)); seed.World.Globals.MovingUnit = new(0);
            seed.Data.AddCity(3, 2, new(12, 8), 5); seed.World.Civilizations[2].CityCount = 2;
            seed.World.Civilizations[1].Treaties[2] = default; seed.World.Civilizations[2].Treaties[1] = default;
            seed.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); seed.World.Multiplayer.LocalHuman = 1;
            entry.Values.Trigger = EventTrigger.UnitKilled; entry.Values.UnitType = 4; entry.Values.WhoCiv = entry.Values.WhomCiv = -2;
            entry.Values.Actions.Text = entry.Values.Actions.JustOnce = true; entry.SetString(Event.TextBegin, new("Movement battle event")); seed.World.Events.Loaded = true;
            var execution = new ExecutionFixture(seed, events: events.Triggers);
            var movement = new MovementContinuation(new(0), seed.World.Entities.Units.End, new(10, 8)) { Options = new(false, true), LocalHuman = true };
            var step = new MovementStep(1, RuleDomain.Land, new(10, 8), new(12, 8), Terrain.Grassland, 1, new(1), 2, new(3));
            var f = new ForeignFixture(execution, movement, step); var op = f.Begin();
            Equal(null, op.Resume()); Equal(false, op.Completed);
            Equal(true, op.Resume() is ForeignUnitDecision.Combat { Decision: CombatDecision.Lifecycle { Decision: ResearchGrantDecision.Government } });
            ForeignUnitMovement.Operation Replace(ForeignUnitMovement.Operation current)
            {
                var saved = current.Capture(); var pending = current.Pending; var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process);
                var random = seed.Life.Random.Capture(); var eventRandom = events.Grant.G.Random.Capture(); int effects = f.E.Calls.Count; current.Dispose();
                var next = f.Foreign.Restore(saved, f.Movement); Equal(saved, next.Capture()); Equal(pending, next.Resume()); Equal(effects, f.E.Calls.Count);
                Sequence(bytes, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, seed.Life.Random.Capture()); Equal(eventRandom, events.Grant.G.Random.Capture()); return next;
            }
            if (restore) op = Replace(op);
            var text = op.Resume(new(0)); Equal(true, text is ForeignUnitDecision.Combat { Decision: CombatDecision.Lifecycle { Decision: ScenarioText } });
            // Accepted combat is not sent back through foreign-unit admission after its event reply.
            f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Attack = 0, Role = RuleRole.Diplomacy };
            entry.SetString(Event.TextBegin, new("Changed after publication")); f.World.Events.Loaded = false;
            if (restore) op = Replace(op);
            using (op)
            {
                Equal(text, op.Resume()); op.Resume(new(0)); f.Complete(op); events.Consumed();
                Equal(new ForeignUnitResult(0, true, step.From), op.Result); Equal(true, f.Movement.AttackDone);
                Equal(1, events.Texts.Count); Equal(1, f.E.State.KillCount); Equal(1, f.World.Casualties[2].Count); Equal(true, entry.Values.Actions.Consumed);
                var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) { expected = bytes; final = op.Capture(); }
                else { Sequence(expected, bytes); Equal(final, op.Capture()); }
            }
        }
    }
    private static void ForeignCheckpointAdmission()
    {
        var f = new ForeignFixture(); f.Diplomat(); using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { initial with { Original = new(ushort.MaxValue) }, initial with { Target = new(ushort.MaxValue) },
            initial with { RoundBudget = 0 }, initial with { Argument = null! }, initial with { Call = "" }, initial with { Result = new(0, false, f.Step.To) },
            initial with { Step = initial.Step with { Owner = 8 } }, initial with { PresentationFailures = new(["unexpected"]) },
            saved with { Expulsion = null }, saved with { IncomingCityName = "other" }, saved with { Target = new(2) },
            saved with { Expulsion = saved.Expulsion! with { Call = "other" } }, saved with { Phase = ForeignUnitPhase.Combat } })
        { Throws<ArgumentException>(() => f.Foreign.Restore(bad, f.Movement)); }
        var wrong = MovementContinuation.Restore(saved.Movement); wrong.UnitBound++; Throws<ArgumentException>(() => f.Foreign.Restore(saved, wrong));
        Throws<ArgumentNullException>(() => f.Foreign.Restore(null!, f.Movement)); op.Dispose(); Equal(false, op.CanCapture);
        Throws<InvalidOperationException>(() => op.Capture()); Throws<ObjectDisposedException>(() => op.Resume(new(0)));
        var tired = new ForeignFixture(); tired.Data.Unit(0).MovesUsed = 5; using var fatigue = tired.Begin(); fatigue.Resume(); var held = fatigue.Capture();
        Throws<ArgumentException>(() => tired.Foreign.Restore(held with { Fatigue = null }, tired.Movement));
        Throws<ArgumentException>(() => tired.Foreign.Restore(held with { Fatigue = held.Fatigue! with { Actor = 2 } }, tired.Movement));
        var battle = new ForeignFixture(ForeignWin()); using var fight = battle.Begin(); fight.Resume(); var round = fight.Capture();
        Throws<ArgumentException>(() => battle.Foreign.Restore(round with { Combat = null }, battle.Movement));
        Throws<ArgumentException>(() => battle.Foreign.Restore(round with { RoundBudget = 2 }, battle.Movement));
        Throws<ArgumentException>(() => battle.Foreign.Restore(round with { Argument = "other" }, battle.Movement));
        battle.E.State.KillCount++; Throws<ArgumentException>(() => battle.Foreign.Restore(round, battle.Movement));
        var broken = new ForeignFixture { FailNotice = true }; using var failed = broken.Begin(true); Throws<InvalidOperationException>(() => failed.Resume());
        Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture()); Throws<InvalidOperationException>(() => failed.Resume());
        var guard = new ForeignFixture(); ForeignUnitMovement.Operation? current = null;
        guard.Observe = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guard.Begin(true)) { guard.Complete(current); Equal(0, current.PresentationFailures.Count); Equal(true, current.CanCapture); }
    }
}
