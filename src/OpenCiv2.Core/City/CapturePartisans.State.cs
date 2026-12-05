using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

public enum CapturePartisansPhase { Initial, Creation, Completed }
/// <summary>C09: retained count/threshold and selected site precede the actual U01/W03 child.</summary>
public sealed record CapturePartisansState(CitySlot City, int NewOwner, int OldOwner, MapPoint Center,
    int Mode, string OriginalName, string Call, CapturePartisansPhase Phase, int Count, int Threshold,
    int Attempt, int Made, MapPoint Best, UnitSlot? LastCreation, int? Result,
    UnitCreationState? Creation, OwnedList<string> PresentationFailures);

public sealed partial class CapturePartisans
{
    public Operation Restore(CapturePartisansState saved)
    {
        ValidateState(saved);
        return new(this, saved);
    }
    public static void ValidateState(CapturePartisansState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.City.Value >= EntityLimits.Cities || saved.NewOwner is < 0 or >= EntityLimits.Civilizations
            || saved.OldOwner is < 0 or >= EntityLimits.Civilizations || saved.OriginalName is null
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.Threshold < 0 || saved.Attempt < 0 || saved.Made < 0 || saved.Made > saved.Attempt
            || saved.LastCreation is { } last && last.Value >= EntityLimits.Units
            || saved.Made == 0 && saved.LastCreation is not null
            || (saved.Phase == CapturePartisansPhase.Creation) != (saved.Creation is not null)
            || (saved.Phase == CapturePartisansPhase.Completed) != (saved.Result is not null)
            || saved.Phase == CapturePartisansPhase.Completed && (saved.Result != saved.Made || saved.Attempt != Math.Max(0, saved.Count))
            || saved.Phase == CapturePartisansPhase.Creation && saved.Attempt >= saved.Count
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase == CapturePartisansPhase.Initial && (saved.Count != 0 || saved.Threshold != 0 || saved.Attempt != 0
                || saved.Made != 0 || saved.Best != default || saved.LastCreation is not null || saved.PresentationFailures.Count != 0))
        { throw new ArgumentException("Invalid partisan checkpoint"); }
        if (saved.Creation is { } child)
        {
            UnitCreation.ValidateState(child);
            if (child.Type.Value != UnitTypeIds.Partisans || child.Owner.Value != saved.OldOwner || child.Position != saved.Best
                || child.Call != saved.Call + "/attempt/" + saved.Attempt || child.Phase != UnitCreationPhase.Revelation)
            { throw new ArgumentException("Partisan creation child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => Retained && !disposed && !faulted && !advancing && city.Value < EntityLimits.Cities
            && newOwner is >= 0 and < EntityLimits.Civilizations && oldOwner is >= 0 and < EntityLimits.Civilizations
            && originalName is not null && (child?.CanCapture ?? true);
        internal Operation(CapturePartisans parent, CapturePartisansState saved)
            : this(parent, saved.City, saved.NewOwner, saved.OldOwner, saved.Center, saved.Mode, saved.OriginalName, saved.Call, true)
        {
            started = saved.Phase != CapturePartisansPhase.Initial;
            count = saved.Count;
            threshold = saved.Threshold;
            attempt = saved.Attempt;
            made = saved.Made;
            best = saved.Best;
            lastCreation = saved.LastCreation;
            Result = saved.Result;
            failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
            if (saved.Creation is { } creation)
            { child = parent.RestoreCreation(creation); Pending = child.Pending; }
        }
        public CapturePartisansState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Partisans have no checkpoint boundary"); }
            var saved = new CapturePartisansState(city, newOwner, oldOwner, center, mode, originalName, call,
                Result is not null ? CapturePartisansPhase.Completed : started ? CapturePartisansPhase.Creation : CapturePartisansPhase.Initial,
                count, threshold, attempt, made, best, lastCreation, Result, child?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
    }
}
