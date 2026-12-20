using OpenCiv2.Contracts;

namespace OpenCiv2.Core.City;

public enum CaptureProductionPhase { Initial, Support, Window, Completed }
/// <summary>C09 supported units and production: accepted losses precede repair and the retained P06 visit.</summary>
public sealed record CaptureProductionState(CitySlot City, int NewOwner, int OldOwner, MapPoint Center,
    string Call, CaptureProductionPhase Phase, CivilizationEliminationState? Support = null, CaptureCityVisit? Window = null);

public sealed partial class CaptureProduction
{
    /// <summary>Rebind retained work without repeating support loss, repair, exploration or window entry.</summary>
    public Operation Restore(CaptureProductionState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        return new(this, saved, restoreCreation);
    }
    public static void ValidateState(CaptureProductionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.City.Value is < 0 or >= EntityLimits.Cities
            || saved.NewOwner is < 0 or >= EntityLimits.Civilizations || saved.OldOwner is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || (saved.Phase == CaptureProductionPhase.Support) != (saved.Support is not null)
            || (saved.Phase == CaptureProductionPhase.Window) != (saved.Window is not null))
        { throw new ArgumentException("Invalid capture production checkpoint"); }
        if (saved.Window is { } window && (window.City.Slot != saved.City || !window.City.Token.Occupied
            || window.Owner != saved.NewOwner || window.Name is null))
        { throw new ArgumentException("Capture production window disagrees"); }
        if (saved.Support is { } support)
        {
            CivilizationElimination.ValidateState(support);
            if (support.Result is not null || support.Frames[0] is not EliminationCityFrame root
                || root.Call != saved.Call + "/support" || root.City.Slot != saved.City.Value
                || root.City.Delete || root.City.OldOwner != saved.OldOwner)
            { throw new ArgumentException("Capture production support child disagrees"); }
        }
    }
    private CivilizationElimination.Operation RestoreSupport(CivilizationEliminationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation) =>
        lifecycle.Restore(saved, incidents, removal: removal, restoreCreation: restoreCreation);

    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && publishing == null
            && city.Value is >= 0 and < EntityLimits.Cities
            && newOwner is >= 0 and < EntityLimits.Civilizations && oldOwner is >= 0 and < EntityLimits.Civilizations
            && (child?.CanCapture ?? true);
        internal Operation(CaptureProduction parent, CaptureProductionState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
            : this(parent, saved.City, saved.NewOwner, saved.OldOwner, saved.Center, saved.Call)
        {
            started = saved.Phase != CaptureProductionPhase.Initial;
            Completed = saved.Phase == CaptureProductionPhase.Completed;
            if (saved.Support is { } support)
            {
                child = parent.RestoreSupport(support, restoreCreation);
                pending = child.Pending is { } decision ? new CaptureProductionDecision.Lifecycle(decision) : null;
            }
            if (saved.Window is { } window)
            { pending = new CaptureProductionDecision.Window(window); }
        }
        public CaptureProductionState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Capture production has no checkpoint boundary"); }
            var phase = Completed ? CaptureProductionPhase.Completed : !started ? CaptureProductionPhase.Initial
                : child is not null ? CaptureProductionPhase.Support : CaptureProductionPhase.Window;
            var saved = new CaptureProductionState(city, newOwner, oldOwner, center, call, phase,
                child?.Capture(), (pending as CaptureProductionDecision.Window)?.Request);
            ValidateState(saved);
            return saved;
        }
    }
}
