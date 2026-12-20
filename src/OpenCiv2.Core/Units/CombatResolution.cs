using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public interface ICombatResolutionEffects
{
    void Sound(CombatSound sound, int argument);
    void Sound(PreparedCombat combat, CombatSound sound, int argument) => Sound(sound, argument);
    void Synchronize();
    void Redraw(MapPoint origin, MapPoint target);
    void Explosion(MapPoint point, int kind);
    void RedrawNeighbors(MapPoint point);
    // Only called for the local viewer admitted by CombatOpening, before casualties remove either participant.
    void ShowResult(int viewer, PreparedCombat combat, bool attackerWon) { }
}
public sealed record CombatResolutionServices(CombatPromotion Promotion, CombatCasualties Casualties,
    UnitCargo Cargo, CityRemoval Removal, CivilizationElimination Lifecycle, EspionageIncidents Incidents,
    ProductionOrders Production, ExposedCityTransports Transports);
public sealed record ResolvedCombat(int Winner, int Loser, bool Ransom, CitySlot? DefendingCity);

/// <summary>U06 post-round result presentation, promotion, actual loser removal and defender-city
/// consequences. The combat parent owns pre-round diplomacy and final effects/surviving-attacker handling.</summary>
public sealed partial class CombatResolution(GameState world, RuleTables rules, CombatWorkspace state,
    CombatResolutionServices services, ICombatResolutionEffects effects)
{
    private GameState World => world;
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    private ref State.City City(CitySlot slot) => ref world.Entities.Cities.At(slot);
    private bool Human(int owner) => world.Globals.HumanPlayers.Contains(owner);
    public Operation Begin(PreparedCombat combat, bool attackerWon, string call) => new(this, combat, attackerWon, call);

    private void Present(PreparedCombat combat, bool won)
    {
        if (!won)
        { state.ActiveUnitLost = true; }
        if (state.AnyViewer)
        {
            state.LastSound = null;
            UnitSlot? crash = won && rules.Units[Unit(combat.Defender).Type.Value].Domain == RuleDomain.Air && state.City is null
                ? combat.Defender : !won && rules.Units[Unit(combat.Attacker).Type.Value].Domain == RuleDomain.Air
                && !rules.Units[Unit(combat.Attacker).Type.Value].Abilities.DestroyedAfterAttack ? combat.Attacker : null;
            CombatSound? sound = crash is { } unit ? Unit(unit).Type.Value < 30 ? CombatSound.DiveCrash : CombatSound.JetCrash
                : state.ExplosionKind != 0 ? CombatSound.LargeExplosion : null;
            if (sound is { } selected)
            {
                state.LastSound = selected;
                state.SoundArgument = 1;
                effects.Sound(combat, selected, 1);
                for (int viewer = 1; viewer < EntityLimits.Civilizations; viewer++)
                {
                    if (state.Seen[viewer] && viewer != world.Multiplayer.LocalHuman)
                    { world.NetworkMovement?.CombatAudio(viewer, selected, 1); }
                }
            }
        }
        effects.Synchronize();
        world.NetworkMovement?.Synchronize();
        if (!state.AnyViewer)
        { return; }
        for (int viewer = 1; viewer < EntityLimits.Civilizations; ++viewer)
        {
            if (!state.Seen[viewer])
            { continue; }
            if (viewer != world.Multiplayer.LocalHuman)
            {
                if (world.NetworkMovement == null)
                { continue; }
                world.NetworkMovement.CombatRedraw(viewer, combat.Origin, combat.Target);
                if (!state.ExplosionShown)
                {
                    state.ExplosionKind = 0;
                    world.NetworkMovement?.CombatExplosion(viewer, won ? combat.Target : combat.Origin, 0);
                }
                continue;
            }
            effects.ShowResult(viewer, combat, won);
            effects.Redraw(combat.Origin, combat.Target);
            if (!state.ExplosionShown)
            {
                state.ExplosionKind = 0;
                effects.Explosion(won ? combat.Target : combat.Origin, 0);
            }
        }
    }
    private CombatWorkspace Workspace => state;
    private CombatCasualties Casualties => services.Casualties;
    private void PrepareLoss(PreparedCombat combat, bool won, string call)
    {
        Present(combat, won);
        state.AnimationDefender = null;
        state.KillCount = 0;
        services.Promotion.Apply(combat, won, call + "/promotion");
    }

    private CombatCasualties.Operation Start(PreparedCombat combat, bool won, string call, out bool ransom)
    {
        ransom = won && combat.DefenderOwner == 0 && unchecked((sbyte)rules.Units[Unit(combat.Defender).Type.Value].Role) > 4;
        CombatCasualties.Operation casualties;
        if (!won)
        {
            if (world.RemoteEntities == null)
            { services.Cargo.Lift(combat.Attacker.Value, true); }
            casualties = services.Casualties.BeginStack(combat.Attacker, combat.Defender, combat.Target, call + "/loss");
        }
        else
        {
            var tile = world.Map.TileAt(combat.Target);
            bool fortress = tile.Features.HasFlag(MapFeatures.Fortification) && !tile.Features.HasFlag(MapFeatures.CitySite);
            bool wholeStack = state.City is null && !fortress && world.Map.AirbaseOwner(combat.Target) is null;
            casualties = wholeStack ? services.Casualties.BeginStack(combat.Defender, combat.Attacker, combat.Target, call + "/loss")
                : services.Casualties.Begin(combat.Defender, combat.Attacker, combat.Target, call + "/loss");
        }
        return casualties;
    }
    // True leaves the already-decremented population ready for actual C01 deletion.
    private bool ApplyPopulation(PreparedCombat combat, CitySlot targetCity)
    {
        City(targetCity).Flags.DefenderLost = true;
        if (!world.Map.TileAt(combat.Origin).Ocean && !BuildingQueries.HasBuilding(world, targetCity, BuildingIds.CityWalls)
            && !BuildingQueries.HasWonder(world, rules, combat.DefenderOwner, WonderIds.GreatWall)
            && !(world.Globals.Difficulty == Difficulty.Chieftain && Human(combat.DefenderOwner)))
        {
            City(targetCity).Size = unchecked((sbyte)(City(targetCity).Size - 1));
            if (City(targetCity).Size == 0)
            { return true; }
            MapKnowledge.RevealCity(world, combat.AttackerOwner, targetCity);
            if (world.Map.UnitOwner(combat.Target) is null && !Human(combat.DefenderOwner))
            { services.Production.ResetCivilization(combat.DefenderOwner, world.Map.TileAt(combat.Target).Region); }
        }
        return false;
    }
    private CivilizationElimination.Operation BeginRemoval(CitySlot city, string call) =>
        services.Lifecycle.BeginRemoveCity(services.Removal, city.Value, call, services.Incidents);
    private CivilizationElimination.Operation AfterRemoval(PreparedCombat combat, string call)
    {
        for (int viewer = 1; viewer < EntityLimits.Civilizations; ++viewer)
        { MapKnowledge.Remember(world, viewer, combat.Target); }
        effects.RedrawNeighbors(combat.Target);
        return services.Lifecycle.Begin(combat.DefenderOwner, combat.AttackerOwner, call, services.Incidents);
    }
    private void AfterElimination(int result)
    {
        if (result == 0)
        { return; }
        state.AggregateTreatyNotice = false;
        for (int viewer = 1; viewer < EntityLimits.Civilizations; ++viewer)
        { state.TreatyNotices[viewer] = false; }
    }
    private void Retask(PreparedCombat combat, CitySlot city)
    {
        if (world.Map.UnitOwner(combat.Target) is null && Human(combat.DefenderOwner))
        { services.Transports.Retask(city); }
    }
    private CivilizationElimination.Operation RestoreLifecycle(CivilizationEliminationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation) =>
        services.Lifecycle.Restore(saved, services.Incidents, removal: services.Removal, restoreCreation: restoreCreation);
}
