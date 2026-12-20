using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

public sealed record PalaceEscapeChoice(int Owner, CitySlot Destination, string CityName, string Adjective, int Cost);
public enum CaptureNoticeKind { Incited, PalaceEscape, AbandonedWonder, StillOneWonder, StillWonders, CapturedWonder, LostWonder, Capture, WinnerAlly, LoserAlly, General }
/// <summary>Semantic local presentation. City can be absent after population loss; it must not be dereferenced then.
/// NumericArgument retains the caller's text number on ally/general notices.</summary>
public sealed record CaptureNotice(CaptureNoticeKind Kind, CitySlot? City, int NewOwner, int OldOwner, int Viewer,
    string CityName, string WinnerName, string LoserName, int NumericArgument, bool Restored,
    int? Improvement = null, string? ImprovementName = null, bool ScopedWonder = false);
public interface ICityCaptureEffects
{
    void Notice(CaptureNotice notice);
    void SpaceshipLost(SpaceshipLossNotice notice);
    void EnsureVisible(MapPoint point, int owner);
    void Redraw(MapPoint point);
    void RedrawStatus();
    void BarracksSound();
}
public abstract record CityCaptureDecision
{
    public sealed record Goal(ResearchGoalDecision Decision) : CityCaptureDecision;
    public sealed record Palace(PalaceEscapeChoice Choice) : CityCaptureDecision;
    public sealed record Lifecycle(LifecycleDecision Decision) : CityCaptureDecision;
    public sealed record Technology(CapturedTechnologyChoice Choice) : CityCaptureDecision;
    public sealed record Grant(ResearchGrantDecision Decision) : CityCaptureDecision;
    public sealed record Window(CaptureCityVisit Request) : CityCaptureDecision;
}
public sealed record CityCaptureServices(DiplomaticWar War, CivilWar CivilWar, CapturePopulationLoss Population,
    CaptureProduction Production, CapturePartisans Partisans, CapturedTechnology Technology,
    CivilizationElimination Lifecycle, EspionageIncidents Incidents, ProductionOrders Orders, WonderEffects Wonders,
    SharedGoals Goals);

