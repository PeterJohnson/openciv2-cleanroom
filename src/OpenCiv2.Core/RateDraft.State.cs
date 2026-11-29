namespace OpenCiv2.Core;

public sealed record RateDraftState(int Cap, RateValues Preferred, RateValues Selected, RateHolds Holds, bool LimitWarning);

public sealed partial class RateDraft
{
    public RateDraftState Capture() => new(Cap, Preferred, Selected, Holds, LimitWarning);
    public static RateDraft Restore(RateDraftState saved)
    {
        ValidateState(saved);
        return new(saved.Cap, saved.Preferred, saved.Holds, saved.LimitWarning) { Selected = saved.Selected };
    }
    public static void ValidateState(RateDraftState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Cap is not (6 or 7 or 8 or 10) || !Valid(saved.Preferred) || !Valid(saved.Selected))
        { throw new ArgumentException("Invalid prepared rate draft"); }
        // V02 preparation can retain negative luxury when the two normalized byte rates sum above ten.
        // Holds are full-width imported flags; do not normalize them or recompute preferred values.
        bool Valid(RateValues value) => value.Tax >= 0 && value.Tax <= saved.Cap
            && value.Science >= 0 && value.Science <= saved.Cap && value.Luxury <= saved.Cap
            && value.Luxury == 10 - value.Tax - value.Science;
    }
}
