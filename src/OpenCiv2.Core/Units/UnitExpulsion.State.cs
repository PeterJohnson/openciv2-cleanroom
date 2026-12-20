using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public sealed record UnitExpulsionState(UnitSlot Original, UnitSlot Target, MovementContinuationState Movement, MovementStep Step,
    int Victim, string IncomingCityName, string GenericDiplomatName, string Call, bool Started, bool Completed,
    bool Stopped, bool Expelled, int? Choice, ExpulsionOffer? Offer, OwnedList<string> PresentationFailures);

public sealed partial class UnitExpulsion
{
    public Operation Restore(UnitExpulsionState saved, MovementContinuation movement)
    {
        ValidateState(saved);
        ArgumentNullException.ThrowIfNull(movement);
        if (movement.Capture() != saved.Movement)
        {
            throw new ArgumentException("Expulsion movement operands changed");
        }

        return Operation.Restore(this, saved, movement);
    }
    public static void ValidateState(UnitExpulsionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementContinuation.ValidateState(saved.Movement);
        ArgumentNullException.ThrowIfNull(saved.Step);
        if (saved.Original.Value >= EntityLimits.Units || saved.Target.Value >= EntityLimits.Units
            || saved.Step.Owner is < 0 or >= EntityLimits.Civilizations || saved.Victim is < 0 or >= EntityLimits.Civilizations
            || saved.IncomingCityName is null || saved.GenericDiplomatName is null || string.IsNullOrEmpty(saved.Call)
            || saved.Completed && !saved.Started || (saved.Offer is not null) != saved.Choice.HasValue
            || !saved.Started && saved.Offer is not null || saved.Started && !saved.Completed && (saved.Offer is null || saved.Choice != 0)
            || !saved.Completed && (saved.Stopped || saved.Expelled)
            || saved.Completed && (saved.Stopped != (saved.Choice is 0 or 2) || saved.Expelled != (saved.Choice == 0))
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || !saved.Completed && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid expulsion checkpoint"); }
        if (saved.Offer is { } offer && (offer.Actor != saved.Step.Owner || offer.Victim != saved.Victim
            || offer.Mover.Slot != saved.Original || offer.Target.Slot != saved.Target
            || offer.VictimAdjective is null || offer.TargetName is null || offer.ActorPlural is null))
        { throw new ArgumentException("Expulsion offer disagrees with its participants"); }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && applying == null && original.Value < EntityLimits.Units && target.Value < EntityLimits.Units
            && movement.Unit.Value < EntityLimits.Units && movement.UnitBound is >= 0 and <= EntityLimits.Units
            && step.Owner is >= 0 and < EntityLimits.Civilizations && victim is >= 0 and < EntityLimits.Civilizations;
        public UnitExpulsionState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Expulsion has no checkpoint boundary");
            }

            var saved = new UnitExpulsionState(original, target, movement.Capture(), step, victim, incomingCityName, genericDiplomatName, call,
                started, Completed, Stopped, Expelled, Choice, offer, new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(UnitExpulsion parent, UnitExpulsionState saved, MovementContinuation movement)
        {
            var op = new Operation(parent, saved.Original, saved.Target, movement, saved.Step, saved.Victim, saved.IncomingCityName, saved.GenericDiplomatName, saved.Call)
            {
                started = saved.Started,
                Completed = saved.Completed,
                Stopped = saved.Stopped,
                Expelled = saved.Expelled,
                Choice = saved.Choice,
                offer = saved.Offer,
                Pending = saved.Started && !saved.Completed ? saved.Offer : null
            };
            op.presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
            return op;
        }
    }
}
