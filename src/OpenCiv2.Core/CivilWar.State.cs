using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum CivilWarPhase { Initial, Permission, Creation, Transfer, Completed }
/// <summary>V01 §§9–10: inputs captured before creation; later city scans use the live world.</summary>
public sealed record CivilWarSelection(int Rebel, CitySlot Capital, int CapitalRegion, MapPoint Origin,
    OwnedList<int> RegionPopulations);
public sealed record CivilWarState(int Parent, string Call, bool RetainedEvents, CivilWarPhase Phase,
    CivilWarSelection? Selection, ScenarioPermissionState? Permission, CivilizationCreationState? Creation,
    int Transferred, int Target, int? Result, OwnedList<string> PresentationFailures);

public sealed partial class CivilWar
{
    /// <summary>Restore without calling the ordinary creation-entry callback or repeating accepted effects.</summary>
    public Operation Restore(CivilWarState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        if (saved.RetainedEvents != (retainedEvents is not null))
        { throw new ArgumentException("Civil-war permission services changed"); }
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(CivilWarState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool selected = saved.Phase is CivilWarPhase.Creation or CivilWarPhase.Transfer;
        if (saved.Parent is < 0 or >= EntityLimits.Civilizations || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || selected != (saved.Selection is not null) || (saved.Phase == CivilWarPhase.Permission) != (saved.Permission is not null)
            || (saved.Phase == CivilWarPhase.Creation) != (saved.Creation is not null)
            || saved.Phase == CivilWarPhase.Permission && !saved.RetainedEvents
            || saved.Result is not (null or 0 or 1) || (saved.Phase == CivilWarPhase.Completed) != (saved.Result is not null)
            || saved.Phase != CivilWarPhase.Transfer && (saved.Transferred != 0 || saved.Target != 0)
            || saved.Phase == CivilWarPhase.Transfer && saved.Target <= 0
            || saved.Target is < short.MinValue or > short.MaxValue
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase == CivilWarPhase.Initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid civil-war checkpoint"); }
        if (saved.Selection is { } selection && (selection.Rebel is < 1 or >= EntityLimits.Civilizations
            || selection.Capital.Value >= EntityLimits.Cities || selection.CapitalRegion is < 0 or >= MapLimits.Regions
            || selection.RegionPopulations is null || selection.RegionPopulations.Count != MapLimits.Regions))
        { throw new ArgumentException("Invalid civil-war selection"); }
        if (saved.Permission is { } permission)
        {
            ScenarioPermissionActions.ValidateState(permission);
            if (!permission.Schism || permission.First != saved.Parent || permission.Second != 0 || permission.Call != saved.Call + "/permission"
                || permission.Allowed is not null || permission.Dispatch is null)
            { throw new ArgumentException("Civil-war permission child disagrees"); }
        }
        if (saved.Creation is { } creation)
        {
            CivilizationCreation.ValidateState(creation);
            // Legacy entry factories may supply their own call identity; retain the actual child's identity.
            if (creation.Civilization != saved.Selection!.Rebel || creation.Phase is CivilizationCreationPhase.Initial or CivilizationCreationPhase.Completed)
            { throw new ArgumentException("Civil-war creation child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !faulted && !disposed && !advancing && (permission?.CanCapture ?? true) && (creation?.CanCapture ?? true);
        public CivilWarState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Civil war has no checkpoint boundary"); }
            var saved = new CivilWarState(parent, call, service.retainedEvents is not null, phase, selection,
                permission?.Capture(), creation?.Capture(), transferred, target, Result,
                new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CivilWar service, CivilWarState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var operation = new Operation(service, saved.Parent, saved.Call)
            {
                phase = saved.Phase,
                selection = saved.Selection,
                transferred = saved.Transferred,
                target = saved.Target,
                Result = saved.Result
            };
            try
            {
                if (saved.Permission is { } permission)
                { operation.permission = service.retainedEvents!.Restore(permission); }
                if (saved.Creation is { } creation)
                {
                    operation.creation = (restoreCreation ?? throw new ArgumentException("Civil war needs its creation restorer"))(creation)
                        ?? throw new ArgumentException("Civil-war restorer returned no creation");
                    if (!operation.creation.CanCapture || operation.creation.Capture() != creation)
                    { throw new ArgumentException("Restored civil-war creation differs from its saved state"); }
                }
                operation.presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return operation;
            }
            catch { operation.Dispose(); throw; }
        }
    }
}
