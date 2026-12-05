using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

/// <summary>U02 shared operands, including the original slot bound and values changed by finish children.</summary>
public sealed record MovementContinuationState(UnitSlot Unit, int UnitBound, int Answer, MapPoint Origin,
    bool LocalHuman, bool WorkFlag, bool AttackDone, MovementOptions Options);

public sealed partial class MovementContinuation
{
    public MovementContinuationState Capture()
    {
        var saved = new MovementContinuationState(Unit, UnitBound, Answer, Origin, LocalHuman, WorkFlag, AttackDone, Options);
        ValidateState(saved);
        return saved;
    }
    public static void ValidateState(MovementContinuationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Unit.Value >= EntityLimits.Units || saved.UnitBound is < 0 or > EntityLimits.Units)
        { throw new ArgumentException("Invalid retained movement operands"); }
    }
    public static MovementContinuation Restore(MovementContinuationState saved)
    {
        ValidateState(saved);
        return new(saved.Unit, saved.UnitBound, saved.Origin)
        { Answer = saved.Answer, LocalHuman = saved.LocalHuman, WorkFlag = saved.WorkFlag, AttackDone = saved.AttackDone, Options = saved.Options };
    }
}
