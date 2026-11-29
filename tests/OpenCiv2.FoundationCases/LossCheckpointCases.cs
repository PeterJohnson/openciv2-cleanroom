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
    // Authored U01 §6 / C01 deletion expectations. Checks execute the actual V01 owner.
    private sealed class LossCheckpointFixture : IUnitDeletionEffects, IUnitLossEffects, ISpyEscapeEffects, ICivilizationEliminationEffects
    {
        public RevelationFixture Data { get; }
        public GameState World => Data.World;
        public GameplayRandom Random { get; }
        public UnitDeletion Deletion { get; }
        public UnitLoss Loss { get; }
        public CityRemoval Cities { get; }
        public SpyEscape Escape { get; }
        public CivilizationElimination Elimination { get; }
        public List<string> Effects { get; } = [];
        public List<SpyNotice> SpyNotices { get; } = [];
        public bool FailRedraw, FailSpy;
        public LossCheckpointFixture(RevelationFixture? data = null, GameplayRandom? random = null)
        {
            Data = data ?? new();
            Random = random ?? new(512, "loss-checkpoint");
            Deletion = new(World, Data.Rules, new(1_000_000, 64), this);
            Loss = new(World, Data.Rules, Data.Stacks, new(World, Data.Rules, Data.Stacks), Deletion, this);
            Escape = new(World, Data.Rules, Data.Stacks, Loss, Random, this);
            Elimination = new(World, Data.Process.Rules, Deletion, Escape,
                _ => throw new InvalidOperationException("This fixture retains a city or the last human"), this);
            Cities = new(World, Data.Rules, Data.Stacks, Loss, target => Effects.Add("city:" + target.Slot.Value));
        }
        public LossCheckpointFixture Clone()
        {
            var saved = NativeWorldCodec.Decode(NativeWorldCodec.Encode(World, Data.Process));
            var random = new GameplayRandom(1, Random.Context); random.Restore(Random.Capture(), 100_000);
            return new(new(saved.Process, saved.World, initialize: false), random);
        }
        public void Check(CivilizationCheck check) => CheckCivilization(check.Owner, check.Killer);
        public void CheckCivilization(int owner, int killer) => Elimination.Check(owner, killer, "checkpoint/check");
        public void UnitRemoved(MapPoint point) => Effects.Add("removed:" + point);
        public void RefreshHomeCity(int city) => Effects.Add("home:" + city);
        public void SynchronizeDeletion(MapPoint point, CitySlot? home) => Effects.Add("sync:" + point + "/" + home);
        public void UnitsChangedAt(MapPoint point) => Effects.Add("changed:" + point);
        public void RedrawTile(MapPoint point) { Effects.Add("redraw:" + point); if (FailRedraw) throw new IOException("No view"); }
        public void SynchronizeLoss(MapPoint? point) => Effects.Add("sync-loss:" + point);
        public void Notice(SpyNotice notice)
        { SpyNotices.Add(notice); Effects.Add("spy:" + notice.Fate); if (FailSpy) throw new IOException("No spy view"); }
        public void Redraw(MapPoint point) => RedrawTile(point);
        public void Destroyed(CivilizationDestroyedNotice notice) => Effects.Add("destroyed:" + notice.Civilization);
        public void SpaceshipLost(SpaceshipLossNotice notice) => Effects.Add("spaceship");
        public void RedrawMaps() => Effects.Add("maps");
    }
    private static void SameLossCheckpoint(LossCheckpointFixture expected, LossCheckpointFixture actual)
    {
        BytesEqual(NativeWorldCodec.Encode(expected.World, expected.Data.Process), NativeWorldCodec.Encode(actual.World, actual.Data.Process));
        Equal(expected.Random.Capture(), actual.Random.Capture()); Sequence(expected.Effects, actual.Effects);
    }
    private static LossCheckpointFixture SettlerLossFixture(MapPoint point, RuleDomain domain = RuleDomain.Land)
    {
        var f = new LossCheckpointFixture();
        f.Data.Rules.Units[4] = f.Data.Rules.Units[0] with { Role = RuleRole.Settle, Domain = domain, Capacity = 2 };
        f.Data.AddUnit(1, 1, 0, point); f.Data.AddUnit(0, 1, 4, point);
        f.World.Civilizations[1].UnitsActive[4] = 1; f.World.Civilizations[1].UnitsActive[0] = 1;
        // The exact-type count triggers U01's check; V01 uses the actual city pool.
        f.Data.AddCity(0, 1, new(20, 8)); f.World.Civilizations[1].CityCount = 0;
        return f;
    }
    private static void DeletionCheckpointRestore()
    {
        foreach (bool notify in new[] { false, true })
        {
            var f = SettlerLossFixture(new(10, 8)); f.Data.Unit(0).Home = new(0);
            using var original = f.Deletion.BeginErase(0, notify);
            var initial = original.Capture(); Equal(UnitDeletionPhase.Initial, initial.Phase);
            using var initialCopy = f.Deletion.Restore(initial); Equal(initial, initialCopy.Capture());
            var check = original.Advance()!.Value; Equal(new CivilizationCheck(1, -1, 0), check);
            Equal(false, f.Data.Unit(0).Token.Occupied); Equal(true, f.World.UnitDeletion.Active);
            Equal(notify ? 2 : 0, f.Effects.Count); f.Effects.Clear();
            var clone = f.Clone(); var checkpoint = original.Capture();
            using var restored = clone.Deletion.Restore(checkpoint); Equal(check, restored.Pending!.Value);
            f.Check(check); clone.Check(check); original.Advance(); restored.Advance();
            Equal(true, original.Completed && restored.Completed); SameLossCheckpoint(f, clone);
            Equal(false, f.World.UnitDeletion.Active); Equal(0, f.Effects.Count);
            var completed = original.Capture(); Equal(UnitDeletionPhase.Completed, completed.Phase);
            using var terminal = clone.Deletion.Restore(completed); terminal.Advance(); SameLossCheckpoint(f, clone);
            Throws<ArgumentException>(() => UnitDeletion.ValidateState(checkpoint with { Check = check with { Unit = 1 } }));
            Throws<ArgumentException>(() => UnitDeletion.ValidateState(checkpoint with { Check = null }));
            Throws<ArgumentException>(() => UnitDeletion.ValidateState(initial with { Position = new(1, 1) }));
        }
        var last = SettlerLossFixture(new(10, 8)); last.World.Entities.Cities.Storage[0].Token = default;
        using var deletion = last.Deletion.BeginErase(0, true); var pending = deletion.Advance()!.Value;
        var target = last.Clone(); using var resumed = target.Deletion.Restore(deletion.Capture());
        last.Effects.Clear(); last.Check(pending); target.Check(pending);
        Equal(EndReason.Defeat, last.World.PendingEndReason); Equal(false, last.Data.Unit(1).Token.Occupied);
        deletion.Advance(); resumed.Advance(); SameLossCheckpoint(last, target);
    }
    private static void UnitLossCheckpointRestore()
    {
        foreach (var kind in Enum.GetValues<UnitLossKind>()) foreach (int location in new[] { 0, 1, 2, 3 })
        {
            var point = location switch { 2 => new MapPoint(-400, 17), 3 => new(-700, -2), _ => new(10, 8) };
            var f = SettlerLossFixture(point, location == 0 ? RuleDomain.Land : RuleDomain.Sea);
            if (location == 1) f.World.Map.TileAt(point).Terrain = Terrain.Ocean;
            UnitLoss.Operation Begin(LossCheckpointFixture fixture) => kind switch
            {
                UnitLossKind.Stack => fixture.Loss.BeginEraseStack(0, true),
                UnitLossKind.Cargo => fixture.Loss.BeginEraseWithCargo(0, true),
                _ => fixture.Loss.BeginDestroyAndRedraw(0, true)
            };
            using var original = Begin(f); var initial = original.Capture();
            using var initialCopy = f.Loss.Restore(initial); Equal(initial, initialCopy.Capture());
            var check = original.Advance()!.Value; f.Effects.Clear();
            var saved = original.Capture(); var clone = f.Clone(); using var restored = clone.Loss.Restore(saved);
            Equal(check, restored.Pending!.Value); Equal(saved, restored.Capture());
            f.Check(check); clone.Check(check);
            Equal(null, original.Advance()); Equal(null, restored.Advance());
            Equal(true, original.Completed && restored.Completed); SameLossCheckpoint(f, clone);
            Equal(kind != UnitLossKind.Stack && location == 0, f.Data.Unit(1).Token.Occupied);
            Equal(false, f.World.UnitDeletion.Active || f.World.UnitDeletion.CargoActive || f.World.UnitDeletion.DestroyActive);
            Equal(location is 1 or 3 && kind != UnitLossKind.Stack, f.Effects.Any(e => e.StartsWith("changed:")));
            Equal(kind == UnitLossKind.Destroy && location < 2, f.Effects.Any(e => e.StartsWith("redraw:")));
            Equal(original.Capture(), restored.Capture());
            Throws<ArgumentException>(() => UnitLoss.ValidateState(saved with { Kind = (UnitLossKind)99 }));
            Throws<ArgumentException>(() => UnitLoss.ValidateState(saved with { Child = null, Deletion = null }));
            Throws<ArgumentException>(() => UnitLoss.ValidateState(initial with { AtSea = true }));
            Throws<ArgumentException>(() => UnitLoss.ValidateState(saved with { Slot = -1 }));
            if (saved.Phase is UnitLossPhase.CargoDeletion or UnitLossPhase.DestroyCargo)
                Throws<ArgumentException>(() => UnitLoss.ValidateState(saved with { Position = new(99, 99) }));
            if (saved.Child is { } nested)
                Throws<ArgumentException>(() => UnitLoss.ValidateState(saved with { Child = nested with { Sync = true } }));
        }
    }
    private static void CityRemovalCheckpointRestore()
    {
        foreach (bool delete in new[] { false, true })
        {
            var f = SettlerLossFixture(new(10, 8));
            f.Data.AddCity(1, 3, new(14, 8)); f.World.Civilizations[3].CityCount = 1;
            f.Data.Unit(0).Home = new(1); f.Data.Unit(1).Home = new(1);
            f.Data.AddUnit(2, 2, 0, new(18, 8)); f.Data.Unit(2).Home = new(1);
            using var original = delete ? f.Cities.BeginDelete(1) : f.Cities.BeginSupportedUnits(1, 1);
            var check = original.Advance()!.Value;
            Equal(true, f.World.Entities.Cities.Storage[1].Token.Occupied);
            Equal((short)(delete ? 0 : 1), f.World.Civilizations[3].CityCount);
            var checkpoint = original.Capture(); f.Effects.Clear(); var clone = f.Clone();
            using var restored = clone.Cities.Restore(checkpoint); Equal(checkpoint, restored.Capture());
            foreach (var fixture in new[] { f, clone })
            {
                fixture.Check(check);
            }
            Equal(null, original.Advance()); Equal(null, restored.Advance()); SameLossCheckpoint(f, clone);
            Equal(false, f.Data.Unit(1).Token.Occupied); Equal(!delete, f.World.Entities.Cities.Storage[1].Token.Occupied);
            Equal(!delete, f.Data.Unit(2).Token.Occupied);
            Equal(false, f.World.CityDeletionActive); Equal(delete ? 1 : 0, f.Effects.Count(e => e == "city:1"));
            Equal(true, original.Completed && restored.Completed);
            using var done = clone.Cities.Restore(original.Capture()); done.Advance(); SameLossCheckpoint(f, clone);
            Throws<ArgumentException>(() => CityRemoval.ValidateState(checkpoint with { Unit = checkpoint.Unit + 1 }));
            Throws<ArgumentException>(() => CityRemoval.ValidateState(checkpoint with { Loss = null }));
            if (delete) Throws<ArgumentException>(() => CityRemoval.ValidateState(checkpoint with { Target = null }));
        }
    }
    private static void LossCheckpointFailures()
    {
        var f = SettlerLossFixture(new(10, 8)); using var operation = f.Loss.BeginDestroyAndRedraw(0, false);
        var check = operation.Advance()!.Value; var checkpoint = operation.Capture(); f.Check(check); f.FailRedraw = true;
        Throws<IOException>(() => operation.Advance()); Equal(false, operation.CanCapture);
        Throws<InvalidOperationException>(() => operation.Capture()); Throws<InvalidOperationException>(() => operation.Advance());
        Equal(false, f.Data.Unit(0).Token.Occupied); Equal(true, f.World.UnitDeletion.DestroyActive);
        using var disposed = f.Loss.Restore(checkpoint); disposed.Dispose(); Equal(false, disposed.CanCapture);
        Throws<ObjectDisposedException>(() => disposed.Advance());
        var invalid = new UnitDeletionCheckpoint(EntityLimits.Units, true);
        Throws<ArgumentException>(() => UnitDeletion.ValidateState(invalid));
        Throws<ArgumentException>(() => CityRemoval.ValidateState(new(0, true, 1)));
        Throws<ArgumentException>(() => UnitLoss.ValidateState(new(UnitLossKind.Cargo, -1, true)));
    }
}
