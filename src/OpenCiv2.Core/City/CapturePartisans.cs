using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

/// <summary>The retained last creation can be null after a later allocation failure.</summary>
public sealed record CapturePartisansNotice(int NewOwner, int OldOwner, string Adjective, string CityName, UnitSlot? LastCreation);
public interface ICapturePartisansEffects
{
    void InfantrySound();
    void Redraw(MapPoint point);
    void Notice(CapturePartisansNotice notice);
}

/// <summary>C09 local partisan helper. The parent owns survival/technology/government admission.</summary>
public sealed partial class CapturePartisans(GameState world, RuleState ruleState, UnitCreation creation, GameplayRandom random,
    ICapturePartisansEffects effects)
{
    private RuleTables rules => ruleState.Definitions;
    private GameState World => world;

    /// <summary>Compatibility entry for an explicitly synchronous U01 composition.</summary>
    public int Create(CitySlot city, int newOwner, int oldOwner, MapPoint center, int mode, string originalName, string call)
    {
        using var operation = new Operation(this, city, newOwner, oldOwner, center, mode, originalName, call, false);
        while (operation.Result is null)
        {
            if (operation.Resume() is not null)
            { throw new InvalidOperationException("Synchronous partisan creation cannot answer contact decisions"); }
        }
        return operation.Result.Value;
    }

    /// <summary>Retains each U01 creation through actual W03/V04 contact before fortification,
    /// veteran sampling, visibility, later placement attempts and the final partisan notice.</summary>
    public Operation Begin(CitySlot city, int newOwner, int oldOwner, MapPoint center, int mode, string originalName, string call) =>
        new(this, city, newOwner, oldOwner, center, mode, originalName, call, true);

    public sealed partial class Operation : IDisposable
    {
        private readonly CapturePartisans parent;
        private readonly CitySlot city;
        private readonly int newOwner, oldOwner, mode;
        private readonly MapPoint center;
        private readonly string originalName, call;
        private readonly List<Exception> failures = [];
        private UnitCreation.Operation? child;
        private bool started, faulted, disposed, advancing;
        private int count, threshold, attempt, made;
        private MapPoint best;
        private UnitSlot? lastCreation;
        internal bool Retained { get; }
        public int? Result { get; private set; }
        public DiplomaticContactDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(CapturePartisans parent, CitySlot city, int newOwner, int oldOwner,
            MapPoint center, int mode, string originalName, string call, bool retained)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.city = city;
            this.newOwner = newOwner;
            this.oldOwner = oldOwner;
            this.center = center;
            this.mode = mode;
            this.originalName = originalName;
            this.call = call;
            Retained = retained;
        }
        internal void Present(Action action)
        {
            if (!Retained)
            { action(); return; }
            try
            { action(); }
            catch (Exception error) { failures.Add(error); }
        }
        public DiplomaticContactDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("Failed or executing partisan creation cannot resume"); }
            if (Result is not null)
            { return null; }
            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                answer = Pending is null ? null : answer;
                Pending = null;
                if (!started)
                {
                    (count, threshold) = parent.Parameters(city, newOwner, oldOwner, mode);
                    started = true;
                }
                while (attempt < count)
                {
                    if (child is null)
                    {
                        if (parent.Site(center) is not { } site)
                        { ++attempt; continue; }
                        best = site;
                        if (Retained)
                        { child = parent.BeginCreation(oldOwner, best, call + "/attempt/" + attempt); }
                        else
                        { lastCreation = parent.Create(oldOwner, best); }
                    }
                    if (child is not null)
                    {
                        var pending = child.Resume(answer);
                        answer = null;
                        if (!child.Completed)
                        { return Pending = pending; }
                        failures.AddRange(child.PresentationFailures);
                        lastCreation = child.Result;
                        child.Dispose();
                        child = null;
                    }
                    if (lastCreation is { } slot)
                    { parent.FinishCreation(this, slot, newOwner, oldOwner, best, threshold, call, attempt, ref made); }
                    ++attempt;
                }
                parent.Notice(newOwner, oldOwner, originalName, lastCreation, made);
                Result = made;
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { disposed = true; child?.Dispose(); }
    }

    private (int Count, int Threshold) Parameters(CitySlot city, int newOwner, int oldOwner, int mode)
    {
        bool Knows(int owner, int advance) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, advance);
        int government = Math.Abs((byte)world.Civilizations[oldOwner].Government - (byte)world.Civilizations[newOwner].Government);
        int rank = Math.Abs(world.Globals.PowerRank[oldOwner] - world.Globals.PowerRank[newOwner]);
        int count = unchecked((world.Entities.Cities.At(city).Size + 5) / 8 * (government + rank + 1)) / 2;
        if (mode != 0)
        { count /= 2; }
        if (!Knows(oldOwner, AdvanceIds.Conscription))
        { --count; }
        if (!Knows(oldOwner, AdvanceIds.GuerrillaWarfare))
        {
            if (!Knows(oldOwner, AdvanceIds.Communism))
            { count = 0; }
            if (!Knows(oldOwner, AdvanceIds.Gunpowder))
            { count = 0; }
        }
        else if (!Knows(newOwner, AdvanceIds.GuerrillaWarfare))
        { count = unchecked(count * 2); }
        else
        { ++count; }
        int threshold = Math.Max(0, world.Civilizations[newOwner].Reputation - 4
            + (world.Civilizations[oldOwner].Treaties[newOwner].Vendetta ? 2 : 0));
        return (count, threshold);
    }
    private MapPoint? Site(MapPoint center)
    {
        int bestScore = 0;
        MapPoint best = default;
        for (int i = 0; i < 20; ++i)
        {
            var point = MapNeighborhoods.Offset(world.Map.Geometry, center, MapNeighborhoods.City[i], world.Globals.Rules.FlatWorld);
            if (!world.Map.Geometry.InBounds(point) || world.Map.TileAt(point).Ocean || world.Map.CityOrUnitOwner(point) is not null)
            { continue; }
            int score = 2 * unchecked((sbyte)rules.Terrain[(int)world.Map.TileAt(point).Terrain].DefenseFactor);
            if ((world.Map.TileAt(point).Features & MapFeatures.Road) != 0)
            { ++score; }
            if ((world.Map.TileAt(point).Features & MapFeatures.Railroad) != 0)
            { ++score; }
            if ((world.Map.TileAt(point).Features & (MapFeatures.Fortification | MapFeatures.CitySite)) == MapFeatures.Fortification)
            { score *= 2; }
            if (score > bestScore)
            { bestScore = score; best = point; }
        }
        return bestScore == 0 ? null : best;
    }
    private UnitCreation.Operation BeginCreation(int owner, MapPoint point, string call) =>
        creation.Begin(new(UnitTypeIds.Partisans), new((byte)owner), point, call);
    private UnitSlot? Create(int owner, MapPoint point) => creation.Create(new(UnitTypeIds.Partisans), new((byte)owner), point);
    private UnitCreation.Operation RestoreCreation(UnitCreationState saved) => creation.Restore(saved);
    private void FinishCreation(Operation operation, UnitSlot slot, int newOwner, int oldOwner, MapPoint best,
        int threshold, string call, int attempt, ref int made)
    {
        if (made == 0)
        {
            if (world.Multiplayer.LocalHuman == newOwner || world.Multiplayer.LocalHuman == oldOwner)
            { operation.Present(effects.InfantrySound); }
            world.NetworkDecisions?.PartisanSound(newOwner, oldOwner);
        }
        ++made;
        ref var unit = ref world.Entities.Units.At(slot);
        unit.Orders = UnitOrder.Fortified;
        if (threshold > 0 && random.PrimaryModulo(new ChoiceKey("C09.partisans.veteran", call, attempt), threshold + 1) != 0)
        { unit.Flags.Veteran = true; }
        MapKnowledge.MarkUnitSeen(world, slot, newOwner);
        operation.Present(() => effects.Redraw(best));
    }
    private void Notice(int newOwner, int oldOwner, string originalName, UnitSlot? lastCreation, int made)
    {
        if (made == 0 || world.Multiplayer.Saved.AutoplayActive ||
            !(world.Globals.HumanPlayers.Contains(newOwner) || world.Globals.HumanPlayers.Contains(oldOwner)))
        { return; }
        var notice = new CapturePartisansNotice(newOwner, oldOwner, CivilizationText.Adjective(world, ruleState, oldOwner), originalName, lastCreation);
        if (world.Multiplayer.LocalHuman == newOwner || world.Multiplayer.LocalHuman == oldOwner)
        { effects.Notice(notice); }
        if (world.Multiplayer.LocalHuman != oldOwner && world.Globals.HumanPlayers.Contains(oldOwner))
        { world.NetworkDecisions?.PartisanNotice(notice); }
    }
}
