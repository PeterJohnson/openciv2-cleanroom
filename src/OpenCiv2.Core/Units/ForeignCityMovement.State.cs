using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public enum ForeignCityPhase { Initial, Attack, Nuclear, Intercept, Completed }
public sealed record ForeignCityState(UnitSlot Original, MovementContinuationState Movement, MovementStep Step, string Call,
    ForeignCityPhase Phase, int Victim, ForeignCityResult? Result, AttackConfirmationState? Attack, NuclearState? Nuclear,
    CivilizationEliminationState? Loss, OwnedList<string> PresentationFailures);

public sealed partial class ForeignCityMovement
{
    public Operation Restore(ForeignCityState saved, MovementContinuation movement,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        ArgumentNullException.ThrowIfNull(movement);
        if (movement.Capture() != saved.Movement)
        {
            throw new ArgumentException("Foreign-city movement operands changed");
        }

        return Operation.Restore(this, saved, movement, restoreCreation);
    }
    public static void ValidateState(ForeignCityState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementContinuation.ValidateState(saved.Movement);
        ArgumentNullException.ThrowIfNull(saved.Step);
        bool initial = saved.Phase == ForeignCityPhase.Initial;
        if (!Enum.IsDefined(saved.Phase) || saved.Original.Value >= EntityLimits.Units || string.IsNullOrEmpty(saved.Call)
            || saved.Step.City is not { } city || city.Value >= EntityLimits.Cities || saved.Step.Owner is < 0 or >= EntityLimits.Civilizations
            || (initial ? saved.Victim != -1 : saved.Victim is < 0 or >= EntityLimits.Civilizations)
            || (saved.Phase == ForeignCityPhase.Completed) != (saved.Result is not null)
            || saved.Result is { } result && (result.Value is < 0 or > 1 || result.Proceed && result.Value != 0)
            || (saved.Phase == ForeignCityPhase.Attack) != (saved.Attack is not null)
            || (saved.Phase == ForeignCityPhase.Nuclear) != (saved.Nuclear is not null)
            || (saved.Phase == ForeignCityPhase.Intercept) != (saved.Loss is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid foreign-city checkpoint"); }
        if (saved.Attack is { } attack)
        {
            AttackConfirmation.ValidateState(attack);
            if (!attack.Started || attack.Completed || attack.Actor != saved.Step.Owner || attack.Victim != saved.Victim
                || attack.ProtectedFlags != new Relationship() { Ceasefire = true, Peace = true, Alliance = true })
            { throw new ArgumentException("Foreign-city attack child disagrees"); }
        }
        if (saved.Nuclear is { } nuclear)
        {
            NuclearEffects.ValidateState(nuclear);
            if (nuclear.Phase != NuclearPhase.Loss || nuclear.Attacker != saved.Step.Owner || nuclear.Target != saved.Step.To
                || !nuclear.CheckSdi || nuclear.Call != saved.Call + "/nuclear")
            { throw new ArgumentException("Foreign-city nuclear child disagrees"); }
        }
        if (saved.Loss is { } loss)
        {
            CivilizationElimination.ValidateState(loss);
            if (loss.Result is not null || loss.Frames[0] is not EliminationLossFrame root || root.Call != saved.Call + "/intercept"
                || root.Loss.Kind != UnitLossKind.Destroy || !root.Loss.Sync || root.Loss.Phase != UnitLossPhase.DestroyCargo)
            { throw new ArgumentException("Foreign-city intercepted loss disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && original.Value < EntityLimits.Units && movement.Unit.Value < EntityLimits.Units
            && movement.UnitBound is >= 0 and <= EntityLimits.Units && (attack?.CanCapture ?? true) && (nuclear?.CanCapture ?? true) && (loss?.CanCapture ?? true);
        public ForeignCityState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Foreign-city admission has no checkpoint boundary");
            }

            var saved = new ForeignCityState(original, movement.Capture(), step, call, phase, victim, Result,
                attack?.Capture(), nuclear?.Capture(), loss?.Capture(), new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(ForeignCityMovement parent, ForeignCityState saved, MovementContinuation movement,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Original, movement, saved.Step, saved.Call)
            { phase = saved.Phase, victim = saved.Victim, Result = saved.Result };
            try
            {
                if (saved.Attack is { } attack)
                { op.attack = parent.Confirmation.Restore(attack); op.Pending = AttackDecision(op.attack.Pending); }
                if (saved.Nuclear is { } nuclear)
                { op.nuclear = parent.Nuclear.Restore(nuclear, restoreCreation); op.Pending = LossDecision(op.nuclear.Pending); }
                if (saved.Loss is { } loss)
                { op.loss = parent.RestoreLoss(loss, restoreCreation); op.Pending = LossDecision(op.loss.Pending); }
                op.presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
