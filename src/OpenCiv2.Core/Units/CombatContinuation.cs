using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public abstract record CombatContinuationDecision
{
    public sealed record Lifecycle(LifecycleDecision Decision) : CombatContinuationDecision;
    public sealed record Response(ParadropDecision Decision) : CombatContinuationDecision;
}
public interface ICombatContinuationEffects
{
    void Redraw(MapPoint point);
    void RedrawNeighbors(MapPoint point);
}

/// <summary>U06 surviving-attacker and nuclear-delivery continuations with actual U01/V01 deletion,
/// U07 nuclear action and A04 response. The parent owns final rewards/notices before Survive,
/// and calls Nuclear only after opening presentation and the live signed-attack gate.</summary>
public sealed partial class CombatContinuation(GameState world, RuleTables rules, CombatWorkspace state,
    StackOperations stacks, CivilizationElimination lifecycle, EspionageIncidents incidents,
    NuclearEffects nuclear, AttackResponse response, ICombatContinuationEffects effects)
{
    private GameState World => world;
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    private UnitRule Rule(UnitSlot slot) => rules.Units[Unit(slot).Type.Value];
    private bool Human(int owner) => world.Globals.HumanPlayers.Contains(owner);
    public bool IsNuclear(PreparedCombat combat) => unchecked((sbyte)Rule(combat.Attacker).Attack) >= 99;
    public Operation Survive(PreparedCombat combat, string call) => new(this, combat, false, call);
    public Operation Nuclear(PreparedCombat combat, string call) => new(this, combat, true, call);

    private enum SurvivorRoute { Survived, Delete, Respond }
    private SurvivorRoute StartSurvivor(PreparedCombat combat, out UnitSlot actor, out bool aiCity)
    {
        actor = world.Globals.MovingUnit ?? throw new InvalidOperationException("Combat did not retain a continuing moving unit");
        if (Rule(actor).Domain == RuleDomain.Air && Rule(actor).Range != 1)
        { UnitMovement.Exhaust(world, rules, ref Unit(actor)); }
        aiCity = !Human(combat.AttackerOwner) && state.City is not null && stacks.FirstAt(combat.Target) < 0;
        if (Rule(actor).Abilities.DestroyedAfterAttack)
        { return SurvivorRoute.Delete; }
        if (!aiCity)
        { return SurvivorRoute.Survived; }
        if (Rule(actor).Domain == RuleDomain.Air && Rule(actor).Range != 0)
        {
            Unit(actor).Counter = unchecked((byte)(Unit(actor).Counter + 1));
            if (unchecked((sbyte)Unit(actor).Counter) >= unchecked((sbyte)Rule(actor).Range))
            { return SurvivorRoute.Survived; }
        }
        return SurvivorRoute.Respond;
    }
    private NuclearEffects.Operation BeginNuclear(PreparedCombat combat, string call)
    {
        state.AnimationDefender = null;
        return nuclear.Begin(combat.AttackerOwner, combat.Target, true, call + "/nuclear");
    }
    private bool AfterNuclear(PreparedCombat combat)
    {
        world.Civilizations[combat.AttackerOwner].AggressionCounter[combat.DefenderOwner] = 0;
        return !Human(combat.AttackerOwner) && state.City is not null;
    }
    private CivilizationElimination.Operation Delete(UnitSlot actor, string call) => lifecycle.BeginDelete(actor.Value, true, call + "/delete", incidents);
    private AttackResponse.Operation Respond(PreparedCombat combat, string call) => response.Begin(combat.AttackerOwner, combat.Target, call + "/response");
    private void DrawOrigin(PreparedCombat combat) => effects.Redraw(combat.Origin);
    private void DrawNeighbors(PreparedCombat combat) => effects.RedrawNeighbors(combat.Origin);
    private CombatWorkspace Workspace => state;
    private NuclearEffects NuclearService => nuclear;
    private AttackResponse ResponseService => response;
    private CivilizationElimination.Operation RestoreDeletion(CivilizationEliminationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation) => lifecycle.Restore(saved, incidents, restoreCreation: restoreCreation);
}
