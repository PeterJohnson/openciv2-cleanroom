using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public sealed record LandfallState(UnitSlot Ship, MovementContinuationState Movement, bool Started, bool Completed,
    bool Restart, UnitSlot? Passenger, LandfallChoice? Pending);

public sealed partial class TransportMovement
{
    public LandfallOperation RestoreLandfall(LandfallState saved, MovementContinuation movement)
    {
        ValidateLandfallState(saved);
        ArgumentNullException.ThrowIfNull(movement);
        if (movement.Capture() != saved.Movement)
        {
            throw new ArgumentException("Landfall movement operands changed");
        }

        return LandfallOperation.Restore(this, saved, movement);
    }
    public static void ValidateLandfallState(LandfallState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementContinuation.ValidateState(saved.Movement);
        if (saved.Ship.Value >= EntityLimits.Units || saved.Passenger is { } passenger && passenger.Value >= EntityLimits.Units
            || saved.Completed && !saved.Started || saved.Restart && (!saved.Completed || saved.Passenger is null)
            || (saved.Started && !saved.Completed) != (saved.Pending is not null)
            || !saved.Started && saved.Passenger is not null || saved.Pending is not null && saved.Passenger is null)
        { throw new ArgumentException("Invalid landfall checkpoint"); }
        if (saved.Pending is { } pending && (pending.Ship.Slot != saved.Ship || pending.Actor is < 0 or >= EntityLimits.Civilizations || pending.ShipName is null))
        { throw new ArgumentException("Landfall question disagrees with its ship"); }
    }
    public sealed partial class LandfallOperation
    {
        public LandfallChoice? Pending => pending;
        public bool CanCapture => !disposed && !faulted && !advancing && ship.Value < EntityLimits.Units
            && movement.Unit.Value < EntityLimits.Units && movement.UnitBound is >= 0 and <= EntityLimits.Units;
        public LandfallState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Landfall has no checkpoint boundary");
            }

            var saved = new LandfallState(ship, movement.Capture(), started, Completed, Restart, passenger, pending);
            ValidateLandfallState(saved);
            return saved;
        }
        internal static LandfallOperation Restore(TransportMovement parent, LandfallState saved, MovementContinuation movement) =>
            new(parent, saved.Ship, movement)
            { started = saved.Started, Completed = saved.Completed, Restart = saved.Restart, passenger = saved.Passenger, pending = saved.Pending };
    }
}
