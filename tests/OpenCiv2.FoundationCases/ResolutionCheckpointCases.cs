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
    private static ResolutionFixture CloneResolution(ResolutionFixture f, CombatResolutionState saved)
    {
        var life = CloneElimination(f.Life); life.Recreate = owner => Creation(life.Data, owner, life.Random);
        return new(life, CombatWorkspace.Restore(saved.Workspace)) { Fail = f.Fail };
    }
    private static void EqualResolutionWorld(ResolutionFixture first, ResolutionFixture second)
    {
        Sequence(NativeWorldCodec.Encode(first.World, first.Data.Process), NativeWorldCodec.Encode(second.World, second.Data.Process));
        Equal(first.Life.Random.Capture(), second.Life.Random.Capture()); Equal(first.State.Capture(), second.State.Capture());
    }
    private static void ResolutionCheckpointEntry()
    {
        foreach (int variant in Enumerable.Range(0, 4))
        {
            var f = new ResolutionFixture(); f.State.AnyViewer = f.State.Seen[1] = true; f.State.ExplosionKind = 46;
            if (variant == 1)
            {
                f.Data.Rules.Units[10] = f.Data.Rules.Units[10] with { Domain = RuleDomain.Sea, Capacity = 1 };
                f.Data.AddUnit(4, 1, 0, new(8, 10)); f.Data.Unit(4).Orders = UnitOrder.Sleeping; f.Data.Unit(4).Carrier = new(3);
            }
            if (variant == 2) f.Combat.City();
            if (variant == 3)
            { for (int i = 0; i < 3; ++i) f.Data.Unit(i).Owner = new(0); f.Data.Rules.Units[0] = f.Data.Rules.Units[0] with { Role = RuleRole.Diplomacy }; }
            using var op = f.Begin(variant != 1); var saved = op.Capture(); var clone = CloneResolution(f, saved);
            using var restored = clone.Resolution.Restore(saved); Equal(saved, restored.Capture()); EqualResolutionWorld(f, clone); Equal(0, clone.Calls.Count);
            while (!op.Completed) { Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualResolutionWorld(f, clone); }
            Equal(variant == 3, restored.Result!.Ransom); Sequence(f.Calls, clone.Calls); f.Life.Random.RequireChoicesConsumed(); clone.Life.Random.RequireChoicesConsumed();
            using var terminal = clone.Resolution.Restore(restored.Capture()); terminal.Resume(1); Equal(restored.Capture(), terminal.Capture()); EqualResolutionWorld(f, clone);
        }
    }
    private static void ResolutionCheckpointCasualties()
    {
        foreach (bool protect in new[] { false, true })
        {
            var f = new ResolutionFixture(); using var op = f.Begin(); Equal(null, op.Resume());
            Equal(CombatResolutionPhase.Casualties, op.Capture().Phase); Equal(1, f.State.KillCount);
            // This city was absent when stack scope was selected; the parent reads the cache after losses finish.
            var city = f.Combat.City(); f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(2); f.State.City = city;
            if (protect) BuildingQueries.SetBuilding(f.World, city, BuildingIds.CityWalls, true);
            var saved = op.Capture(); Equal(null, saved.City); var clone = CloneResolution(f, saved);
            using var restored = clone.Resolution.Restore(saved); Equal(saved, restored.Capture()); EqualResolutionWorld(f, clone); f.Calls.Clear();
            f.Complete(op); clone.Complete(restored); EqualResolutionWorld(f, clone); Equal(op.Capture(), restored.Capture()); Sequence(f.Calls, clone.Calls);
            Equal(3, clone.State.KillCount); Equal(city, restored.Result!.DefendingCity); Equal((sbyte)(protect ? 4 : 3), clone.World.Entities.Cities.At(city).Size);
            Equal(false, clone.Calls.Contains("promotion")); Equal(false, clone.Calls.Contains("sync"));
        }
        var nested = new ResolutionFixture(); nested.Data.Rules.Units[10] = nested.Data.Rules.Units[10] with { Role = RuleRole.Settle };
        nested.World.Civilizations[1].CityCount = 0; nested.World.Civilizations[1].UnitsActive[10] = 1;
        nested.Data.AddUnit(4, 3, 4, new(24, 10)); nested.Data.Unit(4).Flags.SpyMission = true; nested.Data.Unit(4).Counter = 1;
        nested.World.Civilizations[1].Treaties[3].Peace = true;
        using var loss = nested.Begin(false); var pending = loss.Resume(); Equal(true, pending is EspionagePretext);
        var held = loss.Capture(); var other = CloneResolution(nested, held); using var resumed = other.Resolution.Restore(held);
        Equal(pending, resumed.Resume()); EqualResolutionWorld(nested, other); nested.Calls.Clear();
        loss.Resume(0); resumed.Resume(0); nested.Complete(loss); other.Complete(resumed); EqualResolutionWorld(nested, other);
        Equal(loss.Capture(), resumed.Capture()); Equal(0, other.Calls.Count); Equal(true, other.State.ActiveUnitLost);
    }
    // Actual recreation grants suspend inside either supported-city loss or the subsequent owner check.
    private static void ResolutionCheckpointCityLifecycle()
    {
        foreach (bool removal in new[] { true, false })
        {
            var research = new RestartGrantFixture(owner: removal ? 3 : 2, later: true, placement: true);
            var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
            var point = new MapPoint(34, 20); var origin = new MapPoint(32, 20);
            life.Data.AddCity(1, 2, point, 1); life.World.Civilizations[2].CityCount = (short)(removal ? 2 : 1);
            if (removal) life.Data.AddCity(2, 2, new(38, 20));
            life.Data.AddUnit(0, 2, 4, point); life.Data.AddUnit(3, 1, 4, origin);
            life.World.Map.TileAt(origin).Terrain = Terrain.Grassland;
            if (removal)
            {
                life.Data.AddUnit(4, 3, 0, new(36, 18)); life.Data.Unit(4).Home = new(1);
                life.World.Civilizations[3].CityCount = 0; life.World.Civilizations[3].UnitsActive[0] = 1;
            }
            Equal(true, life.World.Map.Geometry.InBounds(point)); Equal(true, CityQueries.Nearest(life.World, new(10, 8)).Distance >= 16);
            var state = new CombatWorkspace { City = new(1), AggregateTreatyNotice = true };
            state.TreatyNotices[0] = state.TreatyNotices[1] = state.TreatyNotices[7] = true; state.AllyWarnings[1] = 2;
            var f = new ResolutionFixture(life, state);
            var prepared = new PreparedCombat(new(3), new(0), 1, 2, origin, point, 0, 0, 1, 1, false, false, false, false, null);
            using var op = f.Resolution.Begin(prepared, true, "resolution"); Equal(true, op.Resume() is ResearchGrantDecision.Government);
            Equal(removal ? CombatResolutionPhase.CityRemoval : CombatResolutionPhase.Elimination, op.Capture().Phase);
            Equal(removal, life.World.Entities.Cities.Storage[1].Token.Occupied); Equal((sbyte)0, life.World.Entities.Cities.Storage[1].Size);
            Equal(removal ? 0 : 1, f.Calls.Count(x => x == "neighbors")); Equal(true, state.TreatyNotices[1]);
            // The parent keeps city 1 after the cached city changes during its child.
            state.City = new(0); var saved = op.Capture(); var grants = RestoreGrantFixture(research.Research);
            foreach (var bad in new[] { saved with { City = null }, saved with { Lifecycle = null }, saved with { Call = "wrong" },
                saved with { AttackerWon = false }, saved with { Phase = removal ? CombatResolutionPhase.Elimination : CombatResolutionPhase.CityRemoval } })
            { Throws<ArgumentException>(() => f.Resolution.Restore(bad)); }
            var clone = new ResolutionFixture(new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false), CombatWorkspace.Restore(saved.Workspace));
            Throws<ArgumentException>(() => clone.Resolution.Restore(saved));
            using var restored = clone.Resolution.Restore(saved, child =>
            { using var factory = Creation(clone.Data, child.Civilization, clone.Life.Random, grants: grants.Grants); return factory.Restore(child); });
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); EqualResolutionWorld(f, clone); Equal(0, clone.Calls.Count);
            f.Calls.Clear(); Equal(null, op.Resume(1)); Equal(null, restored.Resume(1)); Equal(true, restored.Completed);
            EqualResolutionWorld(f, clone); Equal(op.Capture(), restored.Capture()); Sequence(f.Calls, clone.Calls);
            Equal(new CitySlot(1), restored.Result!.DefendingCity); Equal(new CitySlot(0), clone.State.City);
            Equal(false, clone.World.Entities.Cities.Storage[1].Token.Occupied); Equal(removal, clone.State.AggregateTreatyNotice);
            Equal(removal, clone.State.TreatyNotices[1]); Equal(true, clone.State.TreatyNotices[0]); Equal(2, clone.State.AllyWarnings[1]);
            Equal(removal ? 1 : 0, clone.Calls.Count(x => x == "neighbors")); Equal(0, clone.Life.Restarts);
            f.Life.Random.RequireChoicesConsumed(); clone.Life.Random.RequireChoicesConsumed();
        }
    }
    private static void ResolutionCheckpointEvents()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new ResolutionFixture(); var prepared = f.Prepare(); var events = new EventFixture(f.Data); f.UseEvents(events.Triggers);
            var entry = events.Library();
            // Shared scenario setup changes its own subjects; restore this fight's intended records afterward.
            for (int i = 2; i >= 0; --i) { f.Data.AddUnit(i, 2, 4, CargoPoint); }
            f.Data.AddUnit(3, 1, 10, new(8, 10));
            entry.Values.Trigger = EventTrigger.UnitKilled; entry.Values.UnitType = 4; entry.Values.WhoCiv = entry.Values.WhomCiv = -2;
            entry.Values.Actions.Text = entry.Values.Actions.JustOnce = true; entry.SetString(Event.TextBegin, new("Battle event")); f.World.Events.Loaded = true;
            var op = f.Resolution.Begin(prepared, true, "resolution"); Equal(true, op.Resume() is ResearchGrantDecision.Government);
            CombatResolution.Operation Replace(CombatResolution.Operation current)
            {
                var saved = current.Capture(); var pending = current.Pending; int calls = f.Calls.Count; var world = NativeWorldCodec.Encode(f.World, f.Data.Process);
                var random = f.Life.Random.Capture(); var eventRandom = events.Grant.G.Random.Capture(); current.Dispose();
                var next = f.Resolution.Restore(saved); Equal(saved, next.Capture()); Equal(pending, next.Pending); Equal(calls, f.Calls.Count);
                Sequence(world, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Life.Random.Capture()); Equal(eventRandom, events.Grant.G.Random.Capture()); return next;
            }
            if (restore) op = Replace(op);
            var text = op.Resume(0); Equal(true, text is ScenarioText); if (restore) op = Replace(op);
            using (op)
            {
                Equal(text, op.Resume()); op.Resume(0); f.Complete(op); events.Consumed();
                Equal(3, f.State.KillCount); Equal(1, events.Texts.Count); Equal(true, entry.Values.Actions.Consumed);
                var bytes = NativeWorldCodec.Encode(f.World, f.Data.Process); if (expected is null) expected = bytes; else Sequence(expected, bytes);
            }
        }
    }
    private static void ResolutionCheckpointAdmission()
    {
        var f = new ResolutionFixture(); using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { initial with { Call = "" }, initial with { Ransom = true }, initial with { City = new(0) },
            initial with { Phase = CombatResolutionPhase.Completed }, saved with { Casualties = null }, saved with { AttackerWon = false },
            saved with { Casualties = saved.Casualties! with { Opponent = new(0) } }, saved with { Call = "wrong" }, saved with { PresentationFailures = new([null!]) } })
        { Throws<ArgumentException>(() => f.Resolution.Restore(bad)); }
        f.State.KillCount++; Throws<ArgumentException>(() => f.Resolution.Restore(saved)); f.State.KillCount--;
        f.Complete(op); var terminal = op.Capture();
        Throws<ArgumentException>(() => f.Resolution.Restore(terminal with { Result = terminal.Result! with { Winner = 2 } }));
        Throws<ArgumentNullException>(() => CombatResolution.ValidateState(null!)); op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        var broken = new ResolutionFixture() { Fail = "sync" }; using var failed = broken.Begin(); Throws<InvalidOperationException>(() => failed.Resume());
        Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guard = new ResolutionFixture(); CombatResolution.Operation? current = null;
        guard.Observe = _ => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guard.Begin()) { guard.Complete(current); Equal(true, current.CanCapture); }
    }
}
