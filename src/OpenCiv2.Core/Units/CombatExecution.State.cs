using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public enum CombatExecutionPhase { Initial, Entry, Rounds, Resolution, Aftermath, Nuclear, Survivor, Completed }
/// <summary>U06 execution at a real decision or finite-round boundary, with one actual active child.</summary>
public sealed record CombatExecutionState(UnitSlot Attacker, int Direction, MovementOptions Movement, string Argument,
    string Call, int RoundBudget, CombatWorkspaceState Workspace, CombatExecutionPhase Phase, PreparedCombat? Combat,
    bool Won, bool ForceWar, int? Result, OwnedList<string> PresentationFailures)
{
    public CombatEntryState? Entry { get; init; }
    public CombatRoundsState? Rounds { get; init; }
    public CombatResolutionState? Resolution { get; init; }
    public CombatAftermathState? Aftermath { get; init; }
    public CombatContinuationState? Continuation { get; init; }
}
public sealed partial class CombatExecution
{
    public Operation Restore(CombatExecutionState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        if (state.Capture() != saved.Workspace)
        { throw new ArgumentException("Combat execution workspace changed"); }
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(CombatExecutionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        CombatWorkspace.ValidateState(saved.Workspace);
        bool initial = saved.Phase == CombatExecutionPhase.Initial;
        bool terminal = saved.Phase == CombatExecutionPhase.Completed;
        bool continuation = saved.Phase is CombatExecutionPhase.Nuclear or CombatExecutionPhase.Survivor;
        if (!Enum.IsDefined(saved.Phase) || saved.Attacker.Value >= EntityLimits.Units || saved.Argument is null
            || string.IsNullOrEmpty(saved.Call) || saved.RoundBudget <= 0 || terminal != saved.Result.HasValue || saved.Result is not (null or 0 or 1 or 999)
            || (initial || saved.Result == 999) != (saved.Combat is null)
            || (initial || saved.Phase == CombatExecutionPhase.Entry || saved.Result == 999) && saved.ForceWar
            || (saved.Phase is CombatExecutionPhase.Initial or CombatExecutionPhase.Entry or CombatExecutionPhase.Rounds or CombatExecutionPhase.Nuclear || saved.Result == 999) && saved.Won
            || saved.Phase == CombatExecutionPhase.Survivor && !saved.Won
            || terminal && saved.Result == 1 && !saved.Won && saved.ForceWar
            || (saved.Phase == CombatExecutionPhase.Entry) != (saved.Entry is not null)
            || (saved.Phase == CombatExecutionPhase.Rounds) != (saved.Rounds is not null)
            || (saved.Phase == CombatExecutionPhase.Resolution) != (saved.Resolution is not null)
            || (saved.Phase == CombatExecutionPhase.Aftermath) != (saved.Aftermath is not null)
            || continuation != (saved.Continuation is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || (initial || saved.Phase == CombatExecutionPhase.Entry || saved.Result == 999) && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid combat execution checkpoint"); }
        if (saved.Combat is { } combat)
        {
            PreparedCombat.ValidateState(combat);
            if (combat.Attacker != saved.Attacker)
            { throw new ArgumentException("Combat execution attacker disagrees"); }
        }
        if (saved.Entry is { } entry)
        {
            CombatEntry.ValidateState(entry);
            if (!entry.Started || entry.Result is not null || entry.Combat != saved.Combat || entry.Options != saved.Movement
                || entry.Call != saved.Call + "/entry" || entry.Workspace != saved.Workspace)
            { throw new ArgumentException("Combat execution entry child disagrees"); }
        }
        if (saved.Rounds is { } rounds)
        {
            CombatRounds.ValidateState(rounds);
            if (!rounds.Started || rounds.Result is not null || rounds.Combat != saved.Combat || rounds.RoundBudget != saved.RoundBudget
                || rounds.Call != saved.Call + "/rounds" || rounds.Workspace != saved.Workspace
                || saved.Combat!.AttackFirepower == 0 && saved.Combat.DefenseFirepower == 0)
            { throw new ArgumentException("Combat execution round child disagrees"); }
        }
        if (saved.Resolution is { } resolution)
        {
            CombatResolution.ValidateState(resolution);
            if (resolution.Phase is CombatResolutionPhase.Initial or CombatResolutionPhase.Completed || resolution.Combat != saved.Combat
                || resolution.AttackerWon != saved.Won || resolution.Call != saved.Call + "/resolution" || resolution.Workspace != saved.Workspace)
            { throw new ArgumentException("Combat execution resolution child disagrees"); }
        }
        if (saved.Aftermath is { } aftermath)
        {
            CombatAftermath.ValidateState(aftermath);
            if (aftermath.Phase != CombatAftermathPhase.Help || aftermath.Combat != saved.Combat || aftermath.ForceWar != saved.ForceWar
                || aftermath.Call != saved.Call + "/aftermath" || aftermath.Workspace != saved.Workspace
                || aftermath.Resolved.Winner != (saved.Won ? saved.Combat!.AttackerOwner : saved.Combat!.DefenderOwner)
                || aftermath.Resolved.Loser != (saved.Won ? saved.Combat!.DefenderOwner : saved.Combat!.AttackerOwner))
            { throw new ArgumentException("Combat execution aftermath child disagrees"); }
        }
        if (saved.Continuation is { } child)
        {
            CombatContinuation.ValidateState(child);
            bool nuclear = saved.Phase == CombatExecutionPhase.Nuclear;
            if (child.Phase is CombatContinuationPhase.Initial or CombatContinuationPhase.Completed || child.Combat != saved.Combat
                || child.NuclearDelivery != nuclear || child.Call != saved.Call + (nuclear ? "/delivery" : "/survivor") || child.Workspace != saved.Workspace)
            { throw new ArgumentException("Combat execution continuation child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => remoteOpening == null && !disposed && !faulted && !advancing && (entry?.CanCapture ?? true) && (rounds?.CanCapture ?? true)
            && (resolution?.CanCapture ?? true) && (aftermath?.CanCapture ?? true) && (continuation?.CanCapture ?? true);
        public CombatExecutionState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Combat execution has no checkpoint boundary"); }
            var saved = new CombatExecutionState(attacker, direction, movement, argument, call, roundBudget, parent.Workspace.Capture(), phase,
                Combat, won, forceWar, Result, new(failures.Select(error => error.Message)))
            { Entry = entry?.Capture(), Rounds = rounds?.Capture(), Resolution = resolution?.Capture(), Aftermath = aftermath?.Capture(), Continuation = continuation?.Capture() };
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CombatExecution parent, CombatExecutionState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Attacker, saved.Direction, saved.Movement, saved.Argument, saved.Call, saved.RoundBudget)
            { phase = saved.Phase, Combat = saved.Combat, won = saved.Won, forceWar = saved.ForceWar, Result = saved.Result };
            try
            {
                if (saved.Entry is { } entry)
                { op.entry = parent.Services.Entry.Restore(entry); op.Pending = op.AttackDecision(op.entry.Pending); }
                if (saved.Rounds is { } rounds)
                { op.rounds = parent.Services.Rounds.Restore(rounds); }
                if (saved.Resolution is { } resolution)
                { op.resolution = parent.Services.Resolution.Restore(resolution, restoreCreation); op.Pending = LossDecision(op.resolution.Pending); }
                if (saved.Aftermath is { } aftermath)
                { op.aftermath = parent.Services.Aftermath.Restore(aftermath); op.Pending = HelpDecision(op.aftermath.Pending); }
                if (saved.Continuation is { } child)
                { op.continuation = parent.Services.Continuation.Restore(child, restoreCreation); op.Pending = ContinuationDecision(op.continuation.Pending); }
                op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
