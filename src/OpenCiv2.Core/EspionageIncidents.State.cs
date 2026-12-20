using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum EspionageIncidentPhase { Initial, Pretext, Completed }
/// <summary>V06 §11: retain the prepared pretext, then read the remaining incident and senate inputs live.</summary>
public sealed record EspionageIncidentState(int Actor, int Victim, string Call,
    EspionageIncidentPhase Phase = EspionageIncidentPhase.Initial, EspionagePretext? Pretext = null);

public sealed partial class EspionageIncidents
{
    public Operation Restore(EspionageIncidentState saved)
    { ValidateState(saved); return new(this, saved.Actor, saved.Victim, saved.Call, saved); }
    public static void ValidateState(EspionageIncidentState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Victim is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || (saved.Phase == EspionageIncidentPhase.Pretext) != (saved.Pretext is not null))
        { throw new ArgumentException("Invalid espionage incident checkpoint"); }
        if (saved.Pretext is { } pending && (pending.Actor is null || pending.Victim is null
            || pending.Actor.Civilization != saved.Actor || pending.Victim.Civilization != saved.Victim
            || pending.Actor.Plural is null || pending.Actor.Adjective is null || pending.Victim.Plural is null || pending.Victim.Adjective is null))
        { throw new ArgumentException("Espionage pretext does not match its participants"); }
    }
    public sealed partial class Operation
    {
        public EspionagePretext? Pending => Completed ? null : decision;
        public bool CanCapture => declaration == null && !faulted && !advancing && actor is >= 0 and < EntityLimits.Civilizations
            && victim is >= 0 and < EntityLimits.Civilizations && !string.IsNullOrEmpty(call);
        public EspionageIncidentState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Espionage incident has no checkpoint boundary"); }
            var saved = new EspionageIncidentState(actor, victim, call, Completed ? EspionageIncidentPhase.Completed
                : started ? EspionageIncidentPhase.Pretext : EspionageIncidentPhase.Initial, decision);
            ValidateState(saved);
            return saved;
        }
    }
}
