using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public enum ForeignUnitPhase { Initial, Expulsion, Fatigue, Combat, Completed }
/// <summary>U02 ordered foreign-unit admission, captured fatigue offer and actual expulsion/combat child.</summary>
public sealed record ForeignUnitState(UnitSlot Original, UnitSlot Target, MovementContinuationState Movement, MovementStep Step,
    bool SourceOcean, string IncomingCityName, string GenericDiplomatName, string Argument, string Call, int RoundBudget,
    ForeignUnitPhase Phase, ForeignUnitResult? Result, UnitExpulsionState? Expulsion, FatigueChoice? Fatigue,
    CombatExecutionState? Combat, OwnedList<string> PresentationFailures);

public sealed partial class ForeignUnitMovement
{
    public Operation Restore(ForeignUnitState saved, MovementContinuation movement,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        ArgumentNullException.ThrowIfNull(movement);
        if (movement.Capture() != saved.Movement)
        { throw new ArgumentException("Foreign-unit movement operands changed"); }
        return Operation.Restore(this, saved, movement, restoreCreation);
    }
    public static void ValidateState(ForeignUnitState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementContinuation.ValidateState(saved.Movement);
        ArgumentNullException.ThrowIfNull(saved.Step);
        var step = saved.Step;
        if (!Enum.IsDefined(saved.Phase) || saved.Original.Value >= EntityLimits.Units || saved.Target.Value >= EntityLimits.Units
            || step.Owner is < 0 or >= EntityLimits.Civilizations || !Enum.IsDefined(step.Domain) || !Enum.IsDefined(step.DestinationTerrain)
            || step.DestinationOwner is < 0 or >= EntityLimits.Civilizations || step.City is { Value: >= EntityLimits.Cities }
            || step.DestinationUnit is { Value: >= EntityLimits.Units } || saved.IncomingCityName is null || saved.GenericDiplomatName is null
            || saved.Argument is null || string.IsNullOrEmpty(saved.Call) || saved.RoundBudget <= 0
            || (saved.Phase == ForeignUnitPhase.Completed) != (saved.Result is not null)
            || (saved.Phase == ForeignUnitPhase.Expulsion) != (saved.Expulsion is not null)
            || (saved.Phase == ForeignUnitPhase.Fatigue) != (saved.Fatigue is not null)
            || (saved.Phase == ForeignUnitPhase.Combat) != (saved.Combat is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase == ForeignUnitPhase.Initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid foreign-unit checkpoint"); }
        if (saved.Result is { } result && (result.Destination != (result.Finish ? step.From : step.To)
            || result.Finish && result.Value != 0 || result.Value != 0 && result.Value != 1 && result.Value != (1 << step.Owner)))
        { throw new ArgumentException("Foreign-unit result disagrees"); }
        if (saved.Expulsion is { } expulsion)
        {
            UnitExpulsion.ValidateState(expulsion);
            if (!expulsion.Started || expulsion.Completed || expulsion.Original != saved.Original || expulsion.Target != saved.Target
                || expulsion.Movement != saved.Movement || expulsion.Step != step || expulsion.IncomingCityName != saved.IncomingCityName
                || expulsion.GenericDiplomatName != saved.GenericDiplomatName || expulsion.Call != saved.Call + "/expel")
            { throw new ArgumentException("Foreign-unit expulsion child disagrees"); }
        }
        if (saved.Fatigue is { } fatigue && (fatigue.Actor != step.Owner || fatigue.Mover.Slot.Value >= EntityLimits.Units
            || fatigue.MovementLeft >= fatigue.RoadMultiplier))
        { throw new ArgumentException("Foreign-unit fatigue offer disagrees"); }
        if (saved.Combat is { } combat)
        {
            CombatExecution.ValidateState(combat);
            // U06 captured its own actor/options at admission; the shared movement operands remain live for the return route.
            if (combat.Phase is CombatExecutionPhase.Initial or CombatExecutionPhase.Completed || combat.Direction != step.Direction
                || combat.Argument != saved.Argument || combat.Call != saved.Call + "/combat" || combat.RoundBudget != saved.RoundBudget)
            { throw new ArgumentException("Foreign-unit combat child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && original.Value < EntityLimits.Units && target.Value < EntityLimits.Units
            && movement.Unit.Value < EntityLimits.Units && movement.UnitBound is >= 0 and <= EntityLimits.Units
            && step.Owner is >= 0 and < EntityLimits.Civilizations
            && (expelled?.CanCapture ?? true) && (attack?.CanCapture ?? true);
        public ForeignUnitState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Foreign-unit movement has no checkpoint boundary"); }
            var saved = new ForeignUnitState(original, target, movement.Capture(), step, sourceOcean, incomingCityName, genericDiplomatName,
                argument, call, roundBudget, phase, Result, expelled?.Capture(), fatigue, attack?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(ForeignUnitMovement parent, ForeignUnitState saved, MovementContinuation movement,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Original, saved.Target, movement, saved.Step, saved.SourceOcean,
                saved.IncomingCityName, saved.GenericDiplomatName, saved.Argument, saved.Call, saved.RoundBudget)
            { phase = saved.Phase, Result = saved.Result, fatigue = saved.Fatigue };
            try
            {
                if (saved.Expulsion is { } expulsion)
                { op.expelled = parent.Expulsion.Restore(expulsion, movement); op.Pending = ExpelDecision(op.expelled.Pending); }
                if (saved.Fatigue is { } fatigue)
                { op.Pending = new ForeignUnitDecision.Fatigue(fatigue); }
                if (saved.Combat is { } combat)
                { op.attack = parent.Combat.Restore(combat, restoreCreation); op.Pending = AttackDecision(op.attack.Pending); }
                op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
