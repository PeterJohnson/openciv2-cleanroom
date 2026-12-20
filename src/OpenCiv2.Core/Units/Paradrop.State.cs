using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;

namespace OpenCiv2.Core.Units;

public enum ParadropPhase { Initial, Attack, Capture, Revelation, Completed }
public sealed record ParadropEntry(int Owner, MapPoint Origin, int Range, int? TargetOwner, CitySlot? City);
public sealed record ParadropState(UnitSlot Original, UnitSlot Actor, MapPoint Target, string Call, bool Player,
    ParadropPhase Phase, bool Landed, ParadropEntry? Entry, OwnedList<string> PresentationFailures)
{
    public AttackConfirmationState? Attack { get; init; }
    public CityCaptureState? Capture { get; init; }
    public UnitRevelationState? Revelation { get; init; }
}

public sealed partial class Paradrop
{
    public Operation Restore(ParadropState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    { ValidateState(saved); return Operation.Restore(this, saved, restoreCreation); }
    public static void ValidateState(ParadropState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool admitted = saved.Phase is ParadropPhase.Attack or ParadropPhase.Capture or ParadropPhase.Revelation;
        if (!Enum.IsDefined(saved.Phase) || string.IsNullOrEmpty(saved.Call) || saved.Original.Value >= EntityLimits.Units || saved.Actor.Value >= EntityLimits.Units
            || admitted && saved.Entry is null || saved.Phase == ParadropPhase.Initial && saved.Entry is not null
            || saved.Landed && (saved.Entry is null || saved.Phase is ParadropPhase.Initial or ParadropPhase.Attack)
            || !saved.Landed && saved.Phase is ParadropPhase.Capture or ParadropPhase.Revelation
            || (saved.Phase is ParadropPhase.Initial or ParadropPhase.Attack or ParadropPhase.Capture || !saved.Landed) && saved.Actor != saved.Original
            || saved.Actor != saved.Original && (saved.Entry?.City is null || saved.Entry.TargetOwner == saved.Entry.Owner)
            || (saved.Phase == ParadropPhase.Attack) != (saved.Attack is not null)
            || (saved.Phase == ParadropPhase.Capture) != (saved.Capture is not null)
            || (saved.Phase == ParadropPhase.Revelation) != (saved.Revelation is not null)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase is ParadropPhase.Initial or ParadropPhase.Attack && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid paradrop checkpoint"); }
        if (saved.Entry is { } entry && (entry.Owner is < 0 or >= EntityLimits.Civilizations || entry.TargetOwner is < 0 or >= EntityLimits.Civilizations
            || entry.Range is < 0 or > byte.MaxValue || entry.City is { Value: >= EntityLimits.Cities } || entry.City is not null && entry.TargetOwner is null))
        { throw new ArgumentException("Invalid admitted paradrop operands"); }
        if (saved.Attack is { } attack)
        {
            AttackConfirmation.ValidateState(attack);
            if (!attack.Started || attack.Completed || saved.Entry!.City is null || attack.Actor != saved.Entry.Owner
                || attack.Victim != saved.Entry.TargetOwner || attack.Actor == attack.Victim || attack.ProtectedFlags != ProtectedRelations)
            { throw new ArgumentException("Paradrop attack child disagrees"); }
        }
        if (saved.Capture is { } capture)
        {
            CityCapture.ValidateState(capture);
            // C09's Number is mutable notice state, not the original range argument after entry.
            if (saved.Entry!.City != capture.City || saved.Entry.TargetOwner == saved.Entry.Owner || capture.NewOwner != saved.Entry.Owner
                || capture.Mode != 0 || capture.Incited || capture.Call != saved.Call + "/capture"
                || capture.Phase is CityCapturePhase.Initial or CityCapturePhase.Completed)
            { throw new ArgumentException("Paradrop capture child disagrees"); }
        }
        if (saved.Revelation is { } revelation)
        {
            UnitRevelation.ValidateState(revelation);
            if (revelation.Slot != saved.Actor.Value || !revelation.AllowContact || revelation.Call != saved.Call + "/revelation"
                || revelation.Phase is UnitRevelationPhase.Initial or UnitRevelationPhase.Completed)
            { throw new ArgumentException("Paradrop revelation child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => landing == null && !disposed && !faulted && !advancing && (attack?.CanCapture ?? true) && (capture?.CanCapture ?? true) && (revelation?.CanCapture ?? true);
        public ParadropState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Paradrop has no checkpoint boundary"); }
            var saved = new ParadropState(original, actor, target, call, player, phase, Landed, entry, new(failures.Select(error => error.Message)))
            { Attack = attack?.Capture(), Capture = capture?.Capture(), Revelation = revelation?.Capture() };
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(Paradrop parent, ParadropState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Original, saved.Target, saved.Call, saved.Player)
            { actor = saved.Actor, phase = saved.Phase, Landed = saved.Landed, entry = saved.Entry };
            try
            {
                if (saved.Attack is { } attack)
                { op.attack = parent.Confirmation.Restore(attack); op.Pending = op.attack.Pending is { } warning ? new ParadropDecision.Attack(warning) : null; }
                if (saved.Capture is { } capture)
                { op.capture = parent.CaptureCities.Restore(capture, restoreCreation); op.Pending = CaptureDecision(op.capture.Pending); }
                if (saved.Revelation is { } revelation)
                { op.revelation = parent.Revelation.Restore(revelation); op.Pending = ContactDecision(op.revelation.Pending); }
                op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
