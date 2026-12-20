using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public readonly record struct CivilizationDestroyedNotice(int Civilization, int Killer,
    string Adjective, string KillerName, byte Portrait);

public interface ICivilizationEliminationEffects
{
    void Destroyed(CivilizationDestroyedNotice notice);
    void SpaceshipLost(SpaceshipLossNotice notice);
    void RedrawMaps();
}

/// <summary>V01 §6 local last-city check, using real U01 deletion, V06 escape, V07 loss and V01 recreation.
/// Forced retirement and civil war are separate operations. Network request orchestration belongs to the session.</summary>
public sealed partial class CivilizationElimination(GameState world, RuleState rules, UnitDeletion deletion, SpyEscape escape,
    Func<int, string, CivilizationCreation> recreate, ICivilizationEliminationEffects effects)
{
    public CivilizationElimination(GameState world, RuleState rules, UnitDeletion deletion, SpyEscape escape,
        Func<int, CivilizationCreation> recreate, ICivilizationEliminationEffects effects)
        : this(world, rules, deletion, escape, (owner, _) => recreate(owner), effects) { }

    public int Check(int civilization, int killer, string call)
    {
        if (civilization != 0 && world.RemoteEntities != null)
        { throw new InvalidOperationException("Guest destruction checks require Begin"); }
        using var operation = Operation.ForCheck(this, civilization, killer, call, null, 256, synchronous: true);
        while (operation.Result is null)
        { operation.Resume(); }
        return operation.Result.Value;
    }

    /// <summary>Resumable local lifecycle with actual nested destruction checks and espionage incidents.
    /// The session serializes mutations, routes pretext decisions and retains this operation until complete.</summary>
    public Operation Begin(int civilization, int killer, string call, EspionageIncidents incidents, int candidateBudget = 64)
        => Operation.ForCheck(this, civilization, killer, call, incidents, candidateBudget);

    /// <summary>V06 escape with actual nested V01 checks and incidents. Result is 1 on loss, 0 on survival.</summary>
    public Operation BeginEscape(int unit, int mode, int victim, string call, EspionageIncidents incidents, int candidateBudget = 64)
        => Operation.ForEscape(this, unit, mode, victim, call, incidents, candidateBudget);

    /// <summary>V06 capture check, including its captured-type notice after all nested loss checks.</summary>
    public Operation BeginCaught(int unit, int victim, string call, EspionageIncidents incidents, int candidateBudget = 64)
        => Operation.ForEscape(this, unit, -1, victim, call, incidents, candidateBudget, true);

    /// <summary>U01 basic deletion with actual nested civilization checks. Result is 1 when finished.</summary>
    public Operation BeginDelete(int unit, bool notify, string call, EspionageIncidents incidents, int candidateBudget = 64)
        => Operation.ForDeletion(this, null, unit, notify, call, incidents, candidateBudget);

    /// <summary>U01 cargo-aware destruction/redraw with actual nested civilization checks.</summary>
    public Operation BeginDestroy(UnitLoss loss, int unit, string call, EspionageIncidents incidents, int candidateBudget = 64)
    {
        ArgumentNullException.ThrowIfNull(loss);
        return Operation.ForDeletion(this, loss, unit, true, call, incidents, candidateBudget);
    }

    /// <summary>U01 whole-stack deletion with actual nested civilization checks and final synchronization.</summary>
    public Operation BeginEraseStack(UnitLoss loss, int unit, string call, EspionageIncidents incidents, int candidateBudget = 64)
    {
        ArgumentNullException.ThrowIfNull(loss);
        return Operation.ForStack(this, loss, unit, call, incidents, candidateBudget);
    }

    /// <summary>U01 cargo-aware deletion without the destroy/redraw wrapper, including real nested checks.</summary>
    public Operation BeginEraseCargo(UnitLoss loss, int unit, string call, EspionageIncidents incidents, int candidateBudget = 64)
    {
        ArgumentNullException.ThrowIfNull(loss);
        return Operation.ForStack(this, loss, unit, call, incidents, candidateBudget, true);
    }

    /// <summary>C01 city deletion, including supported-unit loss and its actual nested civilization checks.</summary>
    public Operation BeginRemoveCity(CityRemoval removal, int city, string call, EspionageIncidents incidents, int candidateBudget = 64)
        => Operation.ForCityLoss(this, removal, city, null, call, incidents, candidateBudget);

    /// <summary>C09 old-owner supported-unit loss only. Production and city-window continuation belong to capture.</summary>
    public Operation BeginSupportedLoss(CityRemoval removal, int city, int oldOwner, string call, EspionageIncidents incidents, int candidateBudget = 64)
        => Operation.ForCityLoss(this, removal, city, oldOwner, call, incidents, candidateBudget);

    private GameState World => world;
    private UnitDeletion Deletion => deletion;
    private SpyEscape Escape => escape;
    private void RequireLocal() => MapKnowledge.RequireLocal(world);
    private CivilizationCreation Recreate(int civilization, string call) => recreate(civilization, call);
    private void RedrawMaps() => effects.RedrawMaps();

    private void RecordDestruction(int civilization, int killer)
    {
        if (!world.Multiplayer.Saved.AutoplayActive)
        {
            var notice = new CivilizationDestroyedNotice(civilization, killer, CivilizationText.Adjective(world, rules, civilization),
                CivilizationText.Plural(world, rules, killer), world.Civilizations[civilization].LeaderPortrait);
            world.NetworkDecisions?.Destroyed(notice);
            effects.Destroyed(notice);
        }
        ref var history = ref world.Eliminations;
        if (history.Count < EliminationHistory.Capacity)
        {
            int index = history.Count++;
            history.Turns[index] = world.Globals.Turn;
            history.Killers[index] = unchecked((byte)killer);
            history.Portraits[index] = world.Civilizations[civilization].LeaderPortrait;
            var names = history.Names.ToArray();
            names[index] = CivilizationText.Plural(world, rules, civilization);
            history.Names = new(names);
        }
        SpaceshipLifecycle.Lost(world, rules, civilization, effects.SpaceshipLost);
    }
}
