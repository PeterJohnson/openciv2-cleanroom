using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;

namespace OpenCiv2.Core.Units;

public enum CombatContinuationPhase { Initial, Nuclear, Deletion, Response, Completed }
/// <summary>U06 survivor or nuclear delivery, including accepted prefix effects and the actual pending child.</summary>
public sealed record CombatContinuationState(PreparedCombat Combat, bool NuclearDelivery, string Call, CombatWorkspaceState Workspace,
    CombatContinuationPhase Phase, UnitSlot? Actor, bool AiCity, int? Result, OwnedList<string> PresentationFailures)
{
    public NuclearState? Nuclear { get; init; }
    public CivilizationEliminationState? Deletion { get; init; }
    public AttackResponseState? Response { get; init; }
}
public sealed partial class CombatContinuation
{
    public Operation Restore(CombatContinuationState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        if (state.Capture() != saved.Workspace)
        { throw new ArgumentException("Combat continuation workspace changed"); }
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(CombatContinuationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        PreparedCombat.ValidateState(saved.Combat);
        CombatWorkspace.ValidateState(saved.Workspace);
        bool initial = saved.Phase == CombatContinuationPhase.Initial;
        if (!Enum.IsDefined(saved.Phase) || string.IsNullOrEmpty(saved.Call)
            || (saved.Phase == CombatContinuationPhase.Completed) != saved.Result.HasValue || saved.Result is not (null or 0 or 1)
            || saved.NuclearDelivery && (saved.Actor is not null || saved.AiCity || saved.Result == 1)
            || !saved.NuclearDelivery && ((initial != (saved.Actor is null)) || saved.Phase == CombatContinuationPhase.Nuclear)
            || saved.Actor is { Value: >= EntityLimits.Units } || initial && saved.AiCity
            || !saved.NuclearDelivery && saved.Phase == CombatContinuationPhase.Response && !saved.AiCity
            || (saved.Phase == CombatContinuationPhase.Nuclear) != (saved.Nuclear is not null)
            || (saved.Phase == CombatContinuationPhase.Deletion) != (saved.Deletion is not null)
            || (saved.Phase == CombatContinuationPhase.Response) != (saved.Response is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || initial && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid combat continuation checkpoint"); }
        if (saved.Nuclear is { } nuclear)
        {
            NuclearEffects.ValidateState(nuclear);
            if (!nuclear.CheckSdi || nuclear.Attacker != saved.Combat.AttackerOwner || nuclear.Target != saved.Combat.Target
                || nuclear.Call != saved.Call + "/nuclear" || nuclear.Phase != NuclearPhase.Loss)
            { throw new ArgumentException("Combat nuclear child disagrees"); }
        }
        if (saved.Deletion is { } deletion)
        {
            CivilizationElimination.ValidateState(deletion);
            int loser = saved.NuclearDelivery ? saved.Combat.Attacker.Value : saved.Actor!.Value.Value;
            if (deletion.Result is not null || deletion.Frames[0] is not EliminationDeletionFrame root
                || root.Call != saved.Call + "/delete" || root.Deletion.Slot != loser || !root.Deletion.Notify || root.Deletion.Phase != UnitDeletionPhase.AfterCheck)
            { throw new ArgumentException("Combat deletion child disagrees"); }
        }
        if (saved.Response is { } response)
        {
            AttackResponse.ValidateState(response);
            if (!response.Started || response.Completed || response.Owner != saved.Combat.AttackerOwner || response.Target != saved.Combat.Target
                || response.Call != saved.Call + "/response")
            { throw new ArgumentException("Combat response child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && (detonation?.CanCapture ?? true) && (deletion?.CanCapture ?? true) && (reaction?.CanCapture ?? true);
        public CombatContinuationState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Combat continuation has no checkpoint boundary"); }
            var saved = new CombatContinuationState(combat, delivery, call, parent.Workspace.Capture(), phase, actor, aiCity, Result,
                new(failures.Select(error => error.Message)))
            { Nuclear = detonation?.Capture(), Deletion = deletion?.Capture(), Response = reaction?.Capture() };
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CombatContinuation parent, CombatContinuationState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Combat, saved.NuclearDelivery, saved.Call)
            { phase = saved.Phase, actor = saved.Actor, aiCity = saved.AiCity, Result = saved.Result };
            try
            {
                if (saved.Nuclear is { } nuclear)
                { op.detonation = parent.NuclearService.Restore(nuclear, restoreCreation); op.Pending = LossDecision(op.detonation.Pending); }
                if (saved.Deletion is { } deletion)
                { op.deletion = parent.RestoreDeletion(deletion, restoreCreation); op.Pending = LossDecision(op.deletion.Pending); }
                if (saved.Response is { } response)
                { op.reaction = parent.ResponseService.Restore(response, restoreCreation); op.Pending = ResponseDecision(op.reaction.Pending); }
                op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
