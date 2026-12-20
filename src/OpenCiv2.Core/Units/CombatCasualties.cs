using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

/// <summary>Owning content queries and presentation; history mutation itself stays in Core.</summary>
public interface ICombatHistoryEffects
{
    int SecondaryColor(int civilization);
    string PluralName(int civilization);
    void RefreshHistory(int civilization);
}

/// <summary>U06 casualty ring. Reload the loser owner/next index after each owning query; no retained
/// ref crosses a callback. F02/X01 logical names remain managed strings.</summary>
public sealed class CombatHistory(GameState world, ICombatHistoryEffects effects)
{
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    private CasualtyLog Log(UnitSlot loser) => world.Casualties[Unit(loser).Owner.Value];
    private ref CasualtyRecord Entry(UnitSlot loser)
    {
        var log = Log(loser);
        return ref log.At(log.Next);
    }
    public void Record(UnitSlot loser, UnitSlot opponent, MapPoint battle, int year)
    {
        MapKnowledge.RequireLocal(world);
        Entry(loser).Type = Unit(loser).Type.Value;
        Entry(loser).Position = Entry(loser).Position with { X = unchecked((short)battle.X) };
        Entry(loser).Position = Entry(loser).Position with { Y = unchecked((short)battle.Y) };
        Entry(loser).Year = unchecked((short)year);
        int color = effects.SecondaryColor(Unit(opponent).Owner.Value);
        Entry(loser).OpponentColor = unchecked((short)color);
        string name = effects.PluralName(Unit(opponent).Owner.Value);
        Entry(loser).OpponentName = name;
        var log = Log(loser);
        log.Next = unchecked(log.Next + 1);
        if (log.Next == CasualtyLog.Capacity)
        { log.Next = 0; }
        if (log.Next == log.First)
        {
            log.First = unchecked(log.First + 1);
            if (log.First == CasualtyLog.Capacity)
            { log.First = 0; }
        }
        else
        { log.Count = unchecked(log.Count + 1); }
        effects.RefreshHistory(Unit(loser).Owner.Value);
    }
}

public readonly record struct CombatDeath(UnitType Type, int Winner, int Loser);

/// <summary>U06 ordered casualty/event/basic-deletion composition. The required UnitKilled dispatcher
/// owns S02 when events are loaded. Lifecycle executes actual nested V01/V06 continuations.</summary>
public sealed partial class CombatCasualties(GameState world, StackOperations stacks, CombatWorkspace state,
    CombatHistory history, CivilizationElimination lifecycle, EspionageIncidents incidents, Action<CombatDeath> unitKilled)
{
    private readonly ScenarioTriggers? retainedEvents;
    public CombatCasualties(GameState world, StackOperations stacks, CombatWorkspace state,
        CombatHistory history, CivilizationElimination lifecycle, EspionageIncidents incidents, ScenarioTriggers events)
        : this(world, stacks, state, history, lifecycle, incidents,
            _ => throw new InvalidOperationException("Retained scenario events require their continuation"))
    { retainedEvents = events; }
    private GameState World => world;
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    public Operation Begin(UnitSlot loser, UnitSlot opponent, MapPoint battle, string call) => new(this, loser, opponent, battle, call, false);
    public Operation BeginStack(UnitSlot member, UnitSlot opponent, MapPoint battle, string call) => new(this, member, opponent, battle, call, true);

    private CombatWorkspace Workspace => state;
    private int Start(UnitSlot loser, bool stack)
    {
        if (!stack)
        { return loser.Value; }
        state.KillCount = 0;
        return stacks.First(loser.Value);
    }
    private CombatDeath? Record(UnitSlot slot, UnitSlot opponent, MapPoint battle)
    {
        byte lost = world.Civilizations[Unit(slot).Owner.Value].UnitsLost[Unit(slot).Type.Value];
        if (lost != byte.MaxValue)
        { world.Civilizations[Unit(slot).Owner.Value].UnitsLost[Unit(slot).Type.Value] = (byte)(lost + 1); }
        int owner = Unit(slot).Owner.Value;
        if (world.Globals.Multiplayer < GameMode.Tcp || owner == world.Multiplayer.LocalHuman)
        { history.Record(slot, opponent, battle, world.Globals.Year); }
        else if (world.Globals.HumanPlayers.Contains(owner))
        { world.NetworkMovement?.Casualty(owner, slot, opponent, world.Globals.Year, battle); }
        state.KillCount = unchecked(state.KillCount + 1);
        if (!world.Events.Loaded)
        { return null; }
        var death = new CombatDeath(Unit(slot).Type, Unit(opponent).Owner.Value, Unit(slot).Owner.Value);
        if (retainedEvents is not null)
        { return death; }
        unitKilled(death);
        return null;
    }
    private ScenarioTriggers.Operation BeginEvent(CombatDeath death, string call) => retainedEvents!.BeginKilled(death, call);
    private ScenarioTriggers.Operation RestoreEvent(ScenarioTriggerState saved) =>
        (retainedEvents ?? throw new ArgumentException("Casualty checkpoint requires retained scenario events")).Restore(saved);
    private CivilizationElimination.Operation BeginLoss(int current, string call) => lifecycle.BeginDelete(current, true, call, incidents);
    private CivilizationElimination.Operation RestoreLoss(CivilizationEliminationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation) =>
        lifecycle.Restore(saved, incidents, restoreCreation: restoreCreation);
}
