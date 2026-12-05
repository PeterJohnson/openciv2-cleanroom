using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public sealed record AttackConfirmationState(int Actor, int Victim, Relationship ProtectedFlags, bool Started,
    bool Completed, bool Blocked, AttackWarning? Pending);

public sealed partial class AttackConfirmation
{
    public Operation Restore(AttackConfirmationState saved)
    { ValidateState(saved); return Operation.Restore(this, saved); }
    public static void ValidateState(AttackConfirmationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Victim is < 0 or >= EntityLimits.Civilizations
            || saved.Completed && !saved.Started || !saved.Completed && !saved.Blocked
            || (saved.Started && !saved.Completed) != (saved.Pending is not null))
        { throw new ArgumentException("Invalid attack confirmation checkpoint"); }
        if (saved.Pending is { } warning && (!Enum.IsDefined(warning.Kind) || warning.Actor is null || warning.Victim is null
            || warning.Actor.Civilization != saved.Actor || warning.Victim.Civilization != saved.Victim
            || warning.Actor.Plural is null || warning.Actor.Adjective is null || warning.Victim.Plural is null || warning.Victim.Adjective is null))
        { throw new ArgumentException("Attack warning disagrees with its participants"); }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && actor is >= 0 and < EntityLimits.Civilizations && victim is >= 0 and < EntityLimits.Civilizations;
        public AttackConfirmationState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Attack confirmation has no checkpoint boundary");
            }

            var saved = new AttackConfirmationState(actor, victim, protectedFlags, started, Completed, Blocked, Pending);
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(AttackConfirmation parent, AttackConfirmationState saved) =>
            new(parent, saved.Actor, saved.Victim, saved.ProtectedFlags)
            { started = saved.Started, Completed = saved.Completed, Blocked = saved.Blocked, Pending = saved.Pending };
    }
}
