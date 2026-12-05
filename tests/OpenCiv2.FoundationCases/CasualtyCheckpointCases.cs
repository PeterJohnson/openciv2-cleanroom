using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CasualtyFixture CloneCasualty(CasualtyFixture f, CombatCasualtyState saved)
    {
        var life = CloneElimination(f.Life);
        if (f.Life.Recreate is not null) life.Recreate = owner => Creation(life.Data, owner, life.Random);
        return new(life, CombatWorkspace.Restore(saved.Workspace));
    }
    private static void EqualCasualtyWorld(CasualtyFixture first, CasualtyFixture second)
    {
        Sequence(NativeWorldCodec.Encode(first.World, first.Data.Process), NativeWorldCodec.Encode(second.World, second.Data.Process));
        Equal(first.Life.Random.Capture(), second.Life.Random.Capture()); Equal(first.State.Capture(), second.State.Capture());
    }
    // U06 casualty history and raw stack walk across entry, finite yields and completion in decoded worlds.
    private static void CasualtyCheckpointStack()
    {
        foreach (bool stack in new[] { false, true })
            foreach (int before in Enumerable.Range(0, stack ? 3 : 1))
            {
                var f = new CasualtyFixture(); f.World.Events.Loaded = true; f.State.KillCount = 17;
                using var op = stack ? f.Stack() : f.Single();
                for (int i = 0; i < before; ++i) { Equal(null, op.Resume()); Equal(false, op.Completed); }
                var saved = op.Capture(); Equal(before == 0 ? CombatCasualtyPhase.Initial : CombatCasualtyPhase.Next, saved.Phase);
                var clone = CloneCasualty(f, saved); using var restored = clone.Casualties.Restore(saved);
                Equal(saved, restored.Capture()); EqualCasualtyWorld(f, clone); Equal(0, clone.Calls.Count);
                f.Calls.Clear(); f.Deaths.Clear();
                while (!op.Completed) { Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualCasualtyWorld(f, clone); }
                Equal(stack ? 3 : 18, clone.State.KillCount); Sequence(f.Calls, clone.Calls); Sequence(f.Deaths, clone.Deaths);
                using var terminal = clone.Casualties.Restore(restored.Capture()); terminal.Resume(1); EqualCasualtyWorld(f, clone);
                Equal(restored.Capture(), terminal.Capture());
            }
        var replaced = new CasualtyFixture(); replaced.World.Events.Loaded = true;
        replaced.OnDeath = _ =>
        {
            if (replaced.Deaths.Count != 1) return;
            replaced.Life.Deletion.Erase(1, false); replaced.Data.AddUnit(1, 2, 4, new(22, 10));
        };
        using var walk = replaced.Stack(); walk.Resume(); var retained = walk.Capture(); Equal(1, retained.Current);
        var copy = CloneCasualty(replaced, retained); using var resumed = copy.Casualties.Restore(retained);
        replaced.Complete(walk); copy.Complete(resumed); EqualCasualtyWorld(replaced, copy); Equal(2, copy.State.KillCount);
        Equal(false, copy.Data.Unit(1).Token.Occupied); Equal(true, copy.Data.Unit(2).Token.Occupied);
        Equal(1, copy.World.Casualties[2].Count);
    }
    private static CombatCasualties.Operation ReplaceCasualty(CasualtyFixture f, CombatCasualties.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; var world = NativeWorldCodec.Encode(f.World, f.Data.Process);
        int calls = f.Calls.Count; var random = f.Life.Random.Capture(); op.Dispose();
        var restored = f.Casualties.Restore(saved, child =>
        { using var factory = Creation(f.Data, child.Civilization, f.Life.Random); return factory.Restore(child); });
        Equal(saved, restored.Capture()); Equal(pending, restored.Pending); Equal(calls, f.Calls.Count);
        Sequence(world, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Life.Random.Capture());
        return restored;
    }
    // S02 actual grant and text children precede deletion of the captured slot, including event replacement.
    private static void CasualtyCheckpointEvent()
    {
        byte[]? expectedWorld = null; CombatCasualtyState? expectedState = null;
        foreach (bool restore in new[] { false, true })
        {
            var events = new EventFixture(CargoFixture(4, 4, 4)); var f = new CasualtyFixture(events.Triggers, events.Data);
            f.World.Globals.CivsAlive = CivilizationSet.Only(1).With(2);
            var entry = events.Library(); f.Data.Unit(0).Owner = new(1); f.Data.Unit(0).Type = new(4); f.Data.Unit(0).Home = null;
            f.Data.Stacks.Relocate(0, CargoPoint, false); Equal("0,1,2", Chain(f.Data, 0));
            entry.Values.Trigger = EventTrigger.UnitKilled; entry.Values.UnitType = 4;
            entry.Values.WhoCiv = entry.Values.WhomCiv = -2; entry.Values.Actions.JustOnce = entry.Values.Actions.Text = true;
            entry.SetString(Event.TextBegin, new("Accepted casualty")); f.World.Events.Loaded = true;
            var op = f.Stack(); Equal(true, op.Resume() is ResearchGrantDecision.Government); Equal(CombatCasualtyPhase.Event, op.Capture().Phase);
            Equal(1, op.Capture().Next); Equal(1, f.World.Casualties[1].Count); Equal(1, f.State.KillCount);
            if (restore) op = ReplaceCasualty(f, op);
            var text = op.Resume(0); Equal(true, text is ScenarioText); Equal(1, events.Texts.Count);
            entry.SetString(Event.TextBegin, new("Changed source")); f.World.Events.Loaded = false;
            // Replace both the current and next slots. The current casualty's raw next was already captured.
            f.Life.Deletion.Erase(0, false); f.Life.Deletion.Erase(1, false);
            f.Data.AddUnit(0, 2, 4, new(24, 10)); f.Data.AddUnit(1, 2, 4, new(22, 10));
            if (restore) op = ReplaceCasualty(f, op);
            using (op)
            {
                Equal(text, op.Resume()); Equal(1, events.Texts.Count); op.Resume(0);
                Equal(CombatCasualtyPhase.Next, op.Capture().Phase); Equal(1, op.Capture().Current);
                Equal(false, f.Data.Unit(0).Token.Occupied); Equal(true, entry.Values.Actions.Consumed);
                if (restore)
                {
                    var saved = op.Capture(); var clone = CloneCasualty(f, saved); using var tail = clone.Casualties.Restore(saved);
                    f.Complete(op); clone.Complete(tail); EqualCasualtyWorld(f, clone); Equal(op.Capture(), tail.Capture());
                }
                else f.Complete(op);
                Equal(2, f.State.KillCount); Equal(1, f.World.Casualties[1].Count); Equal(1, f.World.Casualties[2].Count);
                Equal(false, f.Data.Unit(1).Token.Occupied); Equal(true, f.Data.Unit(2).Token.Occupied); events.Consumed();
                var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expectedWorld is null) { expectedWorld = bytes; expectedState = op.Capture(); }
                else { Sequence(expectedWorld, bytes); Equal(expectedState, op.Capture()); }
            }
        }
    }
    private static void CasualtyCheckpointLifecycle()
    {
        var f = NestedCasualty(); using var op = f.Single(); var pending = op.Resume(); var saved = op.Capture();
        Equal(CombatCasualtyPhase.Deletion, saved.Phase); Equal(true, pending is EspionagePretext);
        Equal(false, f.Data.Unit(0).Token.Occupied); Equal(1, f.World.Casualties[1].Count);
        var clone = CloneCasualty(f, saved); using var restored = clone.Casualties.Restore(saved);
        Equal(saved, restored.Capture()); Equal(pending, restored.Resume()); EqualCasualtyWorld(f, clone); Equal(0, clone.Calls.Count);
        op.Resume(0); restored.Resume(0); f.Complete(op); clone.Complete(restored); EqualCasualtyWorld(f, clone);
        Equal(op.Capture(), restored.Capture()); Equal(0, clone.Calls.Count); Equal(1, clone.World.Casualties[1].Count);
    }
    private static void CasualtyCheckpointRecreation()
    {
        var research = new RestartGrantFixture(later: true, placement: true);
        var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
        life.Data.AddUnit(0, 2, 0, new(0, 0)); life.Data.AddUnit(3, 1, 4, new(20, 10)); life.World.Civilizations[2].UnitsActive[0] = 1;
        var f = new CasualtyFixture(life, new()); using var op = f.Single(); research.Pending(op.Resume()); var saved = op.Capture();
        var grants = RestoreGrantFixture(research.Research); var clone = new CasualtyFixture(
            new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false), CombatWorkspace.Restore(saved.Workspace));
        Throws<ArgumentException>(() => clone.Casualties.Restore(saved));
        using var restored = clone.Casualties.Restore(saved, child =>
        { using var factory = Creation(clone.Data, child.Civilization, clone.Life.Random, grants: grants.Grants); return factory.Restore(child); });
        Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); EqualCasualtyWorld(f, clone);
        Equal(0, clone.Life.Restarts); Equal(null, op.Resume(1)); Equal(null, restored.Resume(1)); Equal(true, restored.Completed);
        EqualCasualtyWorld(f, clone); Equal(op.Capture(), restored.Capture()); Equal(0, clone.Calls.Count); Equal(1, clone.World.Casualties[2].Count);
        f.Life.Random.RequireChoicesConsumed(); clone.Life.Random.RequireChoicesConsumed();
    }
    private static void CasualtyCheckpointAdmission()
    {
        var f = new CasualtyFixture(); using var op = f.Stack(); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { initial with { Call = "" }, initial with { Loser = new(ushort.MaxValue) }, initial with { Current = 0 }, initial with { Ordinal = 1 },
            saved with { Phase = CombatCasualtyPhase.Completed }, saved with { Ordinal = 0 }, saved with { Stack = false }, saved with { Next = 0 },
            saved with { PresentationFailures = new([null!]) } })
        { Throws<ArgumentException>(() => f.Casualties.Restore(bad)); }
        f.State.KillCount++; Throws<ArgumentException>(() => f.Casualties.Restore(saved)); f.State.KillCount--;
        // An invalid raw link can be retained between losses; failure occurs when it is actually addressed.
        using var raw = f.Casualties.Restore(saved with { Current = ushort.MaxValue }); Throws<ArgumentOutOfRangeException>(() => raw.Resume());
        Equal(false, raw.CanCapture); Throws<InvalidOperationException>(() => raw.Capture());
        Throws<ArgumentNullException>(() => CombatCasualties.ValidateState(null!)); op.Dispose(); Equal(false, op.CanCapture);
        Throws<InvalidOperationException>(() => op.Capture());
        var nested = NestedCasualty(); using var pending = nested.Single(); pending.Resume(); var loss = pending.Capture();
        foreach (var bad in new[] { loss with { Loss = null }, loss with { Current = 1 }, loss with { Call = "wrong" }, loss with { Ordinal = 1 } })
        { Throws<ArgumentException>(() => nested.Casualties.Restore(bad)); }
        var events = new EventFixture(CargoFixture(4, 4, 4)); var eventFixture = new CasualtyFixture(events.Triggers, events.Data);
        eventFixture.Data.Unit(0).Owner = new(1); eventFixture.Data.Unit(0).Type = new(4); eventFixture.Data.Unit(0).Home = null;
        var entry = events.Text(); entry.Values.Trigger = EventTrigger.UnitKilled; entry.Values.UnitType = 4;
        entry.Values.WhoCiv = entry.Values.WhomCiv = -2; events.World.Events.Loaded = true;
        using var eventOp = eventFixture.Single(); Equal(true, eventOp.Resume() is ScenarioText); var eventState = eventOp.Capture();
        foreach (var bad in new[] { eventState with { Event = null }, eventState with { Death = null }, eventState with { Death = new(new(5), 2, 1) },
            eventState with { Event = eventState.Event! with { Call = "wrong" } } })
        { Throws<ArgumentException>(() => eventFixture.Casualties.Restore(bad)); }
        var noEvents = CloneCasualty(eventFixture, eventState); Throws<ArgumentException>(() => noEvents.Casualties.Restore(eventState));
        var broken = new CasualtyFixture(); broken.OnName = () => throw new InvalidOperationException("name failed"); using var failed = broken.Single();
        Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guard = new CasualtyFixture(); CombatCasualties.Operation? current = null;
        guard.OnRefresh = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guard.Single()) { current.Resume(); Equal(true, current.CanCapture); }
    }
}
