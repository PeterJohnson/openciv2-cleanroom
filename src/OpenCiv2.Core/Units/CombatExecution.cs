using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public abstract record CombatDecision
{
    public sealed record Attack(AttackWarning Warning, MapPoint? SpecialTarget = null) : CombatDecision;
    public sealed record Lifecycle(LifecycleDecision Decision) : CombatDecision;
    public sealed record Help(AllyHelpDecision Decision) : CombatDecision;
    public sealed record Continuation(CombatContinuationDecision Decision) : CombatDecision;
}
public sealed record CombatExecutionServices(CombatPreparation Preparation, CombatEntry Entry, CombatOpening Opening,
    CombatRounds Rounds, CombatResolution Resolution, CombatAftermath Aftermath, CombatContinuation Continuation);

/// <summary>U06 local execution parent, from actual preparation through the returned U02 movement
/// result. U02 owns movement admission and the incoming moving unit; preview is CombatPreparation.Preview.</summary>
public sealed partial class CombatExecution(GameState world, CombatWorkspace state, CombatExecutionServices services)
{
    private GameState World => world;
    public Operation Begin(UnitSlot attacker, int direction, MovementOptions movement, string incomingArgument0, string call,
        int roundBudget = 64) => new(this, attacker, direction, movement, incomingArgument0, call, roundBudget);

    private CombatWorkspace Workspace => state;
    private CombatExecutionServices Services => services;
}
