using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public enum CombatCasualtyPhase { Initial, Next, Event, Deletion, Completed }
/// <summary>U06 raw casualty walk, accepted history prefix and actual S02/V01 children.</summary>
public sealed record CombatCasualtyState(UnitSlot Loser, UnitSlot Opponent, MapPoint Battle, string Call, bool Stack,
    CombatWorkspaceState Workspace, CombatCasualtyPhase Phase, int Current, int Next, int Ordinal, CombatDeath? Death,
    ScenarioTriggerState? Event, CivilizationEliminationState? Loss, OwnedList<string> PresentationFailures);

public sealed partial class CombatCasualties
{
    public Operation Restore(CombatCasualtyState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        if (state.Capture() != saved.Workspace)
        { throw new ArgumentException("Casualty workspace changed"); }
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(CombatCasualtyState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        CombatWorkspace.ValidateState(saved.Workspace);
        bool waiting = saved.Phase is CombatCasualtyPhase.Event or CombatCasualtyPhase.Deletion;
        if (!Enum.IsDefined(saved.Phase) || saved.Loser.Value >= EntityLimits.Units || saved.Opponent.Value >= EntityLimits.Units
            || string.IsNullOrEmpty(saved.Call) || saved.Ordinal < 0
            || saved.Next is < -1 or > ushort.MaxValue || !waiting && saved.Next != -1 || !saved.Stack && saved.Next != -1
            || (waiting ? saved.Current is < 0 or >= EntityLimits.Units
                : saved.Phase == CombatCasualtyPhase.Next ? saved.Current is < 0 or > ushort.MaxValue : saved.Current != -1)
            || saved.Phase == CombatCasualtyPhase.Next && (!saved.Stack || saved.Ordinal == 0)
            || saved.Phase == CombatCasualtyPhase.Initial && (saved.Ordinal != 0 || saved.PresentationFailures?.Count != 0)
            || !saved.Stack && (waiting && (saved.Ordinal != 0 || saved.Current != saved.Loser.Value)
                || saved.Phase == CombatCasualtyPhase.Completed && saved.Ordinal != 1)
            || (saved.Phase == CombatCasualtyPhase.Event) != (saved.Event is not null)
            || (saved.Phase == CombatCasualtyPhase.Event) != saved.Death.HasValue
            || (saved.Phase == CombatCasualtyPhase.Deletion) != (saved.Loss is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null))
        { throw new ArgumentException("Invalid casualty checkpoint"); }
        string childCall = saved.Call + "/casualty/" + saved.Ordinal;
        if (saved.Event is { } trigger)
        {
            ScenarioTriggers.ValidateState(trigger);
            var death = saved.Death!.Value;
            if (trigger.Result is not null || trigger.Dispatch is null || trigger.Trigger != EventTrigger.UnitKilled
                || trigger.Call != childCall + "/event" || trigger.Value != death.Type.Value || trigger.Who != death.Winner || trigger.Whom != death.Loser
                || death.Winner is < 0 or >= EntityLimits.Civilizations || death.Loser is < 0 or >= EntityLimits.Civilizations)
            { throw new ArgumentException("Casualty UnitKilled child disagrees"); }
        }
        if (saved.Loss is { } loss)
        {
            CivilizationElimination.ValidateState(loss);
            if (loss.Result is not null || loss.Frames[0] is not EliminationDeletionFrame root || root.Call != childCall
                || root.Deletion.Slot != saved.Current || !root.Deletion.Notify || root.Deletion.Phase != UnitDeletionPhase.AfterCheck)
            { throw new ArgumentException("Casualty deletion child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && (trigger?.CanCapture ?? true) && (loss?.CanCapture ?? true);
        public CombatCasualtyState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Combat casualty has no checkpoint boundary"); }
            var saved = new CombatCasualtyState(loser, opponent, battle, call, stack, parent.Workspace.Capture(), phase,
                current, next, ordinal, death, trigger?.Capture(), loss?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CombatCasualties parent, CombatCasualtyState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Loser, saved.Opponent, saved.Battle, saved.Call, saved.Stack)
            { phase = saved.Phase, current = saved.Current, next = saved.Next, ordinal = saved.Ordinal, death = saved.Death };
            try
            {
                if (saved.Event is { } trigger)
                { op.trigger = parent.RestoreEvent(trigger); op.Pending = op.trigger.Pending; }
                if (saved.Loss is { } loss)
                { op.loss = parent.RestoreLoss(loss, restoreCreation); op.Pending = op.loss.Pending; }
                op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
