using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;

namespace OpenCiv2.Core.Units;

public enum CombatResolutionPhase { Initial, Casualties, CityRemoval, Elimination, Completed }
public sealed record CombatResolutionState(PreparedCombat Combat, bool AttackerWon, string Call, CombatWorkspaceState Workspace,
    CombatResolutionPhase Phase, bool Ransom, CitySlot? City, ResolvedCombat? Result, CombatCasualtyState? Casualties,
    CivilizationEliminationState? Lifecycle, OwnedList<string> PresentationFailures);

public sealed partial class CombatResolution
{
    public Operation Restore(CombatResolutionState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        if (state.Capture() != saved.Workspace)
        { throw new ArgumentException("Combat resolution workspace changed"); }
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(CombatResolutionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        PreparedCombat.ValidateState(saved.Combat);
        CombatWorkspace.ValidateState(saved.Workspace);
        bool cityLoss = saved.Phase is CombatResolutionPhase.CityRemoval or CombatResolutionPhase.Elimination;
        if (!Enum.IsDefined(saved.Phase) || string.IsNullOrEmpty(saved.Call)
            || (saved.Phase == CombatResolutionPhase.Completed) != (saved.Result is not null)
            || (saved.Phase == CombatResolutionPhase.Casualties) != (saved.Casualties is not null)
            || cityLoss != (saved.Lifecycle is not null) || cityLoss && saved.City is null
            || saved.City is { Value: >= EntityLimits.Cities } || !saved.AttackerWon && saved.City is not null
            || saved.Phase is CombatResolutionPhase.Initial or CombatResolutionPhase.Casualties && saved.City is not null
            || saved.Ransom && (!saved.AttackerWon || saved.Combat.DefenderOwner != 0 || saved.Phase == CombatResolutionPhase.Initial)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase == CombatResolutionPhase.Initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid combat resolution checkpoint"); }
        if (saved.Result is { } result && result != new ResolvedCombat(
            saved.AttackerWon ? saved.Combat.AttackerOwner : saved.Combat.DefenderOwner,
            saved.AttackerWon ? saved.Combat.DefenderOwner : saved.Combat.AttackerOwner, saved.Ransom, saved.City))
        { throw new ArgumentException("Combat resolution result disagrees"); }
        if (saved.Casualties is { } casualties)
        {
            CombatCasualties.ValidateState(casualties);
            if (casualties.Phase is CombatCasualtyPhase.Initial or CombatCasualtyPhase.Completed || casualties.Workspace != saved.Workspace
                || casualties.Loser != (saved.AttackerWon ? saved.Combat.Defender : saved.Combat.Attacker)
                || casualties.Opponent != (saved.AttackerWon ? saved.Combat.Attacker : saved.Combat.Defender)
                || casualties.Battle != saved.Combat.Target || casualties.Call != saved.Call + "/loss" || !saved.AttackerWon && !casualties.Stack)
            { throw new ArgumentException("Combat resolution casualty child disagrees"); }
        }
        if (saved.Lifecycle is { } lifecycle)
        {
            CivilizationElimination.ValidateState(lifecycle);
            if (lifecycle.Result is not null)
            { throw new ArgumentException("Combat resolution lifecycle already completed"); }
            if (saved.Phase == CombatResolutionPhase.CityRemoval)
            {
                if (lifecycle.Frames[0] is not EliminationCityFrame root || root.Call != saved.Call + "/city"
                    || root.City.Slot != saved.City!.Value.Value || !root.City.Delete || root.City.Phase != CityRemovalPhase.SupportedUnits)
                { throw new ArgumentException("Combat resolution city child disagrees"); }
            }
            else if (lifecycle.Frames[0] is not EliminationCheckFrame check || check.Call != saved.Call + "/check"
                || check.Civilization != saved.Combat.DefenderOwner || check.Killer != saved.Combat.AttackerOwner
                || check.Phase == EliminationCheckPhase.Initial)
            { throw new ArgumentException("Combat resolution elimination child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !awaitingLift && !disposed && !faulted && !advancing && (casualties?.CanCapture ?? true) && (lifecycle?.CanCapture ?? true);
        public CombatResolutionState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Combat resolution has no checkpoint boundary"); }
            var saved = new CombatResolutionState(combat, won, call, parent.Workspace.Capture(), phase, ransom, city, Result,
                casualties?.Capture(), lifecycle?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CombatResolution parent, CombatResolutionState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Combat, saved.AttackerWon, saved.Call)
            { phase = saved.Phase, ransom = saved.Ransom, city = saved.City, Result = saved.Result };
            try
            {
                if (saved.Casualties is { } casualties)
                { op.casualties = parent.Casualties.Restore(casualties, restoreCreation); op.Pending = op.casualties.Pending; }
                if (saved.Lifecycle is { } lifecycle)
                { op.lifecycle = parent.RestoreLifecycle(lifecycle, restoreCreation); op.Pending = op.lifecycle.Pending; }
                op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
