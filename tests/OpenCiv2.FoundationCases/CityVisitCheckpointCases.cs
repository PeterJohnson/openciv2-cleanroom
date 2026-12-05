using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static VisitFixture CloneVisit(VisitFixture f)
    {
        var life = CloneElimination(f.Data.Lifecycle);
        if (f.Data.Lifecycle.Recreate is not null) life.Recreate = c => Creation(life.Data, c, life.Random);
        return new(new CityDamageFixture(life)) { FailSound = f.FailSound, FailNotice = f.FailNotice };
    }
    private static void ClearVisitEffects(VisitFixture f)
    { f.Sounds = 0; f.Notices.Clear(); f.Data.Lifecycle.Order.Clear(); f.Data.Incidents.Notices.Clear(); f.Data.Incidents.WarNotices.Notices.Clear(); }
    private static void EqualVisit(VisitFixture f, VisitFixture clone)
    {
        EqualEliminationWorld(f.Data.Lifecycle, clone.Data.Lifecycle); Equal(f.Sounds, clone.Sounds); Sequence(f.Notices, clone.Notices);
        Sequence(f.Data.Incidents.Notices, clone.Data.Incidents.Notices); Sequence(f.Data.Incidents.WarNotices.Notices, clone.Data.Incidents.WarNotices.Notices);
    }
    private static void CompleteVisitPair(VisitFixture f, CityEspionageVisits.Operation op, VisitFixture clone, CityEspionageVisits.Operation restored)
    {
        for (int i = 0; i < 100 && !op.Completed; ++i)
        { Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualVisit(f, clone); }
        Equal(true, op.Completed && restored.Completed); Equal(op.Capture(), restored.Capture()); EqualVisit(f, clone);
        f.Data.Lifecycle.Random.RequireChoicesConsumed(); clone.Data.Lifecycle.Random.RequireChoicesConsumed();
    }
    // V06 §4 authored native-cloned continuation checks; no independent original-game observations.
    private static void CityVisitCheckpointEntry()
    {
        foreach (bool embassy in new[] { false, true })
            foreach (bool ai in new[] { false, true })
            {
                var f = new VisitFixture(); if (ai) f.World.Globals.HumanPlayers = CivilizationSet.Only(2);
                using var op = embassy ? f.Embassy() : f.Investigate(); var saved = op.Capture(); var clone = CloneVisit(f);
                using var restored = clone.Visits.Restore(saved); Equal(saved, restored.Capture()); EqualVisit(f, clone);
                Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualVisit(f, clone);
                if (!ai) { Equal(op.Resume(-1), restored.Resume(-1)); }
                CompleteVisitPair(f, op, clone, restored); Equal(!ai, clone.Units.Unit(0).Token.Occupied); Equal(!ai && !embassy, clone.Data.City.Flags.Investigated);
                var done = restored.Capture(); clone.Units.Unit(0).MovesUsed = 77; clone.Data.City.Name = "Changed after completion";
                var bytes = NativeWorldCodec.Encode(clone.World, clone.Units.Process); int notices = clone.Notices.Count;
                using var terminal = clone.Visits.Restore(done); Equal(null, terminal.Resume(0)); Equal(done, terminal.Capture());
                Sequence(bytes, NativeWorldCodec.Encode(clone.World, clone.Units.Process)); Equal(notices, clone.Notices.Count);
            }
        var fallback = new VisitFixture(); fallback.World.Civilizations[1].Treaties[2].Embassy = true;
        using var existing = fallback.Embassy(); var copy = CloneVisit(fallback); using var repeated = copy.Visits.Restore(existing.Capture());
        CompleteVisitPair(fallback, existing, copy, repeated); Equal(CityMission.Investigate, repeated.Fallback); Equal(0, copy.Sounds);
        using var completed = copy.Visits.Restore(repeated.Capture()); Equal(null, completed.Resume()); Equal(repeated.Capture(), completed.Capture());
    }
    private static void CityVisitCheckpointWindow()
    {
        foreach (bool embassy in new[] { false, true })
            foreach (bool investigated in new[] { false, true })
            {
                var f = new VisitFixture(); f.Units.Unit(0).MovesUsed = 255;
                using var op = embassy ? f.Embassy() : f.Investigate(); var window = op.Resume(); Equal(true, window is CityEspionageDecision.Visit);
                f.Units.Unit(0).Type = new(46); f.World.Globals.HumanPlayers = CivilizationSet.Only(2); f.World.Multiplayer.LocalHuman = 2;
                f.Data.City.Name = "Live city"; f.Data.City.Flags.Investigated = investigated; f.World.Civilizations[1].Treaties[2].Embassy = false;
                var saved = op.Capture(); ClearVisitEffects(f); var clone = CloneVisit(f); using var restored = clone.Visits.Restore(saved);
                Equal(saved, restored.Capture()); Equal(window, restored.Resume()); Equal("Birch", saved.Visit!.CityName); EqualVisit(f, clone);
                Equal(op.Resume(9), restored.Resume(9)); CompleteVisitPair(f, op, clone, restored);
                Equal(embassy || !investigated ? (byte)0 : (byte)255, clone.Units.Unit(0).MovesUsed); Equal(true, clone.Units.Unit(0).Token.Occupied);
                Equal(!embassy || investigated, clone.Data.City.Flags.Investigated); Equal(false, clone.World.Civilizations[1].Treaties[2].Embassy);
                Equal(0, clone.Sounds); Equal("Live city", clone.Notices.Single().CityName); Equal(new UnitType(47), clone.Notices.Single().InitialType);
            }
        foreach (bool embassy in new[] { false, true })
        {
            var f = new VisitFixture(embassy ? [] : [EscapeChoice("visit/escape", 4, 1)]); f.Units.Unit(0).Type = new(46);
            using var op = embassy ? f.Embassy() : f.Investigate(); op.Resume();
            f.Units.Unit(0).Type = new(47); f.Units.Unit(0).Flags.Veteran = true; f.Units.AddCity(1, 1, new(4, 4));
            var saved = op.Capture(); ClearVisitEffects(f); var clone = CloneVisit(f); using var restored = clone.Visits.Restore(saved);
            Equal(op.Resume(0), restored.Resume(0)); CompleteVisitPair(f, op, clone, restored);
            Equal(!embassy, clone.Units.Unit(0).Token.Occupied); Equal(!embassy, clone.Data.City.Flags.Investigated);
            if (!embassy) Equal(new MapPoint(4, 4), clone.Units.Unit(0).Position);
        }
    }
    private static void CityVisitCheckpointLoss()
    {
        foreach (bool embassy in new[] { false, true })
        {
            var f = new VisitFixture(CreationAttitudes()); f.Units.Unit(0).Type = new(46); f.Units.Rules.Units[46] = f.Units.Rules.Units[46] with { Role = RuleRole.Settle };
            f.World.Civilizations[1].UnitsActive[46] = 1; f.World.Civilizations[1].CityCount = 0;
            f.Units.AddUnit(1, 3, 4, new(14, 8)); f.Units.Unit(1).Flags.SpyMission = true; f.Units.Unit(1).Counter = 1;
            f.World.Civilizations[1].Treaties[3].Peace = true; f.World.Globals.Rules.NoRestart = true;
            f.Data.Lifecycle.Recreate = c => Creation(f.Units, c, f.Data.Lifecycle.Random);
            using var op = embassy ? f.Embassy() : f.Investigate(); op.Resume(); Equal(true, op.Resume(0) is CityEspionageDecision.Lifecycle);
            f.World.Globals.HumanPlayers = CivilizationSet.Only(2); f.Data.City.Name = "After loss"; f.Data.City.Owner = new(3); f.Units.Unit(0).MovesUsed = 77;
            var saved = op.Capture(); ClearVisitEffects(f); var clone = CloneVisit(f); using var restored = clone.Visits.Restore(saved);
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualVisit(f, clone);
            Equal(op.Resume(0), restored.Resume(0)); CompleteVisitPair(f, op, clone, restored);
            Equal((byte)77, clone.Units.Unit(0).MovesUsed); Equal(!embassy, clone.Data.City.Flags.Investigated);
            var notice = clone.Notices.Single(); Equal(2, notice.Victim); Equal("After loss", notice.CityName); Equal(new UnitType(46), notice.InitialType);
            Equal(0, clone.Sounds); Equal(false, clone.World.UnitDeletion.Active);
        }
    }
    private static void CityVisitCheckpointCargo()
    {
        foreach (bool embassy in new[] { false, true })
        {
            var research = new RestartGrantFixture(later: true, placement: true);
            var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
            var f = new VisitFixture(new CityDamageFixture(life));
            f.Units.Rules.Units[47] = f.Units.Rules.Units[0] with { Domain = RuleDomain.Sea, Role = RuleRole.Diplomacy, Capacity = 1 };
            f.Units.AddUnit(0, 2, 47, new(32, 20)); f.World.Map.TileAt(f.Units.Unit(0).Position).Terrain = Terrain.Ocean;
            f.Units.AddUnit(1, 2, 0, f.Units.Unit(0).Position); f.Units.Unit(1).Carrier = new(0); f.Units.Unit(1).Orders = UnitOrder.Sleeping;
            f.World.Civilizations[2].UnitsActive[0] = 1;
            var m = new CityMissionContext(0, new(0), 2, 1, new(47), true);
            using var op = embassy ? f.Visits.Embassy(m, "cargo") : f.Visits.Investigate(m, "cargo");
            Equal(true, op.Resume() is CityEspionageDecision.Lifecycle { Decision: ResearchGrantDecision.Government });
            Equal(false, op.Capture().Human); Equal(false, f.Data.City.Flags.Investigated);
            // The cargo's elimination check has also removed its owner's ship before recreation pauses.
            Equal(false, f.Units.Unit(0).Token.Occupied || f.Units.Unit(1).Token.Occupied);
            var saved = op.Capture(); var grants = RestoreGrantFixture(research.Research);
            var clone = new VisitFixture(new CityDamageFixture(new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false)));
            using var restored = clone.Visits.Restore(saved, child =>
            { using var factory = Creation(clone.Units, child.Civilization, clone.Data.Lifecycle.Random, grants: grants.Grants); return factory.Restore(child); });
            ClearVisitEffects(f); Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualVisit(f, clone);
            Equal(op.Resume(1), restored.Resume(1)); CompleteVisitPair(f, op, clone, restored);
            // U01 resumes its retained next slot after recreation; that slot now holds the first new Settler.
            Equal(false, clone.Units.Unit(0).Token.Occupied); Equal(true, clone.Units.Unit(1).Token.Occupied);
            Equal(false, clone.World.UnitDeletion.Active); Equal(false, clone.Data.City.Flags.Investigated); Equal(0, clone.Sounds);
            Equal(0, clone.Data.Lifecycle.Restarts); Equal(2, clone.Notices.Single().Actor);
        }
    }
    private static void CityVisitCheckpointRecreation()
    {
        foreach (int route in Enumerable.Range(0, 3))
        {
            var research = new RestartGrantFixture(later: true, placement: true);
            var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
            var f = new VisitFixture(new CityDamageFixture(life)); f.Units.AddUnit(0, 2, 0, new(32, 20)); f.World.Civilizations[2].UnitsActive[0] = 1;
            var m = new CityMissionContext(0, new(0), 2, 1, new(0), false);
            bool embassy = route != 1;
            if (route != 2) f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(2);
            using var op = embassy ? f.Visits.Embassy(m, "recreation") : f.Visits.Investigate(m, "recreation");
            if (route != 2)
            { Equal(true, op.Resume() is CityEspionageDecision.Visit); f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(4); op.Resume(0); }
            else op.Resume();
            Equal(true, op.Pending is CityEspionageDecision.Lifecycle { Decision: ResearchGrantDecision.Government });
            var saved = op.Capture(); var grants = RestoreGrantFixture(research.Research);
            var clone = new VisitFixture(new CityDamageFixture(new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false)));
            Throws<ArgumentException>(() => clone.Visits.Restore(saved));
            using var restored = clone.Visits.Restore(saved, child =>
            { using var factory = Creation(clone.Units, child.Civilization, clone.Data.Lifecycle.Random, grants: grants.Grants); return factory.Restore(child); });
            ClearVisitEffects(f); Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualVisit(f, clone);
            Equal(op.Resume(1), restored.Resume(1)); CompleteVisitPair(f, op, clone, restored);
            Equal(0, clone.Data.Lifecycle.Restarts); Equal(1, clone.Data.Lifecycle.MapRefreshes); Equal(0, clone.Sounds);
            Equal(route == 1, clone.Data.City.Flags.Investigated); Equal(2, clone.Notices.Single().Actor);
        }
    }
    private static void CityVisitCheckpointAdmission()
    {
        var f = new VisitFixture(); using var op = f.Embassy(); var initial = op.Capture();
        foreach (var bad in new[] { initial with { Mission = initial.Mission with { Unit = -1 } }, initial with { Mission = initial.Mission with { City = new(EntityLimits.Cities) } },
            initial with { Call = "" }, initial with { Human = true }, initial with { Fallback = CityMission.Investigate }, initial with { Phase = (CityEspionageVisitPhase)99 } })
            Throws<ArgumentException>(() => f.Visits.Restore(bad));
        op.Resume(); var visit = op.Capture();
        foreach (var bad in new[] { visit with { Human = false }, visit with { Visit = null }, visit with { Embassy = false },
            visit with { Visit = visit.Visit! with { Actor = 3 } }, visit with { Mission = visit.Mission with { City = new(1) } } })
            Throws<ArgumentException>(() => f.Visits.Restore(bad));
        op.Dispose(); Equal(false, op.CanCapture); Throws<ObjectDisposedException>(() => op.Resume()); Throws<InvalidOperationException>(() => op.Capture());
        var failed = new VisitFixture { FailSound = true }; using var fault = failed.Embassy(); Throws<InvalidOperationException>(() => fault.Resume());
        Equal(true, failed.World.Civilizations[1].Treaties[2].Embassy); Equal(false, fault.CanCapture); Throws<InvalidOperationException>(() => fault.Capture());
        Throws<InvalidOperationException>(() => fault.Resume());
        var callback = new VisitFixture(); callback.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); using var executing = callback.Embassy(); int observed = 0;
        callback.Observe = () => { ++observed; Equal(false, executing.CanCapture); Throws<InvalidOperationException>(() => executing.Capture()); Throws<InvalidOperationException>(() => executing.Resume()); };
        executing.Resume(); executing.Resume(0); Equal(2, observed); Equal(true, executing.CanCapture);
        Throws<ArgumentException>(() => callback.Visits.Restore(executing.Capture() with { Fallback = CityMission.Investigate }));
        var nested = new VisitFixture(); nested.Units.Unit(0).Type = new(46); nested.Units.Rules.Units[46] = nested.Units.Rules.Units[46] with { Role = RuleRole.Settle };
        nested.World.Civilizations[1].UnitsActive[46] = 1; nested.Units.AddUnit(1, 3, 4, new(14, 8)); nested.Units.Unit(1).Flags.SpyMission = true;
        nested.Units.Unit(1).Counter = 1; nested.World.Civilizations[1].Treaties[3].Peace = true;
        using var loss = nested.Embassy(); loss.Resume(); loss.Resume(0); var held = loss.Capture();
        foreach (var bad in new[] { held with { Loss = null }, held with { Human = false }, held with { Embassy = false }, held with { Call = "other" },
            held with { Mission = held.Mission with { IsSpy = true } }, held with { Mission = held.Mission with { Unit = 1 } } })
            Throws<ArgumentException>(() => nested.Visits.Restore(bad));
    }
}
