using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum NuclearNoticeKind { UseWeapons, Intercepted }
public sealed record NuclearNotice(NuclearNoticeKind Kind, int Recipient, string Name);
public interface INuclearEffects
{
    void Notice(NuclearNotice notice);
    /// <summary>P10 semantic effect completion before the first unit lookup; invisible targets still take damage.</summary>
    void Animate(MapPoint target);
    void Animate(MapPoint target, int actor, int occupant) => Animate(target);
    void Redraw(MapPoint point);
}

/// <summary>U07 local nuclear action and independent blast, with actual W05 placement and U01/V01 loss.
/// Delivery eligibility and missile consumption belong to the movement/combat/espionage caller.</summary>
public sealed partial class NuclearEffects(GameState world, RuleState ruleState, GameplayRandom random, StackOperations stacks,
    UnitLoss loss, CivilizationElimination lifecycle, EspionageIncidents incidents, INuclearEffects effects)
{
    private GameState World => world;
    private EspionageIncidents Incidents => incidents;
    public Operation Begin(int attacker, MapPoint target, bool checkSdi, string call) => new(this, attacker, target, checkSdi, call);

    private MapPoint Neighbor(MapPoint center, int index) => MapNeighborhoods.Offset(world.Map.Geometry, center,
        index == 8 ? new(0, 0) : MapNeighborhoods.Directions[index], world.Globals.Rules.FlatWorld);
    private void Notice(NuclearNoticeKind kind, int recipient, string name, List<Exception> failures)
    {
        if (!world.Globals.HumanPlayers.Contains(recipient & 31))
        { return; }
        var notice = new NuclearNotice(kind, recipient, name);
        if (world.NetworkDecisions is { } network && recipient != world.Multiplayer.LocalHuman)
        { network.NuclearNotice(notice); }
        else
        { Present(() => effects.Notice(notice), failures); }
    }

    /// <summary>Direct blast deliberately retains units, diplomacy, city ownership and aggregate population.</summary>
    public IReadOnlyList<Exception> Blast(MapPoint center, string call)
    {
        List<Exception> failures = [];
        Blast(center, call, failures);
        return failures.AsReadOnly();
    }
    private Func<bool>? Blast(MapPoint center, string call, List<Exception> failures)
    {
        MapKnowledge.RequireLocal(world);
        ArgumentException.ThrowIfNullOrEmpty(call);
        if (!world.Map.Geometry.InBounds(center))
        { return null; }
        world.NetworkDecisions?.BeginTileBatch();
        for (int index = 0; index <= 8; ++index)
        {
            var point = Neighbor(center, index);
            if (!world.Map.Geometry.InBounds(point))
            { continue; }
            if (CityQueries.At(world, point) is { } slot)
            {
                ref var city = ref world.Entities.Cities.At(slot);
                city.Size = unchecked((sbyte)(city.Size - (city.Size >> 1)));
                Present(() => effects.Redraw(point), failures);
                continue;
            }
            ref var tile = ref world.Map.TileAt(point);
            if (tile.Ocean)
            { continue; }
            if ((tile.Features & (MapFeatures.Fortification | MapFeatures.CitySite)) == MapFeatures.Fortification)
            { Clear(point, MapFeatures.Fortification); }
            if (Draw("railroad", index, 2) != 0)
            { Clear(point, MapFeatures.Railroad); }
            bool farmland = (tile.Features & (MapFeatures.Mine | MapFeatures.Irrigation)) == (MapFeatures.Mine | MapFeatures.Irrigation);
            if (Draw("mine", index, 2) != 0)
            { Clear(point, MapFeatures.Mine); }
            if (!farmland && Draw("irrigation", index, 2) != 0)
            { Clear(point, MapFeatures.Irrigation); }
            for (int observer = 1; observer < EntityLimits.Civilizations; ++observer)
            { MapKnowledge.Remember(world, observer, point); }
            if (Draw("pollution", index, 3) != 0)
            { PollutionPlacement.Place(world, point, world.NetworkDecisions); }
            Present(() => effects.Redraw(point), failures);
        }
        return world.NetworkDecisions?.EndTileBatch();

        int Draw(string site, int index, int bound) => random.PrimaryModulo(new ChoiceKey("U07.blast." + site, call, index), bound);
    }
    private void Clear(MapPoint point, MapFeatures features)
    {
        var before = world.Map.TileAt(point).Features;
        world.Map.Mutate(new TileChange.Features(point, features, false));
        if (world.Map.TileAt(point).Features != before)
        { world.NetworkDecisions?.BlastFeature(point, features, false); }
    }
    private static void Present(Action action, List<Exception> failures)
    {
        try
        { action(); }
        catch (Exception error) { failures.Add(error); }
    }

    private bool Start(int attacker, MapPoint target, bool checkSdi, List<Exception> failures)
    {
        int targetOwner = world.Map.CityOrUnitOwner(target) is { } owner ? owner : -1;
        Notice(NuclearNoticeKind.UseWeapons, targetOwner, CivilizationText.Plural(world, ruleState, attacker), failures);
        if (checkSdi)
        {
            for (int i = 0; i < world.Entities.Cities.End; ++i)
            {
                ref var city = ref world.Entities.Cities.Storage[i];
                if (!city.Token.Occupied || city.Owner.Value == attacker
                    || !BuildingQueries.HasBuilding(world, new((ushort)i), BuildingIds.SdiDefense)
                    || world.Map.Geometry.StepDistance(city.Position, target, world.Globals.Rules.FlatWorld) >= 4)
                { continue; }
                string name = city.Name;
                Notice(NuclearNoticeKind.Intercepted, city.Owner.Value, name, failures);
                Notice(NuclearNoticeKind.Intercepted, attacker, name, failures);
                return false;
            }
        }
        if (world.NetworkDecisions is { } network && targetOwner != world.Multiplayer.LocalHuman &&
            world.Globals.HumanPlayers.Contains(targetOwner & 31))
        { network.ShowNuke(targetOwner, target); }
        Present(() => effects.Animate(target, attacker, targetOwner), failures);
        return true;
    }
    private CivilizationElimination.Operation? BeginLoss(int attacker, MapPoint target, int index, string call, out int first)
    {
        var point = Neighbor(target, index);
        first = -1;
        if (!world.Map.Geometry.InBounds(point))
        {
            return null;
        }

        first = stacks.FirstAt(point);
        if (first < 0)
        {
            return null;
        }

        int victim = world.Entities.Units.Storage[first].Owner.Value;
        if (victim != attacker)
        {
            world.Civilizations[victim].Treaties[attacker].Vendetta = true;
            world.Civilizations[victim].Treaties[attacker].NuclearThreat = true;
            world.Civilizations[attacker].Treaties[victim].Nuked = true;
            DiplomaticAttitudes.Adjust(world, victim, attacker, 100);
        }
        return lifecycle.BeginEraseStack(loss, first, call + "/tile/" + index, Incidents);
    }
    private CivilizationElimination.Operation RestoreLoss(CivilizationEliminationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation) =>
        lifecycle.Restore(saved, incidents, loss, restoreCreation: restoreCreation);
}
