namespace OpenCiv2.Core.Units;

public sealed record CombatRoundsState(PreparedCombat Combat, string Call, int RoundBudget,
    CombatWorkspaceState Workspace, bool Started, int Rounds, int? Result);

public sealed partial class CombatRounds
{
    private CombatWorkspace Workspace => state;
    public Operation Restore(CombatRoundsState saved)
    {
        ValidateState(saved);
        if (state.Capture() != saved.Workspace)
        { throw new ArgumentException("Combat round workspace changed"); }
        return Operation.Restore(this, saved);
    }
    public static void ValidateState(CombatRoundsState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        PreparedCombat.ValidateState(saved.Combat);
        CombatWorkspace.ValidateState(saved.Workspace);
        if (string.IsNullOrEmpty(saved.Call) || saved.RoundBudget <= 0 || saved.Rounds < 0 || saved.Result < 0
            || !saved.Started && (saved.Rounds != 0 || saved.Result is not null)
            || saved.Started && saved.Result is null && saved.Rounds == 0)
        { throw new ArgumentException("Invalid combat round checkpoint"); }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing;
        public CombatRoundsState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Combat rounds have no checkpoint boundary"); }
            var saved = new CombatRoundsState(combat, call, roundBudget, parent.Workspace.Capture(), started, Rounds, Result);
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CombatRounds parent, CombatRoundsState saved) =>
            new(parent, saved.Combat, saved.Call, saved.RoundBudget) { started = saved.Started, Rounds = saved.Rounds, Result = saved.Result };
    }
}
