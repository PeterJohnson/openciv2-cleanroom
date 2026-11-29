using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public enum UnitCreationPhase { Initial, Revelation, Completed }
public sealed record UnitCreationState(UnitType Type, CivilizationSlot Owner, MapPoint Position, string Call,
    bool RetainedRevelation, UnitCreationPhase Phase, UnitTarget? Created, UnitSlot? Result,
    UnitRevelationState? Revelation, OwnedList<string> PresentationFailures);

public sealed partial class UnitCreation
{
    public Operation Restore(UnitCreationState saved)
    {
        ValidateState(saved);
        if (saved.RetainedRevelation != (revelation is not null))
        { throw new ArgumentException("Creation revelation services changed"); }
        return new(this, saved.Type, saved.Owner, saved.Position, saved.Call, saved);
    }
    public static void ValidateState(UnitCreationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Type.Value >= RuleLimits.UnitTypes || saved.Owner.Value >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || (saved.Phase == UnitCreationPhase.Revelation) != (saved.Revelation is not null)
            || saved.Phase == UnitCreationPhase.Revelation && (!saved.RetainedRevelation || saved.Created is null)
            || saved.Created is { } created && created.Slot.Value >= EntityLimits.Units
            || saved.Phase == UnitCreationPhase.Completed && saved.Result != saved.Created?.Slot
            || saved.Phase != UnitCreationPhase.Completed && saved.Result is not null
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase != UnitCreationPhase.Completed && saved.PresentationFailures.Count != 0
            || saved.Phase == UnitCreationPhase.Initial && saved.Created is not null)
        { throw new ArgumentException("Invalid unit creation checkpoint"); }
        if (saved.Revelation is { } child)
        {
            UnitRevelation.ValidateState(child);
            if (child.Slot != saved.Created!.Value.Slot.Value || !child.AllowContact || child.Call != saved.Call + "/revelation"
                || child.Phase is UnitRevelationPhase.Initial or UnitRevelationPhase.Completed)
            { throw new ArgumentException("Invalid creation revelation child"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && type.Value < RuleLimits.UnitTypes && owner.Value < EntityLimits.Civilizations
            && (Completed || !initialized || child is { CanCapture: true });
        public UnitCreationState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Unit creation has no checkpoint boundary"); }
            var saved = new UnitCreationState(type, owner, position, call, parent.revelation is not null,
                Completed ? UnitCreationPhase.Completed : initialized ? UnitCreationPhase.Revelation : UnitCreationPhase.Initial,
                Created, Result, child?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(UnitCreationState saved)
        {
            initialized = saved.Phase != UnitCreationPhase.Initial;
            Completed = saved.Phase == UnitCreationPhase.Completed;
            Created = saved.Created;
            allocated = saved.Created?.Slot;
            Result = saved.Result;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Revelation is { } retained)
            { child = parent.revelation!.Restore(retained); Pending = child.Pending; }
        }
    }
}