/// <summary>C09 ordered local capture parent. Actual children own gameplay; the required CityTaken dispatcher
/// owns S02 matching/actions when events are loaded. Admission belongs to movement/mission callers.</summary>
public sealed partial class CityCapture(GameState world, RuleState ruleState, StackOperations stacks, GameplayRandom random,
    CityCaptureServices services, Action<CitySlot, int, int> cityTaken, ICityCaptureEffects effects)
{
    private readonly ScenarioTriggers? retainedEvents;
    private RuleTables rules => ruleState.Definitions;
    public CityCapture(GameState world, RuleState ruleState, StackOperations stacks, GameplayRandom random,
        CityCaptureServices services, ScenarioTriggers events, ICityCaptureEffects effects)
        : this(world, ruleState, stacks, random, services,
            (_, _, _) => throw new InvalidOperationException("Retained scenario events require their continuation"), effects)
    { retainedEvents = events; }
    private GameState World => world;
    private bool Human(int owner) => world.Globals.HumanPlayers.Contains(owner);
    private bool Autoplay => world.Multiplayer.Saved.AutoplayActive;
    private int Local => world.Multiplayer.LocalHuman;
    private bool Wonder(int owner, int wonder) => BuildingQueries.HasWonder(world, rules, owner, wonder);
    private bool Facility(CitySlot city, int building) => BuildingQueries.HasBuilding(world, city, building);
    private ref State.City City(CitySlot slot) => ref world.Entities.Cities.At(slot);

    /// <param name="numericArgument">The caller's retained presentation number; ally/general announcements
    /// do not overwrite it with plunder. Palace/wonder notices can replace it along the way.</param>
    public Operation Begin(CitySlot city, int newOwner, int mode, int numericArgument, string call) =>
        new(this, city, newOwner, mode, numericArgument, call);
    public Operation BeginIncited(CitySlot city, int newOwner, int reason, int numericArgument, string call) =>
        new(this, city, newOwner, reason, numericArgument, call, true);

    private CityCaptureServices Services => services;
    private void DispatchTaken(CitySlot city, int n, int o) => cityTaken(city, n, o);

    private Func<bool>? BeginIncitement(int n, MapPoint center)
    {
        world.NetworkDecisions?.BeginTileBatch();
        foreach (var offset in MapNeighborhoods.City)
        {
            var point = MapNeighborhoods.Offset(world.Map.Geometry, center, offset, world.Globals.Rules.FlatWorld);
            if (world.Map.Geometry.InBounds(point))
            { MapKnowledge.Explore(world, n, point); MapKnowledge.Remember(world, n, point); }
        }
        return world.NetworkDecisions?.EndTileBatch();
    }

    private void FinishIncitement(Operation op, CitySlot city, int n, int o, MapPoint center)
    {
        if (!Autoplay && (Human(n) || Human(unchecked((byte)o)) || world.Civilizations[Local].Treaties[n].Embassy
            || Wonder(Local, WonderIds.UnitedNations) || Wonder(Local, WonderIds.MarcoPolo)
            || world.Civilizations[Local].Treaties[o].Embassy || Wonder(Local, WonderIds.UnitedNations)
            || Wonder(Local, WonderIds.MarcoPolo) || world.Globals.RevealMap != 0))
        {
            if (world.Globals.RevealMap != 0 || City(city).KnownTo.Contains(Local) || City(city).Owner.Value == Local)
            { effects.EnsureVisible(City(city).Position, unchecked((sbyte)City(city).Owner.Value)); }
            var notice = Notice(op, CaptureNoticeKind.Incited, city, n, o, Local) with
            { CityName = City(city).Name, WinnerName = CivilizationText.Adjective(world, ruleState, n), LoserName = CivilizationText.Plural(world, ruleState, o) };
            effects.Notice(notice);
            if (Human(o))
            { world.NetworkDecisions?.CaptureNotice(notice with { Viewer = o }, center); }
        }
        for (int i = world.Entities.Units.End - 1; i >= 0; --i)
        {
            ref var unit = ref world.Entities.Units.Storage[i];
            if (!unit.Token.Occupied || unchecked((sbyte)unit.Owner.Value) != o)
            { continue; }
            int distance = world.Map.Geometry.WeightedDistance(unit.Position, center, world.Globals.Rules.FlatWorld);
            if (distance >= 2 || distance != 0 && world.Map.CityOwner(unit.Position) is not null)
            { continue; }
            unchecked
            { --world.Civilizations[o].UnitsActive[unit.Type.Value]; ++world.Civilizations[n].UnitsActive[unit.Type.Value]; }
            unit.Owner = new((byte)n);
            unit.Home = new(unchecked((byte)city.Value));
            unit.MovesUsed = 0;
            if (unit.Orders is not (UnitOrder.Fortifying or UnitOrder.Fortified))
            { unit.Orders = UnitOrder.None; }
            if (world.NetworkMovement is { } network)
            { network.ChangeOwner(unit.Position, n); }
            else
            { world.Map.TileAt(unit.Position).Owner = (byte)n; }
            if (distance != 0)
            { effects.Redraw(unit.Position); }
        }
    }

    private bool Prefix(Operation op, CitySlot originalCity, int n, int o)
    {
        op.Restored = unchecked((sbyte)City(originalCity).Founder.Value) == n;
        op.Name = City(originalCity).Name;
        if (Human(n) || Human(o))
        {
            if (!world.Civilizations[o].SpaceshipFlags.Launched && !world.Civilizations[n].SpaceshipFlags.Launched
                || world.Globals.Difficulty < Difficulty.Prince)
            {
                DiplomaticRelations.Set(world, n, o, new() { Incident = true });
                if (Human(n) && world.Civilizations[n].Government == Government.Democracy && world.Globals.PowerRank[n] == 7)
                { world.Civilizations[o].Treaties[n].CityCaptured = true; }
                else if (Human(n) && world.Globals.PowerRank[o] < world.Globals.PowerRank[n])
                {
                    int count = 0;
                    for (int i = 0; i < world.Entities.Cities.End; ++i)
                    {
                        ref var candidate = ref world.Entities.Cities.Storage[i];
                        if (i != originalCity.Value && candidate.Token.Occupied && unchecked((sbyte)candidate.Founder.Value) == o
                            && unchecked((sbyte)candidate.Owner.Value) == n)
                        { ++count; }
                    }
                    if (count > 1 && count % 2 == 0)
                    { world.Civilizations[o].Treaties[n].CityCaptured = true; }
                }
            }
        }
        DiplomaticRelations.Clear(world, n, o, new() { Aggressor = true });
        if (!Human(o) && City(originalCity).Size > 14 && !op.Restored)
        { world.Civilizations[o].Treaties[n].Vendetta = true; }
        return !Human(o) && Facility(originalCity, BuildingIds.Palace) && world.Civilizations[o].CityCount > 4
            && world.Globals.PowerRank[Human(n) ? n : world.Globals.WorstHumanRank] < world.Globals.PowerRank[o];
    }
    private CitySlot? Replacement(CitySlot city, int oldOwner)
    {
        City(city).Owner = new(byte.MaxValue);
        var result = CityCaptureQueries.CentralCity(world, oldOwner);
        City(city).Owner = new((byte)oldOwner);
        return result;
    }
    private int CompleteLoot(Operation op, CitySlot originalCity, int n, int o, int mode, int plunder, string call)
    {
        if (City(originalCity).Production < -BuildingIds.Capitalization && !Autoplay)
        { Abandoned(op, originalCity, n, o); }
        if ((Human(n) || Human(o)) && !Autoplay)
        { BuiltWonders(op, originalCity, n, o); }
        plunder = Arithmetic.ClampAB(plunder, 0, world.Civilizations[o].Gold);
        world.Civilizations[o].Gold = unchecked(world.Civilizations[o].Gold - plunder);
        if (n != 0)
        { world.Civilizations[n].Gold = unchecked(world.Civilizations[n].Gold + plunder); }
        if (Local == n || Local == o)
        { effects.RedrawStatus(); }
        Reset(originalCity, o, mode, op.Restored, call);
        return plunder;
    }
    private bool ReducePopulation(Operation op, CitySlot city, int mode) => mode == 0 && !op.Restored || City(city).Size > 1;
    private void PrepareAnnouncement(int n, int o, MapPoint center)
    {
        if (world.NetworkMovement is { } network)
        { network.ChangeOwner(center, n); }
        else
        { world.Map.TileAt(center).Owner = (byte)n; }
        if (Local == n || Local == o)
        { effects.BarracksSound(); world.NetworkDecisions?.BarracksSound(); }
        MapKnowledge.Remember(world, n, center, immediate: true);
        MapKnowledge.Remember(world, o, center, immediate: true);
    }
    private bool ConquestTechnology => !(world.Globals.Status.HasScenario && world.Scenario.Flags.NoConquestTechnology);
    private bool SpawnPartisans(Operation op, int o) => op.RemainingCity is not null && !op.Restored
        && (world.Civilizations[o].Government is Government.Communism or Government.Democracy
            || world.Globals.FirstDiscoverer[AdvanceIds.GuerrillaWarfare] != 0
            || CivilizationKnowledge.KnowsAdvance(world.Civilizations, o, AdvanceIds.Communism));
    private void Finish(Operation op, int n, int o)
    {
        if (op.RemainingCity is { } finalCity)
        {
            City(finalCity).Founder = new((byte)o);
            City(finalCity).TurnsCaptured = unchecked((byte)world.Globals.Turn);
            if (BuildingQueries.ActiveCity(world, rules, WonderIds.Leonardo) == finalCity.Value)
            { services.Wonders.UpgradeForLeonardo(n); }
        }
    }

    private void Reset(CitySlot city, int oldOwner, int mode, bool restored, string call)
    {
        ref var record = ref City(city);
        record.ShieldBox = 0;
        record.Flags.Disorder = record.Flags.Celebrating = record.Flags.TechnologyStolen = record.Flags.Autobuild = record.Flags.DefenderLost = false;
        if (record.Production >= 0)
        { unchecked { --world.Civilizations[oldOwner].UnitsInProduction[record.Production]; } }
        if (!restored)
        {
            foreach (int building in new[] { BuildingIds.Palace, BuildingIds.Temple, BuildingIds.Cathedral, BuildingIds.Courthouse })
            { BuildingQueries.SetBuilding(world, city, building, false); }
            if (mode == 0)
            {
                int parity = random.PrimaryModulo(new ChoiceKey("C09.capture.building-parity", call), 2);
                for (int building = BuildingIds.First; building <= BuildingIds.Last; ++building)
                { if (building % 2 == parity) { BuildingQueries.SetBuilding(world, city, building, false); } }
            }
        }
    }
    private Func<bool>? BeginTakeover(int n, MapPoint center)
    {
        world.Civilizations[n].LastCityTurn = world.Globals.Turn;
        services.Goals.ClearStandingNear(n, (int)RuleRole.Settle, center, 4);
        world.NetworkDecisions?.BeginTileBatch();
        foreach (var offset in MapNeighborhoods.City)
        {
            var point = MapNeighborhoods.Offset(world.Map.Geometry, center, offset, world.Globals.Rules.FlatWorld);
            if (!world.Map.Geometry.InBounds(point))
            { continue; }
            if (world.Map.TileAt(point).Claimant != n)
            {
                world.Map.TileAt(point).Claimant = (byte)n;
                world.NetworkDecisions?.BatchClaim(point, n);
            }
            if (n == 0)
            { MapKnowledge.Explore(world, 0, point); }
        }
        return world.NetworkDecisions?.EndTileBatch();
    }
    private void FinishTakeover(CitySlot city, int n, int o)
    {
        City(city).Owner = new((byte)n);
        MapKnowledge.RevealCity(world, o, city);
        // Publish the guest takeover in the same FIFO as the later V01
        // request (96). It can overtake the ordinary InfoStatus diff.
        if (world.RemoteEntities != null)
        { world.NetworkMovement?.SynchronizeMovement(); }
    }
}
