using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;

namespace OpenCiv2.Core.Units;

public enum MovementCompletionPhase { Initial, Capture, Revelation, Aircraft, Coast, Hut, LongMove, Completed, Bottom }
/// <summary>U02 accepted arrival and common-finish work, shared operands and one actual pending child.</summary>
public sealed record MovementCompletionState(MovementContinuationState Movement, MovementStep Step, MovementFinishInputs Inputs,
    string Call, MovementCompletionPhase Phase, UnitSlot? Finishing, int? Result, OwnedList<string> PresentationFailures)
{
    public CityCaptureState? Capture { get; init; }
    public UnitRevelationState? Revelation { get; init; }
    public SpecialMovementState? Special { get; init; }
    public HutState? Hut { get; init; }
    public LongMoveState? LongMove { get; init; }
}

public sealed partial class MovementCompletion
{
    public Operation Restore(MovementCompletionState saved, MovementContinuation movement,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        ArgumentNullException.ThrowIfNull(movement);
        if (movement.Capture() != saved.Movement)
        {
            throw new ArgumentException("Movement finish parent operands changed");
        }

        return Operation.Restore(this, saved, movement, restoreCreation);
    }
    public static void ValidateState(MovementCompletionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementContinuation.ValidateState(saved.Movement);
        ArgumentNullException.ThrowIfNull(saved.Step);
        ArgumentNullException.ThrowIfNull(saved.Inputs);
        var step = saved.Step;
        bool initial = saved.Phase == MovementCompletionPhase.Initial;
        if (!Enum.IsDefined(saved.Phase) || string.IsNullOrEmpty(saved.Call)
            || step.Owner is < 0 or >= EntityLimits.Civilizations || !Enum.IsDefined(step.Domain) || !Enum.IsDefined(step.DestinationTerrain)
            || step.DestinationOwner is < 0 or >= EntityLimits.Civilizations
            || step.City is { } city && city.Value >= EntityLimits.Cities || step.DestinationUnit is { } unit && unit.Value >= EntityLimits.Units
            || initial != (saved.Finishing is null) || saved.Finishing is { } finishing && finishing.Value >= EntityLimits.Units
            || (saved.Phase == MovementCompletionPhase.Completed) != saved.Result.HasValue
            || (saved.Phase == MovementCompletionPhase.Capture) != (saved.Capture is not null)
            || (saved.Phase == MovementCompletionPhase.Revelation) != (saved.Revelation is not null)
            || (saved.Phase is MovementCompletionPhase.Aircraft or MovementCompletionPhase.Coast) != (saved.Special is not null)
            || (saved.Phase == MovementCompletionPhase.Hut) != (saved.Hut is not null)
            || (saved.Phase == MovementCompletionPhase.LongMove) != (saved.LongMove is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid movement finish checkpoint"); }
        if (saved.Capture is { } capture)
        {
            CityCapture.ValidateState(capture);
            // C09 reuses Number for later notices; it no longer equals the entry text operand.
            if (!saved.Inputs.OrdinaryArrival || step.City != capture.City || step.DestinationOwner is null || step.DestinationOwner == step.Owner
                || capture.NewOwner != step.Owner || capture.Mode != 0 || capture.Incited
                || capture.Call != saved.Call + "/capture" || capture.Phase is CityCapturePhase.Initial or CityCapturePhase.Completed)
            { throw new ArgumentException("Movement capture child disagrees"); }
        }
        if (saved.Revelation is { } revelation)
        {
            UnitRevelation.ValidateState(revelation);
            if (revelation.Slot != saved.Finishing!.Value.Value || !revelation.AllowContact || revelation.Call != saved.Call + "/revelation"
                || revelation.Phase is UnitRevelationPhase.Initial or UnitRevelationPhase.Completed)
            { throw new ArgumentException("Movement revelation child disagrees"); }
        }
        if (saved.Special is { } special)
        {
            SpecialMovementFinish.ValidateState(special);
            bool coast = saved.Phase == MovementCompletionPhase.Coast;
            if (special.Phase != SpecialMovementPhase.Loss || special.Movement != saved.Movement || special.Destination != step.To
                || special.Coast != coast || special.Owner != (coast ? step.Owner : 0) || special.Call != saved.Call + (coast ? "/coast" : "/aircraft"))
            { throw new ArgumentException("Movement special child disagrees"); }
        }
        if (saved.Hut is { } hut)
        {
            HutEntry.ValidateState(hut);
            if (!saved.Inputs.HasHut || hut.Unit != saved.Finishing || hut.Movement != saved.Movement || hut.Call != saved.Call + "/hut"
                || hut.Phase is HutPhase.Initial or HutPhase.Completed)
            { throw new ArgumentException("Movement hut child disagrees"); }
        }
        if (saved.LongMove is { } longMove)
        {
            LongMove.ValidateState(longMove);
            if (!longMove.Started || longMove.Completed || longMove.Unit != saved.Finishing || longMove.Direction != step.Direction)
            { throw new ArgumentException("Movement long-move child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && (cleanupResult == null || Completed) && movement.Unit.Value < EntityLimits.Units
            && movement.UnitBound is >= 0 and <= EntityLimits.Units && step.Owner is >= 0 and < EntityLimits.Civilizations
            && (capture?.CanCapture ?? true) && (revelation?.CanCapture ?? true) && (special?.CanCapture ?? true)
            && (hut?.CanCapture ?? true) && (longMove?.CanCapture ?? true);
        public MovementCompletionState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Movement finish has no checkpoint boundary");
            }

            var saved = new MovementCompletionState(movement.Capture(), step, inputs, call, phase, finishing, Result,
                new(presentationFailures.Select(error => error.Message)))
            { Capture = capture?.Capture(), Revelation = revelation?.Capture(), Special = special?.Capture(), Hut = hut?.Capture(), LongMove = longMove?.Capture() };
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(MovementCompletion parent, MovementCompletionState saved, MovementContinuation movement,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, movement, saved.Step, saved.Inputs, saved.Call)
            { phase = saved.Phase, finishing = saved.Finishing, Result = saved.Result };
            try
            {
                if (saved.Capture is { } capture)
                { op.capture = parent.Services.Capture.Restore(capture, restoreCreation); op.Pending = CaptureDecision(op.capture.Pending); }
                if (saved.Revelation is { } revelation)
                { op.revelation = parent.Services.Revelation.Restore(revelation); op.Pending = ContactDecision(op.revelation.Pending); }
                if (saved.Special is { } special)
                { op.special = parent.Services.Special.Restore(special, movement, restoreCreation); op.Pending = LossDecision(op.special.Pending); }
                if (saved.Hut is { } hut)
                { op.hut = parent.Services.Huts.Restore(hut, movement); op.Pending = MapHutDecision(op.hut.Pending); }
                if (saved.LongMove is { } longMove)
                { op.longMove = parent.Services.LongMove.Restore(longMove); op.Pending = op.longMove.Pending is { } warning ? new MovementCompletionDecision.LongMove(warning) : null; }
                op.presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
