using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

public enum CityCreationPhase { Initial, Defender, Completed }
/// <summary>C01: allocation, naming and first-city work have already run when the defender suspends.</summary>
public sealed record CityCreationState(CivilizationSlot Owner, MapPoint Position, string Call, bool Retained,
    CityCreationPhase Phase, CitySlot? Allocated, CitySlot? Result, UnitCreationState? Defender, OwnedList<string> PresentationFailures);

public sealed partial class CityCreation
{
    public Operation Restore(CityCreationState saved)
    {
        ValidateState(saved);
        return Operation.Restore(this, saved);
    }
    public static void ValidateState(CityCreationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Owner.Value >= EntityLimits.Civilizations || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.Allocated is { } city && city.Value >= EntityLimits.Cities
            || (saved.Phase == CityCreationPhase.Defender) != (saved.Defender is not null)
            || saved.Phase == CityCreationPhase.Defender && (!saved.Retained || saved.Allocated is null)
            || saved.Phase == CityCreationPhase.Completed && saved.Result != saved.Allocated
            || saved.Phase != CityCreationPhase.Completed && saved.Result is not null
            || saved.Phase == CityCreationPhase.Initial && saved.Allocated is not null
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase != CityCreationPhase.Completed && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid city creation checkpoint"); }
        if (saved.Defender is { } defender)
        {
            UnitCreation.ValidateState(defender);
            if (defender.Owner != saved.Owner || defender.Position != saved.Position || defender.Call != saved.Call + "/defender"
                || defender.Phase != UnitCreationPhase.Revelation)
            { throw new ArgumentException("City creation defender disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && owner.Value < EntityLimits.Civilizations && (child?.CanCapture ?? true);
        public CityCreationState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("City creation has no checkpoint boundary");
            }

            var saved = new CityCreationState(owner, position, call, retained,
                Completed ? CityCreationPhase.Completed : started ? CityCreationPhase.Defender : CityCreationPhase.Initial,
                allocated, Result, child?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CityCreation parent, CityCreationState saved)
        {
            var operation = new Operation(parent, saved.Owner, saved.Position, saved.Call, saved.Retained)
            {
                started = saved.Phase != CityCreationPhase.Initial,
                Completed = saved.Phase == CityCreationPhase.Completed,
                allocated = saved.Allocated,
                Result = saved.Result
            };
            if (saved.Defender is { } defender)
            {
                operation.child = parent.Units.Restore(defender);
            }

            operation.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
            return operation;
        }
    }
}
