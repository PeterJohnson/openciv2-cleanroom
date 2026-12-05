using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public sealed record CombatEntryState(PreparedCombat Combat, MovementOptions Options, string Call,
    CombatWorkspaceState Workspace, bool Started, CombatEntryResult? Result, AttackConfirmationState? Attack);

public sealed partial class CombatEntry
{
    private CombatWorkspace Workspace => state;
    private AttackConfirmation Confirmation => confirmation;
    public Operation Restore(CombatEntryState saved)
    {
        ValidateState(saved);
        if (state.Capture() != saved.Workspace)
        { throw new ArgumentException("Combat entry workspace changed"); }
        return Operation.Restore(this, saved);
    }
    public static void ValidateState(CombatEntryState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        PreparedCombat.ValidateState(saved.Combat);
        CombatWorkspace.ValidateState(saved.Workspace);
        if (string.IsNullOrEmpty(saved.Call) || !saved.Started && (saved.Result is not null || saved.Attack is not null)
            || saved.Started && (saved.Result is null) != (saved.Attack is not null))
        { throw new ArgumentException("Invalid combat entry checkpoint"); }
        if (saved.Result is { } result)
        {
            PreparedCombat.ValidateState(result.Combat);
            if (result.Combat with { Attack = saved.Combat.Attack } != saved.Combat
                || result.Cancelled && (result.ForceWar || result.Combat != saved.Combat))
            { throw new ArgumentException("Combat entry result disagrees"); }
        }
        if (saved.Attack is { } attack)
        {
            AttackConfirmation.ValidateState(attack);
            if (!attack.Started || attack.Completed || attack.Actor != saved.Combat.AttackerOwner || attack.Victim != saved.Combat.DefenderOwner
                || attack.ProtectedFlags != new Relationship() { Contact = true, Peace = true, Alliance = true })
            { throw new ArgumentException("Combat entry attack child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && (child?.CanCapture ?? true);
        public CombatEntryState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Combat entry has no checkpoint boundary"); }
            var saved = new CombatEntryState(combat, options, call, parent.Workspace.Capture(), started, Result, child?.Capture());
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CombatEntry parent, CombatEntryState saved)
        {
            var op = new Operation(parent, saved.Combat, saved.Options, saved.Call) { started = saved.Started, Result = saved.Result };
            if (saved.Attack is { } attack)
            { op.child = parent.Confirmation.Restore(attack); }
            return op;
        }
    }
}
