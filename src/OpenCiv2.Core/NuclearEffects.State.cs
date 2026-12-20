using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum NuclearPhase { Initial, Loss, Completed }
/// <summary>U07 unit-pass position and actual whole-stack loss; the blast starts only after the scan completes.</summary>
public sealed record NuclearState(int Attacker, MapPoint Target, bool CheckSdi, string Call, NuclearPhase Phase,
    int Index, int First, int? Result, CivilizationEliminationState? Loss, OwnedList<string> PresentationFailures);

public sealed partial class NuclearEffects
{
    public Operation Restore(NuclearState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    { ValidateState(saved); return Operation.Restore(this, saved, restoreCreation); }
    public static void ValidateState(NuclearState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool waiting = saved.Phase == NuclearPhase.Loss;
        if (!Enum.IsDefined(saved.Phase) || saved.Attacker is < 0 or >= EntityLimits.Civilizations || string.IsNullOrEmpty(saved.Call)
            || saved.Result is not (null or 0 or 1) || (saved.Phase == NuclearPhase.Completed) != saved.Result.HasValue
            || waiting != (saved.Loss is not null) || (waiting ? saved.First is < 0 or >= EntityLimits.Units : saved.First != -1)
            || saved.Index is < 0 or > 9 || waiting && saved.Index > 8
            || saved.Result == 1 && saved.Index != 9 || saved.Result == 0 && (saved.Index != 0 || !saved.CheckSdi)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase == NuclearPhase.Initial && (saved.Index != 0 || saved.PresentationFailures.Count != 0))
        { throw new ArgumentException("Invalid nuclear action checkpoint"); }
        if (saved.Loss is { } loss)
        {
            CivilizationElimination.ValidateState(loss);
            if (loss.Result is not null || loss.Frames[0] is not EliminationLossFrame root || root.Call != saved.Call + "/tile/" + saved.Index
                || root.Loss.Kind != UnitLossKind.Stack || !root.Loss.Sync || root.Loss.Slot != saved.First || root.Loss.Phase != UnitLossPhase.StackDeletion)
            { throw new ArgumentException("Nuclear stack-loss child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && drained == null && (child?.CanCapture ?? true);
        public NuclearState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Nuclear action has no checkpoint boundary");
            }

            var saved = new NuclearState(attacker, target, checkSdi, call, Result is not null ? NuclearPhase.Completed : started ? NuclearPhase.Loss : NuclearPhase.Initial,
                index, first, Result, child?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(NuclearEffects parent, NuclearState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Attacker, saved.Target, saved.CheckSdi, saved.Call)
            { started = saved.Phase != NuclearPhase.Initial, index = saved.Index, first = saved.First, Result = saved.Result };
            if (saved.Loss is { } loss)
            {
                op.child = parent.RestoreLoss(loss, restoreCreation);
            }

            op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
            return op;
        }
    }
}
