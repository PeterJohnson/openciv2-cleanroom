using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V01 §6, actual U01/C01 losses, V06 incidents and V01/V03 recreation. Authored continuation regressions.
    private static EliminationFixture CloneElimination(EliminationFixture original)
    {
        var copy = CloneRecreation(original.Data, original.Random);
        return new(data: copy.Data, random: copy.Random, initialize: false);
    }
    private static void EqualEliminationWorld(EliminationFixture expected, EliminationFixture actual)
    {
        Sequence(NativeWorldCodec.Encode(expected.World, expected.Data.Process), NativeWorldCodec.Encode(actual.World, actual.Data.Process));
        Equal(expected.Random.Capture(), actual.Random.Capture()); Sequence(expected.Order, actual.Order);
    }
    private static CityRemoval EliminationCities(EliminationFixture f) => new(f.World, f.Data.Rules, f.Data.Stacks, f.Loss,
        _ => f.Order.Add("city"));
    private static void EliminationCheckpointEntries()
    {
        for (int kind = 0; kind < 9; ++kind)
        {
            var f = new EliminationFixture(); var incident = new IncidentFixture(f.Random, f.Data);
            f.Data.AddCity(0, 1, new(20, 8)); f.World.Civilizations[1].CityCount = 1;
            f.Data.AddUnit(0, 1, 4, new(10, 8)); f.Data.AddUnit(1, 1, 4, new(10, 8));
            f.Data.Unit(0).Home = f.Data.Unit(1).Home = new(0);
            var cities = EliminationCities(f);
            using var op = kind switch
            {
                0 => f.Elimination.Begin(1, -1, "entry", incident.Incidents),
                1 => f.Elimination.BeginDelete(0, true, "entry", incident.Incidents),
                2 => f.Elimination.BeginDestroy(f.Loss, 0, "entry", incident.Incidents),
                3 => f.Elimination.BeginEraseStack(f.Loss, 0, "entry", incident.Incidents),
                4 => f.Elimination.BeginEraseCargo(f.Loss, 0, "entry", incident.Incidents),
                5 => f.Elimination.BeginRemoveCity(cities, 0, "entry", incident.Incidents),
                6 => f.Elimination.BeginSupportedLoss(cities, 0, 1, "entry", incident.Incidents),
                7 => f.Elimination.BeginEscape(0, -1, -1, "entry", incident.Incidents),
                _ => f.Elimination.BeginCaught(0, -1, "entry", incident.Incidents)
            };
            var saved = NativeEliminationRoundTrip(op.Capture()); var clone = CloneElimination(f); var other = new IncidentFixture(clone.Random, clone.Data, initialize: false);
            using var restored = clone.Elimination.Restore(saved, other.Incidents, clone.Loss, EliminationCities(clone));
            Equal(saved, restored.Capture()); EqualEliminationWorld(f, clone);
            Equal(null, op.Resume()); Equal(null, restored.Resume()); Equal(kind == 0 ? 0 : 1, op.Result); Equal(op.Result, restored.Result);
            EqualEliminationWorld(f, clone); Equal(op.Capture(), restored.Capture());
            using var terminal = clone.Elimination.Restore(restored.Capture(), other.Incidents, clone.Loss, EliminationCities(clone));
            Equal(null, terminal.Resume(1)); EqualEliminationWorld(f, clone); f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
            if (kind is 2 or 3 or 4 or 5 or 6) Throws<ArgumentException>(() => clone.Elimination.Restore(saved, other.Incidents));
        }
        var zero = new EliminationFixture(); var incidents = new IncidentFixture(zero.Random, zero.Data);
        zero.World.Globals.Multiplayer = GameMode.Tcp;
        using var barbarian = zero.Elimination.Begin(0, 99, "", incidents.Incidents);
        using var copy = zero.Elimination.Restore(barbarian.Capture(), incidents.Incidents);
        Equal(null, copy.Resume()); Equal(0, copy.Result); CivilizationElimination.ValidateState(copy.Capture());
    }
    private static void EliminationCheckpointPretext()
    {
        foreach (int reply in new[] { 0, 1, 2 })
        {
            var f = new EliminationFixture(); EliminationSpySetup(f, 4); var incidents = new IncidentFixture(f.Random, f.Data);
            using var op = f.Elimination.Begin(2, 3, "checkpoint", incidents.Incidents); var prompt = op.Resume();
            var saved = NativeEliminationRoundTrip(op.Capture()); Equal(2, saved.Frames.Count); Equal(prompt, op.Pending);
            Equal(1, f.Destructions.Count); f.Order.Clear();
            // Newly published units above the captured descending bound must not extend the scan.
            f.Data.AddUnit(2, 2, 4, new(24, 10));
            var clone = CloneElimination(f); var other = new IncidentFixture(clone.Random, clone.Data, initialize: false);
            using var restored = clone.Elimination.Restore(saved, other.Incidents);
            Equal(saved, restored.Capture()); Equal(prompt, restored.Pending); Equal(prompt, restored.Resume()); EqualEliminationWorld(f, clone);
            Equal(null, op.Resume(reply)); Equal(null, restored.Resume(reply)); Equal(0, restored.Result);
            Equal(true, clone.Data.Unit(2).Token.Occupied); Equal(false, clone.Data.Unit(0).Token.Occupied);
            Equal(0, clone.Destructions.Count); Equal(1, clone.World.Eliminations.Count); Equal("", clone.World.Multiplayer.Saved.Passwords[2]);
            EqualEliminationWorld(f, clone); Equal(op.Capture(), restored.Capture());
        }
    }
    private static void EliminationCheckpointNestedLoss()
    {
        foreach (bool sea in new[] { false, true })
        {
            var f = new EliminationFixture([EscapeChoice("nested/spy/1", 2, 0), IncidentChoice(0, call: "nested/spy/1/incident")]);
            var w = f.World; w.Globals.HumanPlayers = w.Globals.CivsAlive = CivilizationSet.Only(1).With(2);
            f.Data.Rules.Units[47] = f.Data.Rules.Units[47] with { Role = RuleRole.Settle };
            f.Data.AddUnit(0, 3, 4, new(20, 10)); f.Data.Unit(0).Flags.SpyMission = true; f.Data.Unit(0).Counter = 1;
            f.Data.AddUnit(1, 1, 47, new(22, 10)); f.Data.Unit(1).Flags.SpyMission = true; f.Data.Unit(1).Counter = 2;
            if (sea)
            {
                f.Data.Rules.Units[47] = f.Data.Rules.Units[47] with { Domain = RuleDomain.Sea, Capacity = 1 };
                w.Map.TileAt(new(22, 10)).Terrain = Terrain.Ocean;
                f.Data.AddUnit(2, 1, 4, new(22, 10)); f.Data.Unit(2).Orders = UnitOrder.Sleeping; f.Data.Unit(2).Carrier = new(1);
            }
            w.Civilizations[1].UnitsActive[47] = 1;
            DiplomaticRelations.Set(w, 3, 1, new() { Peace = true }); DiplomaticRelations.Set(w, 1, 2, new() { Peace = true });
            var incidents = new IncidentFixture(f.Random, f.Data); f.Recreate = c => Creation(f.Data, c, f.Random);
            using var op = f.Elimination.Begin(2, 3, "nested", incidents.Incidents); var first = op.Resume(); var saved = NativeEliminationRoundTrip(op.Capture());
            Equal(4, saved.Frames.Count); Equal(1, ((EspionagePretext)first!).Victim.Civilization); f.Order.Clear();
            var clone = CloneElimination(f); clone.Recreate = c => Creation(clone.Data, c, clone.Random);
            var other = new IncidentFixture(clone.Random, clone.Data, initialize: false);
            using var restored = clone.Elimination.Restore(saved, other.Incidents);
            Equal(first, restored.Pending); EqualEliminationWorld(f, clone);
            var second = op.Resume(1); Equal(second, restored.Resume(1)); Equal(2, ((EspionagePretext)second!).Victim.Civilization);
            Equal(false, w.Civilizations[1].Treaties[2].War); Equal(true, w.Civilizations[3].Treaties[1].War);
            Equal(op.Capture(), restored.Capture()); EqualEliminationWorld(f, clone);
            var next = NativeEliminationRoundTrip(restored.Capture()); restored.Dispose();
            using var resumedAgain = clone.Elimination.Restore(next, other.Incidents); Equal(second, resumedAgain.Pending);
            Equal(null, op.Resume(0)); Equal(null, resumedAgain.Resume(0)); Equal(1, resumedAgain.Result);
            EqualEliminationWorld(f, clone); Equal(false, clone.World.UnitDeletion.DestroyActive); Equal(2, clone.Restarts);
            f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        }
    }
    private static void EliminationCheckpointRecreation()
    {
        foreach (int reply in new[] { 0, 1 })
        {
            var f = new RestartGrantFixture(later: true, placement: true);
            var life = new EliminationFixture(data: f.Data, random: f.Random, initialize: false) { Recreate = _ => f.Create() };
            var incidents = new IncidentFixture(f.Random, f.Data, initialize: false);
            using var op = life.Elimination.Begin(2, -1, "grant", incidents.Incidents); op.Resume(); var saved = NativeEliminationRoundTrip(op.Capture());
            Equal(1, life.Restarts); f.Pending(op.Pending); life.Order.Clear();
            var cloneGrant = RestoreGrantFixture(f.Research);
            var clone = new EliminationFixture(data: cloneGrant.G.Data, random: cloneGrant.G.Random, initialize: false);
            var other = new IncidentFixture(clone.Random, clone.Data, initialize: false);
            CivilizationCreation Restore(CivilizationCreationState child)
            { using var factory = Creation(clone.Data, child.Civilization, clone.Random, grants: cloneGrant.Grants); return factory.Restore(child); }
            Throws<ArgumentException>(() => clone.Elimination.Restore(saved, other.Incidents));
            using var restored = clone.Elimination.Restore(saved, other.Incidents, restoreCreation: Restore);
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); Equal(0, clone.Restarts); Equal(0, cloneGrant.G.Acquisitions.Count);
            Equal(null, op.Resume(reply)); Equal(null, restored.Resume(reply)); Equal(1, restored.Result);
            EqualEliminationWorld(life, clone); Equal(op.Capture(), restored.Capture()); Equal(1, cloneGrant.G.Acquisitions.Count);
            Equal(0, clone.Restarts); Equal(1, clone.MapRefreshes); f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        }
        var data = CreationFixture(); data.World.Globals.Turn = 20; data.World.Globals.CivsAlive = CivilizationSet.Only(1).With(2).With(3);
        data.Process.Rules.Leaders[2].Color = 2; data.World.Map.TileAt(new(10, 8)).Terrain = Terrain.Ocean;
        var choices = CreationAttitudes(); CreationChoice(choices, "gender", 3, 1); CreationSiteChoices(choices, 2);
        choices[^2] = Choice.Create(new("F05.start-site.x", "create/site", 1), new SamplingLaw.PrimaryModulo(40), ChoiceCode.Primary(12));
        var random = CreationRandom(choices); var searchLife = new EliminationFixture(data: data, random: random, initialize: false);
        searchLife.Recreate = c => Creation(data, c, random); var searchIncidents = new IncidentFixture(random, data, initialize: false);
        using var search = searchLife.Elimination.Begin(2, -1, "search", searchIncidents.Incidents, 1);
        Equal(null, search.Resume()); Equal(null, search.Pending); var held = NativeEliminationRoundTrip(search.Capture());
        var searchClone = CloneElimination(searchLife); var cloneIncidents = new IncidentFixture(searchClone.Random, searchClone.Data, initialize: false);
        using var copy = searchClone.Elimination.Restore(held, cloneIncidents.Incidents, restoreCreation: child =>
        { using var factory = Creation(searchClone.Data, child.Civilization, searchClone.Random); return factory.Restore(child); });
        Equal(held, copy.Capture()); Equal(null, search.Resume()); Equal(null, copy.Resume()); Equal(1, copy.Result);
        EqualEliminationWorld(searchLife, searchClone); Equal(new MapPoint(12, 8), searchClone.Data.Unit(0).Position);
        Equal(0, searchClone.Restarts); random.RequireChoicesConsumed(); searchClone.Random.RequireChoicesConsumed();
    }
    private static void EliminationCheckpointContact()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new PlacementContactFixture(); var life = f.Contact.F.T.T.Damage.Lifecycle; life.Recreate = _ => f.Create();
            var incidents = f.Contact.F.T.T.Damage.Incidents.Incidents;
            var op = life.Elimination.Begin(2, -1, "contact", incidents);
            try
            {
                Equal(true, op.Resume() is LifecycleContact); var saved = NativeEliminationRoundTrip(op.Capture());
                if (restore)
                {
                    var before = NativeWorldCodec.Encode(f.World, f.Data.Process); int restarts = life.Restarts;
                    op.Dispose(); op = life.Elimination.Restore(saved, incidents, restoreCreation: child =>
                    { using var factory = f.Create(); return factory.Restore(child); });
                    Equal(saved, op.Capture()); Equal(restarts, life.Restarts); Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process));
                }
                Equal(null, op.Resume(1)); Equal(1, op.Result); Equal(1, life.Restarts); Equal(1, life.MapRefreshes); f.Consumed();
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
            }
            finally { op.Dispose(); }
        }
    }
    private static void EliminationCheckpointLossParents()
    {
        for (int kind = 0; kind < 6; ++kind)
        {
            var f = new RestartGrantFixture(); var life = new EliminationFixture(data: f.Data, random: f.Random, initialize: false) { Recreate = _ => f.Create() };
            var incidents = new IncidentFixture(f.Random, f.Data, initialize: false);
            f.Data.AddUnit(0, 2, 0, new(18, 8)); f.World.Civilizations[2].UnitsActive[0] = 1;
            f.Data.AddCity(1, 3, new(10, 8)); f.World.Civilizations[3].CityCount = 1; f.Data.Unit(0).Home = new(1);
            var cities = EliminationCities(life);
            using var op = kind switch
            {
                0 => life.Elimination.BeginDelete(0, true, "loss", incidents.Incidents),
                1 => life.Elimination.BeginDestroy(life.Loss, 0, "loss", incidents.Incidents),
                2 => life.Elimination.BeginEraseStack(life.Loss, 0, "loss", incidents.Incidents),
                3 => life.Elimination.BeginEraseCargo(life.Loss, 0, "loss", incidents.Incidents),
                4 => life.Elimination.BeginRemoveCity(cities, 1, "loss", incidents.Incidents),
                _ => life.Elimination.BeginSupportedLoss(cities, 1, 2, "loss", incidents.Incidents)
            };
            f.Pending(op.Resume()); var saved = NativeEliminationRoundTrip(op.Capture()); Equal(2, saved.Frames.Count);
            Equal(true, f.World.UnitDeletion.Active); Equal(true, f.World.Entities.Cities.Storage[1].Token.Occupied); life.Order.Clear();
            var grants = RestoreGrantFixture(f.Research); var clone = new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false);
            var other = new IncidentFixture(clone.Random, clone.Data, initialize: false);
            using var restored = clone.Elimination.Restore(saved, other.Incidents, clone.Loss, EliminationCities(clone), child =>
            { using var factory = Creation(clone.Data, child.Civilization, clone.Random, grants: grants.Grants); return factory.Restore(child); });
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); EqualEliminationWorld(life, clone);
            Equal(null, op.Resume(0)); Equal(null, restored.Resume(0)); Equal(1, restored.Result);
            EqualEliminationWorld(life, clone); Equal(op.Capture(), restored.Capture());
            Equal(kind != 4, clone.World.Entities.Cities.Storage[1].Token.Occupied);
            Equal(false, clone.World.UnitDeletion.Active || clone.World.UnitDeletion.CargoActive || clone.World.UnitDeletion.DestroyActive || clone.World.CityDeletionActive);
            Equal(0, clone.Restarts); f.Random.RequireChoicesConsumed(); clone.Random.RequireChoicesConsumed();
        }
    }
    private static void EliminationCheckpointValidation()
    {
        var f = new EliminationFixture(); EliminationSpySetup(f, 4); var incidents = new IncidentFixture(f.Random, f.Data);
        using var op = f.Elimination.Begin(2, 3, "validation", incidents.Incidents); op.Resume(); var saved = NativeEliminationRoundTrip(op.Capture());
        var root = (EliminationCheckFrame)saved.Frames[0]; var escape = (EliminationEscapeFrame)saved.Frames[1];
        foreach (var invalid in new[] { saved with { CandidateBudget = 0 }, saved with { Frames = new([]) }, saved with { Result = 1 },
            saved with { Frames = new([root]) }, saved with { Frames = new([root with { Next = 3 }, escape]) },
            saved with { Frames = new([root, escape with { Call = "changed" }]) },
            saved with { Frames = new([root, escape with { Completed = true }]) },
            saved with { Frames = new([root, escape with { Incident = null }]) } })
        { Throws<ArgumentException>(() => f.Elimination.Restore(invalid, incidents.Incidents)); }
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture()); Throws<ObjectDisposedException>(() => op.Resume());
        var broken = new RestartGrantFixture(); var life = new EliminationFixture(data: broken.Data, random: broken.Random, initialize: false) { Recreate = _ => broken.Create() };
        var badIncidents = new IncidentFixture(broken.Random, broken.Data, initialize: false);
        using var failed = life.Elimination.Begin(2, -1, "failure", badIncidents.Incidents); failed.Resume(); var pending = NativeEliminationRoundTrip(failed.Capture());
        Throws<ArgumentException>(() => life.Elimination.Restore(pending, badIncidents.Incidents, restoreCreation: _ => broken.Create()));
        broken.Research.FailRevolution = true; Throws<InvalidOperationException>(() => failed.Resume(1));
        Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture()); Throws<InvalidOperationException>(() => failed.Resume(0));
        Equal(0, life.MapRefreshes); Equal(1, life.Restarts);
    }
}
