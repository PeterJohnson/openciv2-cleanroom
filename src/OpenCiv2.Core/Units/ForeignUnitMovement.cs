using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public enum ForeignUnitNoticeKind { RequiresAmphibious, NoncombatUnit, RequiresFighter }
public sealed record ForeignUnitNotice(ForeignUnitNoticeKind Kind, int Recipient, UnitTarget Mover, string UnitName);
public sealed record FatigueChoice(int Actor, UnitTarget Mover, int MovementLeft, int RoadMultiplier);
public abstract record ForeignUnitDecision
{
    public sealed record Expel(ExpulsionOffer Offer) : ForeignUnitDecision;
    public sealed record Fatigue(FatigueChoice Choice) : ForeignUnitDecision;
    public sealed record Combat(CombatDecision Decision) : ForeignUnitDecision;
}
public sealed record ForeignUnitResult(int Value, bool Finish, MapPoint Destination);
public interface IForeignUnitEffects
{
    void Notice(ForeignUnitNotice notice);
    void Redraw(MapPoint point);
}

/// <summary>U02 foreign-unit phase after land/boarding checks. Composes actual expulsion and U06;
/// returns the specified stop/common-finish route. Outer movement owns finish, bound checks and cleanup.</summary>
public sealed partial class ForeignUnitMovement(GameState world, RuleTables rules, StackOperations stacks,
    UnitExpulsion expulsion, CombatExecution combat, IForeignUnitEffects effects)
{
    private GameState World => world;
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    private UnitRule Rule(UnitSlot slot) => rules.Units[Unit(slot).Type.Value];
    private bool Human(int owner) => world.Globals.HumanPlayers.Contains(owner);
    public Operation Begin(UnitSlot original, UnitSlot target, MovementContinuation movement, MovementStep step, bool sourceOcean,
        string incomingCityName, string genericDiplomatName, string incomingCombatArgument,
        string call, int roundBudget = 64) =>
        new(this, original, target, movement, step, sourceOcean, incomingCityName, genericDiplomatName,
            incomingCombatArgument, call, roundBudget);

    private void Notice(ForeignUnitNoticeKind kind, UnitSlot mover) =>
        effects.Notice(new(kind, world.Multiplayer.LocalHuman, new(mover, Unit(mover).Token), Rule(mover).Identity.Name));
    private void RestoreOriginal(UnitSlot original, MovementContinuation movement, bool exhaustAutomated = false)
    {
        movement.Unit = original;
        if (exhaustAutomated && Unit(original).Flags.Automated)
        { UnitMovement.Exhaust(world, rules, ref Unit(original)); }
    }

    private int? Admit(Operation operation, UnitSlot original, UnitSlot target, MovementContinuation movement,
        MovementStep step, bool sourceOcean, out int victim)
    {
        // Zero is the stop result; only the diplomat and no-execute combat branches replace it.
        int value = 0, owner = step.Owner;
        victim = Unit(target).Owner.Value;
        if (step.Domain == RuleDomain.Land && sourceOcean && !Rule(movement.Unit).Abilities.Amphibious)
        {
            RestoreOriginal(original, movement);
            if (movement.Options.Prompt && movement.LocalHuman)
            { Notice(ForeignUnitNoticeKind.RequiresAmphibious, movement.Unit); }
        }
        else if (step.DestinationTerrain != Terrain.Ocean && Rule(movement.Unit).Abilities.Submarine)
        { RestoreOriginal(original, movement); }
        else if (Rule(target).Abilities.Submarine && stacks.Count(target.Value) == 1 && !Unit(target).Visibility.Contains(owner)
            && Unit(target).Owner.Value != owner && Human(owner))
        {
            RestoreOriginal(original, movement);
            if (movement.Options.Prompt)
            {
                Unit(movement.Unit).Orders = UnitOrder.None;
                MapKnowledge.MarkUnitSeen(world, target, owner);
                operation.Present(() => effects.Redraw(step.To));
            }
        }
        else if (Rule(movement.Unit).Role == RuleRole.Diplomacy)
        { Unit(movement.Unit).Orders = UnitOrder.None; value = Human(owner) ? 1 << owner : 0; RestoreOriginal(original, movement); }
        else if (Rule(movement.Unit).Attack == 0)
        {
            if (movement.Options.Prompt && movement.LocalHuman && Human(owner))
            { Notice(ForeignUnitNoticeKind.NoncombatUnit, movement.Unit); }
            RestoreOriginal(original, movement, true);
        }
        else if (step.City is null && world.Map.AirbaseOwner(step.To) is null && stacks.CountLongRangeAircraft(target.Value, rules) != 0
            && !Rule(movement.Unit).Abilities.AttackAir && stacks.CountAircraftCarriers(target.Value, rules) == 0)
        {
            if (movement.Options.Prompt && movement.LocalHuman)
            { Notice(ForeignUnitNoticeKind.RequiresFighter, movement.Unit); }
            RestoreOriginal(original, movement, true);
        }
        else
        { return null; }
        return value;
    }
    private enum FatigueRoute { Stop, Ask, Combat }
    private FatigueRoute CheckFatigue(UnitSlot original, MovementContinuation movement, MovementStep step, out FatigueChoice? choice)
    {
        choice = null;
        if (UnitMovement.Left(world, rules, Unit(movement.Unit)) < rules.Cosmic.RoadMovementMultiplier)
        {
            if (movement.Options.Prompt && movement.LocalHuman)
            {
                choice = new(step.Owner, new(movement.Unit, Unit(movement.Unit).Token),
                    UnitMovement.Left(world, rules, Unit(movement.Unit)), rules.Cosmic.RoadMovementMultiplier);
                return FatigueRoute.Ask;
            }
            if (!Human(step.Owner) && UnitMovement.Left(world, rules, Unit(movement.Unit)) < rules.Cosmic.RoadMovementMultiplier - 1)
            { RestoreOriginal(original, movement); return FatigueRoute.Stop; }
        }
        return FatigueRoute.Combat;
    }
    private CombatExecution.Operation BeginCombat(MovementContinuation movement, MovementStep step, string argument, string call, int budget)
    {
        world.Globals.MovingUnit = movement.Unit;
        Unit(movement.Unit).Flags.Garrison = false;
        return combat.Begin(movement.Unit, step.Direction, movement.Options, argument, call + "/combat", budget);
    }
    private ForeignUnitResult FinishCombat(int result, UnitSlot original, MovementContinuation movement, MovementStep step)
    {
        if (!movement.Options.Execute)
        { RestoreOriginal(original, movement); return new(result == 0 ? 1 : 0, false, step.To); }
        if (result != 0)
        {
            movement.AttackDone = true;
            movement.Unit = world.Globals.MovingUnit ?? throw new InvalidOperationException("Combat did not retain its finishing moving unit");
            return new(0, true, step.From);
        }
        return new(0, false, step.To);
    }
    private UnitExpulsion Expulsion => expulsion;
    private CombatExecution Combat => combat;
}
