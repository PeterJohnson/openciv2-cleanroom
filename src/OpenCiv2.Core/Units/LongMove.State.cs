using OpenCiv2.Contracts;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public sealed record LongMoveState(UnitSlot Unit, int Direction, bool LocalHuman, bool Started, bool Completed, LongMoveQuestion? Pending);

public sealed partial class LongMove
{
    public Operation Restore(LongMoveState saved)
    {
        ValidateState(saved);
        return Operation.Restore(world, saved);
    }
    public static void ValidateState(LongMoveState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Unit.Value >= EntityLimits.Units || saved.Completed && !saved.Started
            || (saved.Started && !saved.Completed) != (saved.Pending is not null)
            || saved.Pending is { } pending && (!saved.LocalHuman || pending.Actor is < 0 or >= EntityLimits.Civilizations
                || pending.Unit.Slot != saved.Unit || !pending.Unit.Token.Occupied))
        { throw new ArgumentException("Invalid long-move checkpoint"); }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && slot.Value < EntityLimits.Units;
        public LongMoveState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Long move has no checkpoint boundary");
            }

            var saved = new LongMoveState(slot, direction, localHuman, started, Completed, Pending);
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(GameState world, LongMoveState saved) =>
            new(world, saved.Unit, saved.Direction, saved.LocalHuman)
            { started = saved.Started, Completed = saved.Completed, Pending = saved.Pending };
    }
}
