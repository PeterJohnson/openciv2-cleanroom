using OpenCiv2.Contracts;

namespace OpenCiv2.Core.City;

public enum CapturePopulationPhase { Initial, Deletion, Completed }
/// <summary>C09 population loss: a pending deletion has already applied the size change and any draw.</summary>
public sealed record CapturePopulationState(CitySlot City, int NewOwner, int OldOwner, MapPoint Center,
    string Call, CapturePopulationPhase Phase, CitySlot? RemainingCity, CivilizationEliminationState? Deletion = null);

public sealed partial class CapturePopulationLoss
{
    public Operation Restore(CapturePopulationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        return new(this, saved, restoreCreation);
    }
    public static void ValidateState(CapturePopulationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.City.Value >= EntityLimits.Cities || saved.NewOwner is < 0 or >= EntityLimits.Civilizations
            || saved.OldOwner is < 0 or >= EntityLimits.Civilizations || string.IsNullOrEmpty(saved.Call)
            || !Enum.IsDefined(saved.Phase) || (saved.Phase == CapturePopulationPhase.Deletion) != (saved.Deletion is not null)
            || saved.RemainingCity is { } remaining && remaining != saved.City
            || saved.Phase != CapturePopulationPhase.Completed && saved.RemainingCity != saved.City)
        { throw new ArgumentException("Invalid capture population checkpoint"); }
        if (saved.Deletion is { } deletion)
        {
            CivilizationElimination.ValidateState(deletion);
            if (deletion.Result is not null || deletion.Frames[0] is not EliminationCityFrame root
                || root.Call != saved.Call + "/delete" || root.City.Slot != saved.City.Value || !root.City.Delete)
            { throw new ArgumentException("Capture population deletion child disagrees"); }
        }
    }
    private CivilizationElimination.Operation RestoreDeletion(CivilizationEliminationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation) =>
        lifecycle.Restore(saved, incidents, removal: removal, restoreCreation: restoreCreation);

    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && city.Value < EntityLimits.Cities
            && newOwner is >= 0 and < EntityLimits.Civilizations && oldOwner is >= 0 and < EntityLimits.Civilizations
            && (child?.CanCapture ?? true);
        internal Operation(CapturePopulationLoss parent, CapturePopulationState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
            : this(parent, saved.City, saved.NewOwner, saved.OldOwner, saved.Center, saved.Call)
        {
            started = saved.Phase != CapturePopulationPhase.Initial;
            Completed = saved.Phase == CapturePopulationPhase.Completed;
            RemainingCity = saved.RemainingCity;
            if (saved.Deletion is { } deletion)
            { child = parent.RestoreDeletion(deletion, restoreCreation); }
        }
        public CapturePopulationState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Capture population has no checkpoint boundary"); }
            var saved = new CapturePopulationState(city, newOwner, oldOwner, center, call,
                Completed ? CapturePopulationPhase.Completed : started ? CapturePopulationPhase.Deletion : CapturePopulationPhase.Initial,
                RemainingCity, child?.Capture());
            ValidateState(saved);
            return saved;
        }
    }
}
