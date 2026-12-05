using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.Ai;

public sealed record AttackResponseState(int Owner, MapPoint Target, string Call, bool Started, bool Completed,
    UnitSlot? Paratrooper, int RetaskedUnits, ParadropState? Drop, OwnedList<string> PresentationFailures);

public sealed partial class AttackResponse
{
    public Operation Restore(AttackResponseState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    { ValidateState(saved); return Operation.Restore(this, saved, restoreCreation); }
    public static void ValidateState(AttackResponseState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool waiting = saved.Started && !saved.Completed;
        if (saved.Owner is < 0 or >= EntityLimits.Civilizations || string.IsNullOrEmpty(saved.Call)
            || saved.Completed && !saved.Started || waiting != (saved.Drop is not null)
            || waiting && saved.Paratrooper is null || saved.Paratrooper is { Value: >= EntityLimits.Units }
            || saved.RetaskedUnits is < 0 or > EntityLimits.Units
            || saved.RetaskedUnits != 0 && (!saved.Completed || saved.Paratrooper is not null)
            || !saved.Started && saved.Paratrooper is not null
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || (!saved.Completed || saved.Paratrooper is null) && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid attack-response checkpoint"); }
        if (saved.Drop is { } drop)
        {
            Paradrop.ValidateState(drop);
            if (drop.Original != saved.Paratrooper || drop.Target != saved.Target || drop.Call != saved.Call + "/paradrop"
                || drop.Player || drop.Entry?.Owner != saved.Owner || drop.Phase is ParadropPhase.Initial or ParadropPhase.Completed)
            { throw new ArgumentException("Attack-response paradrop child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && (child?.CanCapture ?? true);
        public AttackResponseState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Attack response has no checkpoint boundary"); }
            var saved = new AttackResponseState(owner, target, call, started, Completed, Paratrooper, RetaskedUnits,
                child?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(AttackResponse parent, AttackResponseState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Owner, saved.Target, saved.Call)
            { started = saved.Started, Completed = saved.Completed, Paratrooper = saved.Paratrooper, RetaskedUnits = saved.RetaskedUnits };
            try
            {
                if (saved.Drop is { } drop)
                { op.child = parent.Drop.Restore(drop, restoreCreation); }
                op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
