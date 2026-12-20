using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record CivilWarNotice(int Parent, int Rebel, string ParentAdjective, string RebelAdjective);
public interface ICivilWarEffects
{
    void Schism(CivilWarNotice notice);
    void RedrawMaps();
}

/// <summary>V01 §§9–11 local civil war with actual creation, C01 transfer, C09 central selection and U01 stacks.
/// Scenario action dispatch is required when NoSchism matches; no events-loaded gate or default execution is supplied.</summary>
public sealed partial class CivilWar(GameState world, RuleState rules, StackOperations stacks, Func<int, string, CivilizationCreation> create,
    Action<Event> executeEvent, ICivilWarEffects effects)
{
    private readonly ScenarioPermissionActions? retainedEvents;
    public CivilWar(GameState world, RuleState rules, StackOperations stacks, Func<int, CivilizationCreation> create,
        Action<Event> executeEvent, ICivilWarEffects effects)
        : this(world, rules, stacks, (owner, _) => create(owner), executeEvent, effects) { }
    public CivilWar(GameState world, RuleState rules, StackOperations stacks, Func<int, string, CivilizationCreation> create,
        ScenarioPermissionActions events, ICivilWarEffects effects)
        : this(world, rules, stacks, create, _ => throw new InvalidOperationException("Retained scenario events require their continuation"), effects)
    { retainedEvents = events; }
    public CivilWar(GameState world, RuleState rules, StackOperations stacks, Func<int, CivilizationCreation> create,
        ScenarioPermissionActions events, ICivilWarEffects effects)
        : this(world, rules, stacks, create, _ => throw new InvalidOperationException("Retained scenario events require their continuation"), effects)
    { retainedEvents = events; }
    private GameState World => world;
    public Operation Begin(int parent, string call = "civil-war") => new(this, parent, call);

    private bool AllowSchism(int parent) => ScenarioPermissions.AllowSchism(world, parent, executeEvent);
    private CivilizationCreation Create(int rebel, string call) => create(rebel, call);
    private CivilWarSelection? Select(int parent)
    {
        int rebel = -1;
        for (int i = 1; i < EntityLimits.Civilizations; ++i)
        {
            if (world.Civilizations[i].MilitaryCount == 0 && world.Civilizations[i].CityCount == 0)
            {
                rebel = i;
            }
        }

        if (rebel < 0)
        { return null; }
        int[] regions = new int[MapLimits.Regions];
        int capitalRegion = -1;
        CitySlot? capital = null;
        MapPoint origin = default;
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref var city = ref world.Entities.Cities.Storage[i];
            if (!city.Token.Occupied || unchecked((sbyte)city.Owner.Value) != parent)
            {
                continue;
            }

            int region = world.Map.TileAt(city.Position).Region;
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(region, regions.Length);
            regions[region] = unchecked(regions[region] + city.Size);
            if (BuildingQueries.HasBuilding(world, new((ushort)i), BuildingIds.Palace)
                && (capital is null || world.Civilizations[parent].CapitalX == city.Position.X))
            { capital = new((ushort)i); capitalRegion = region; origin = city.Position; }
        }
        return capital is { } chosen ? new(rebel, chosen, capitalRegion, origin, new(regions)) : null;
    }
    private void ClearRebel(int rebel) => world.Globals.CivsAlive = world.Globals.CivsAlive.With(rebel, false);
    /// <returns>The captured fallback target, or null when the regional branch has finished.</returns>
    private int? Partition(int parent, CivilWarSelection selected)
    {
        int rebel = selected.Rebel, capitalRegion = selected.CapitalRegion;
        int[] regions = selected.RegionPopulations.ToArray();
        world.Globals.CivsAlive = world.Globals.CivsAlive.With(rebel);
        var notice = new CivilWarNotice(parent, rebel, CivilizationText.Adjective(world, rules, parent), CivilizationText.Adjective(world, rules, rebel));
        effects.Schism(notice);
        world.NetworkDecisions?.Schism(notice);
        InitializeRebel(parent, rebel);
        int loyalPopulation = regions[capitalRegion], rebelPopulation = 0;
        for (int region = 0; region < regions.Length; ++region)
        {
            int population = regions[region];
            if (population == 0)
            {
                continue;
            }

            if (loyalPopulation < rebelPopulation || region == capitalRegion)
            {
                if (region != capitalRegion)
                {
                    loyalPopulation = unchecked(loyalPopulation + population);
                }

                regions[region] = 1;
            }
            else
            { rebelPopulation = unchecked(rebelPopulation + population); regions[region] = 2; }
        }
        if (loyalPopulation < unchecked(2 * rebelPopulation) && rebelPopulation <= loyalPopulation)
        {
            for (int i = 0; i < world.Entities.Cities.End; ++i)
            {
                ref var city = ref world.Entities.Cities.Storage[i];
                if (!city.Token.Occupied || unchecked((sbyte)city.Owner.Value) != parent)
                {
                    continue;
                }

                var slot = new CitySlot((ushort)i);
                if (regions[world.Map.TileAt(city.Position).Region] == 2)
                { MapKnowledge.RevealCity(world, parent, slot); CityTransfer.Transfer(world, slot, parent, rebel); }
                else
                {
                    MapKnowledge.RevealCity(world, rebel, slot);
                }
            }
        }
        else
        { return world.Civilizations[parent].TotalCitySize; }
        return null;
    }
    private bool TransferNext(int parent, CivilWarSelection selection, int target, ref int transferred)
    {
        if (unchecked(3 * transferred) >= target)
        { return false; }
        CitySlot? selected = null;
        int bestDistance = 1;
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            ref var city = ref world.Entities.Cities.Storage[i];
            if (!city.Token.Occupied || unchecked((sbyte)city.Owner.Value) != parent)
            {
                continue;
            }

            var slot = new CitySlot((ushort)i);
            MapKnowledge.RevealCity(world, selection.Rebel, slot);
            MapKnowledge.RevealCity(world, parent, slot);
            int distance = world.Map.Geometry.WeightedDistance(selection.Origin, city.Position, world.Globals.Rules.FlatWorld);
            if (distance > bestDistance)
            { bestDistance = distance; selected = slot; }
        }
        if (selected is not { } chosen)
        { return false; }
        transferred = unchecked(transferred + world.Entities.Cities.At(chosen).Size);
        CityTransfer.Transfer(world, chosen, parent, selection.Rebel);
        return true;
    }
    private void Finish(int parent, CivilWarSelection selection)
    {
        int rebel = selection.Rebel;
        CitySlot capital = selection.Capital;
        TransferUnits(parent, rebel);
        InstallCapital(rebel);
        world.Entities.Cities.At(capital).Owner = new(byte.MaxValue);
        InstallCapital(parent);
        world.Entities.Cities.At(capital).Owner = new(unchecked((byte)parent));
        effects.RedrawMaps();
    }

    private void InitializeRebel(int parent, int rebel)
    {
        world.Civilizations[rebel].Gold = world.Civilizations[parent].Gold / 2;
        world.Civilizations[parent].Gold = unchecked(world.Civilizations[parent].Gold - world.Civilizations[rebel].Gold);
        world.Civilizations[rebel].MilitaryStrength = (ushort)(world.Civilizations[parent].MilitaryStrength / 2);
        world.Civilizations[rebel].Government = world.Civilizations[parent].Government;
        world.Civilizations[rebel].ResearchProgress = world.Civilizations[parent].ResearchProgress;
        world.Civilizations[rebel].NumAdvances = world.Civilizations[parent].NumAdvances;
        world.Civilizations[rebel].Advances = world.Civilizations[parent].Advances;
        for (int other = 1; other < EntityLimits.Civilizations; ++other)
        {
            world.Civilizations[other].LastContactTurn[rebel] = unchecked((short)(world.Globals.Turn - 8));
        }

        world.Civilizations[rebel].Treaties[parent] = new() { Contact = true, War = true };
        world.Civilizations[parent].Treaties[rebel] = new() { Contact = true, War = true, Aggressor = true, ExtendedAggressor = true };
        int x = 0, y = 0;
        for (int i = 0; i < world.Map.Geometry.Area; ++i)
        {
            MapPoint point = new(x, y);
            if (world.Map.TileAt(point).RevealedTo.Contains(parent))
            {
                MapKnowledge.Explore(world, rebel, point);
            }

            x += 2;
            if (x >= world.Map.Geometry.Width)
            { ++y; x = y & 1; }
        }
    }

    private void TransferUnits(int parent, int rebel)
    {
        for (int i = 0; i < world.Entities.Units.End; ++i)
        {
            ref var unit = ref world.Entities.Units.Storage[i];
            if (!unit.Token.Occupied || unchecked((sbyte)unit.Owner.Value) != parent)
            {
                continue;
            }

            var city = CityQueries.At(world, unit.Position) ?? unit.Home;
            if (city is not { } slot)
            {
                continue;
            }

            int owner = unchecked((sbyte)world.Entities.Cities.At(slot).Owner.Value);
            if (owner != parent && owner != rebel)
            {
                continue;
            }

            world.Map.Mutate(new TileChange.Owner(unit.Position, unchecked((byte)owner)));
            for (int member = stacks.First(i); member >= 0; member = stacks.Next(member))
            {
                ref var record = ref world.Entities.Units.Storage[member];
                record.Owner = new(unchecked((byte)owner));
                if (record.Home is { } home && unchecked((sbyte)world.Entities.Cities.At(home).Owner.Value) != owner)
                {
                    byte value = unchecked((byte)slot.Value);
                    record.Home = value == 255 ? null : new(value);
                }
            }
        }
    }
    private void InstallCapital(int owner)
    {
        if (CityCaptureQueries.CentralCity(world, owner) is not { } city)
        {
            return;
        }

        BuildingQueries.SetBuilding(world, city, BuildingIds.Palace, true);
        world.Civilizations[owner].CapitalX = unchecked((short)world.Entities.Cities.At(city).Position.X);
    }
}
