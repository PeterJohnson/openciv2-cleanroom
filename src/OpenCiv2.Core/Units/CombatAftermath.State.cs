using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public enum CombatAftermathPhase { Initial, Help, Completed }
public sealed record CombatAftermathState(PreparedCombat Combat, ResolvedCombat Resolved, bool ForceWar, string Call,
    CombatWorkspaceState Workspace, CombatAftermathPhase Phase, AllyHelpState? Help, OwnedList<string> PresentationFailures);

public sealed partial class CombatAftermath
{
    public Operation Restore(CombatAftermathState saved)
    {
        ValidateState(saved);
        if (state.Capture() != saved.Workspace)
        { throw new ArgumentException("Combat aftermath workspace changed"); }
        return Operation.Restore(this, saved);
    }
    public static void ValidateState(CombatAftermathState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        PreparedCombat.ValidateState(saved.Combat);
        ArgumentNullException.ThrowIfNull(saved.Resolved);
        CombatWorkspace.ValidateState(saved.Workspace);
        if (!Enum.IsDefined(saved.Phase) || string.IsNullOrEmpty(saved.Call)
            || (saved.Phase == CombatAftermathPhase.Help) != (saved.Help is not null)
            || saved.Resolved.DefendingCity is { Value: >= EntityLimits.Cities }
            || !(saved.Resolved.Winner == saved.Combat.AttackerOwner && saved.Resolved.Loser == saved.Combat.DefenderOwner
                || saved.Resolved.Winner == saved.Combat.DefenderOwner && saved.Resolved.Loser == saved.Combat.AttackerOwner)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase == CombatAftermathPhase.Initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid combat aftermath checkpoint"); }
        if (saved.Help is { } help)
        {
            AllyHelp.ValidateState(help);
            if (help.Phase is AllyHelpPhase.Initial or AllyHelpPhase.Completed || help.Ally != saved.Combat.DefenderOwner
                || help.Enemy != saved.Combat.AttackerOwner || help.Call != saved.Call + "/help")
            { throw new ArgumentException("Combat aftermath help child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && (request?.CanCapture ?? true);
        public CombatAftermathState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Combat aftermath has no checkpoint boundary"); }
            var saved = new CombatAftermathState(combat, resolved, forceWar, call, parent.Workspace.Capture(), phase,
                request?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CombatAftermath parent, CombatAftermathState saved)
        {
            var op = new Operation(parent, saved.Combat, saved.Resolved, saved.ForceWar, saved.Call) { phase = saved.Phase };
            try
            {
                if (saved.Help is { } help)
                { op.request = parent.Help.Restore(help); op.Pending = op.request.Pending; }
                op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
