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
    private static NuclearFixture CloneNuclear(NuclearFixture f)
    {
        var clone = new NuclearFixture(CloneElimination(f.Lifecycle))
        { FailAnimation = f.FailAnimation, FailNotice = f.FailNotice, FailRedraw = f.FailRedraw };
        if (f.Lifecycle.Recreate is not null) clone.Lifecycle.Recreate = owner => Creation(clone.Data, owner, clone.Lifecycle.Random);
        return clone;
    }
    private static void EqualNuclearWorld(NuclearFixture first, NuclearFixture second)
    {
        Sequence(NativeWorldCodec.Encode(first.World, first.Data.Process), NativeWorldCodec.Encode(second.World, second.Data.Process));
        Equal(first.Lifecycle.Random.Capture(), second.Lifecycle.Random.Capture());
    }
    // U07: entry, SDI/no-SDI, invalid centers, terrain draws and terminal snapshots over decoded worlds.
    private static void NuclearCheckpointEntryCompletion()
    {
        foreach (int variant in Enumerable.Range(0, 4))
        {
            var choices = variant == 3 ? new[] { BlastChoice("railroad", 0, 1), BlastChoice("mine", 0, 0), BlastChoice("irrigation", 0, 1), BlastChoice("pollution", 0, 1) }.ToList() : [];
            var f = new NuclearFixture(choices) { FailAnimation = variant == 3 };
            var target = variant == 2 ? new MapPoint(-2, 0) : new MapPoint(10, 10);
            if (variant < 2)
            { f.Data.AddCity(0, 2, target, 9); f.Data.AddUnit(0, 2, 4, target); BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.SdiDefense, true); }
            if (variant == 2) f.Data.AddUnit(0, 2, 4, new(0, 0));
            if (variant == 3) f.World.Map.TileAt(new(11, 9)).Terrain = Terrain.Grassland;
            using var op = f.Begin(target, variant != 1); var saved = op.Capture(); var clone = CloneNuclear(f);
            using var restored = clone.Nuclear.Restore(saved); Equal(saved, restored.Capture()); EqualNuclearWorld(f, clone);
            Equal(null, op.Resume()); Equal(null, restored.Resume()); Equal(variant == 0 ? 0 : 1, restored.Result);
            Equal(op.Capture(), restored.Capture()); EqualNuclearWorld(f, clone); Sequence(f.Notices, clone.Notices); Sequence(f.Redraws, clone.Redraws); Equal(f.Animations, clone.Animations);
            using var terminal = clone.Nuclear.Restore(restored.Capture()); terminal.Resume(1); EqualNuclearWorld(f, clone);
            Equal(restored.Capture(), terminal.Capture()); f.Lifecycle.Random.RequireChoicesConsumed(); clone.Lifecycle.Random.RequireChoicesConsumed();
        }
    }
    private static void NuclearCheckpointScanAndLoss()
    {
        foreach (int index in new[] { 0, 4, 8 })
        {
            var f = NuclearNestedFixture(); var center = new MapPoint(10, 10);
            var point = index == 8 ? center : MapNeighborhoods.Offset(f.World.Map.Geometry, center, MapNeighborhoods.Directions[index], true);
            f.Data.Stacks.Relocate(0, point, false); f.World.Diplomacy.SelectedPair = (1, 2); f.World.Diplomacy.Attitude = 25;
            using var op = f.Nuclear.Begin(2, center, true, "nuke"); var pending = op.Resume(); var saved = op.Capture();
            Equal(true, pending is EspionagePretext); Equal(index, saved.Index); Equal(125, f.World.Diplomacy.Attitude);
            Equal((sbyte)9, f.World.Entities.Cities.Storage[0].Size); Equal(false, f.Data.Unit(0).Token.Occupied);
            int laterIndex = index == 8 ? 0 : index + 1;
            var later = MapNeighborhoods.Offset(f.World.Map.Geometry, center, MapNeighborhoods.Directions[laterIndex], true);
            f.Data.AddUnit(5, 4, 4, later); f.World.Civilizations[4].CityCount = 1;
            f.World.Entities.Cities.Storage[0].Size = 11;
            // Installing SDI after interception has passed must not cancel the accepted action.
            BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.SdiDefense, true);
            var clone = CloneNuclear(f); using var restored = clone.Nuclear.Restore(saved);
            Equal(saved, restored.Capture()); Equal(pending, restored.Resume()); EqualNuclearWorld(f, clone); Equal(0, clone.Animations);
            op.Resume(0); restored.Resume(0); Equal(1, restored.Result); EqualNuclearWorld(f, clone); Equal(op.Capture(), restored.Capture());
            Equal(index == 8, clone.Data.Unit(5).Token.Occupied); Equal((sbyte)6, clone.World.Entities.Cities.Storage[0].Size);
            Equal(125, clone.World.Diplomacy.Attitude); Equal(index != 8, clone.World.Civilizations[4].Treaties[2].NuclearThreat);
            Equal(1, f.Animations); Equal(0, clone.Animations); Sequence(f.Redraws, clone.Redraws);
            f.Lifecycle.Random.RequireChoicesConsumed(); clone.Lifecycle.Random.RequireChoicesConsumed();
        }
    }
    private static void NuclearCheckpointRecreation()
    {
        var research = new RestartGrantFixture(later: true, placement: true);
        var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
        life.Data.AddUnit(0, 2, 0, new(0, 0)); life.World.Civilizations[2].UnitsActive[0] = 1;
        var f = new NuclearFixture(life); using var op = f.Nuclear.Begin(1, new(-2, 0), false, "recreate"); research.Pending(op.Resume());
        var saved = op.Capture(); Equal(NuclearPhase.Loss, saved.Phase); Equal(1, life.Restarts);
        var grants = RestoreGrantFixture(research.Research);
        var clone = new NuclearFixture(new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false));
        Throws<ArgumentException>(() => clone.Nuclear.Restore(saved));
        using var restored = clone.Nuclear.Restore(saved, child =>
        { using var factory = Creation(clone.Data, child.Civilization, clone.Lifecycle.Random, grants: grants.Grants); return factory.Restore(child); });
        Equal(saved, restored.Capture()); Equal(op.Pending, restored.Pending); EqualNuclearWorld(f, clone); Equal(0, clone.Lifecycle.Restarts);
        Equal(null, op.Resume(1)); Equal(null, restored.Resume(1)); Equal(1, restored.Result); EqualNuclearWorld(f, clone);
        Equal(op.Capture(), restored.Capture()); Equal(0, clone.Lifecycle.Restarts); Equal(1, clone.Lifecycle.MapRefreshes);
        f.Lifecycle.Random.RequireChoicesConsumed(); clone.Lifecycle.Random.RequireChoicesConsumed();
    }
    private static void NuclearCheckpointAdmission()
    {
        var f = NuclearNestedFixture(); using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var saved = op.Capture();
        foreach (var invalid in new[] { initial with { Attacker = 8 }, initial with { Call = "" }, initial with { Index = 1 }, initial with { First = 0 },
            initial with { Phase = NuclearPhase.Completed, Result = 1 }, saved with { Loss = null }, saved with { Index = 8 }, saved with { First = 1 },
            saved with { Phase = NuclearPhase.Initial }, saved with { Result = 1 }, saved with { PresentationFailures = new([null!]) } })
        { Throws<ArgumentException>(() => f.Nuclear.Restore(invalid)); }
        Throws<ArgumentNullException>(() => NuclearEffects.ValidateState(null!)); op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        var broken = new NuclearFixture(); broken.World.Globals.Multiplayer = GameMode.Tcp; using var failed = broken.Begin();
        Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture); Throws<InvalidOperationException>(() => failed.Capture());
        var guarded = new NuclearFixture(); NuclearEffects.Operation? current = null;
        guarded.OnAnimation = () => { Equal(false, current!.CanCapture); Throws<InvalidOperationException>(() => current.Capture()); Throws<InvalidOperationException>(() => current.Resume()); };
        using (current = guarded.Begin()) { current.Resume(); Equal(true, current.CanCapture); Equal(0, current.PresentationFailures.Count); }
    }
}
