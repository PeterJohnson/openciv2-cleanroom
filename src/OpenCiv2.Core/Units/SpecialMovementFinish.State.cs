using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public enum SpecialMovementPhase { Initial, Loss, Completed }
/// <summary>U05 fuel/coast decision has already run when Loss retains its actual basic or cargo-aware child.</summary>
public sealed record SpecialMovementState(MovementContinuationState Movement, MapPoint Destination, int Owner, bool Coast,
    string Call, SpecialMovementPhase Phase, bool Stopped, int LossSlot, UnitType? Type,
    CivilizationEliminationState? Loss, OwnedList<string> PresentationFailures);

public sealed partial class SpecialMovementFinish
{
    /// <summary>Bind to the parent's reconstructed shared operands without changing them or the world.</summary>
    public Operation Restore(SpecialMovementState saved, MovementContinuation movement,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        ArgumentNullException.ThrowIfNull(movement);
        if (movement.Capture() != saved.Movement)
        {
            throw new ArgumentException("Special movement parent operands changed");
        }

        return Operation.Restore(this, saved, movement, restoreCreation);
    }
    public static void ValidateState(SpecialMovementState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementContinuation.ValidateState(saved.Movement);
        bool lost = saved.Phase == SpecialMovementPhase.Loss || saved.Stopped;
        if (!Enum.IsDefined(saved.Phase) || saved.Owner is < 0 or >= EntityLimits.Civilizations || !saved.Coast && saved.Owner != 0
            || string.IsNullOrEmpty(saved.Call) || saved.Stopped && saved.Phase != SpecialMovementPhase.Completed
            || (saved.Phase == SpecialMovementPhase.Loss) != (saved.Loss is not null)
            || lost != (saved.Type is not null) || (lost ? saved.LossSlot is < 0 or >= EntityLimits.Units : saved.LossSlot != -1)
            || saved.Type is { } type && type.Value >= RuleLimits.UnitTypes
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == SpecialMovementPhase.Initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid special movement checkpoint"); }
        if (saved.Loss is { } loss)
        {
            CivilizationElimination.ValidateState(loss);
            var root = loss.Frames[0];
            bool matches = saved.Coast
                ? root is EliminationLossFrame cargo && cargo.Loss.Kind == UnitLossKind.Cargo && cargo.Loss.Sync && cargo.Loss.Slot == saved.LossSlot
                    && cargo.Loss.Phase is not (UnitLossPhase.Initial or UnitLossPhase.Completed)
                : root is EliminationDeletionFrame basic && basic.Deletion.Notify && basic.Deletion.Slot == saved.LossSlot
                    && basic.Deletion.Phase == UnitDeletionPhase.AfterCheck;
            if (loss.Result is not null || root.Call != saved.Call + "/loss" || !matches)
            { throw new ArgumentException("Special movement loss child disagrees"); }
        }
    }
    private CivilizationElimination.Operation RestoreLoss(CivilizationEliminationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation) =>
        lifecycle.Restore(saved, incidents, loss, restoreCreation: restoreCreation);

    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && !awaitingBottom && movement.Unit.Value < EntityLimits.Units
            && movement.UnitBound is >= 0 and <= EntityLimits.Units && owner is >= 0 and < EntityLimits.Civilizations
            && (child?.CanCapture ?? true);
        public SpecialMovementState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Special movement has no checkpoint boundary");
            }

            var saved = new SpecialMovementState(movement.Capture(), destination, owner, coast, call,
                Completed ? SpecialMovementPhase.Completed : started ? SpecialMovementPhase.Loss : SpecialMovementPhase.Initial,
                Stopped, lossSlot, type, child?.Capture(), new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(SpecialMovementFinish parent, SpecialMovementState saved, MovementContinuation movement,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var operation = new Operation(parent, movement, saved.Destination, saved.Owner, saved.Coast, saved.Call)
            {
                started = saved.Phase != SpecialMovementPhase.Initial,
                Completed = saved.Phase == SpecialMovementPhase.Completed,
                Stopped = saved.Stopped,
                lossSlot = saved.LossSlot,
                type = saved.Type
            };
            if (saved.Loss is { } loss)
            {
                operation.child = parent.RestoreLoss(loss, restoreCreation);
            }

            operation.presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
            return operation;
        }
    }
}
