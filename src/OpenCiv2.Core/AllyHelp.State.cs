using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum AllyHelpPhase { Initial, Emissary, Demand, Bonus, Completed }
public sealed record AllyHelpState(int Ally, int Enemy, string Call, AllyHelpPhase Phase, int? Recipient,
    bool Admitted, bool Helped, OwnedList<string> PresentationFailures)
{
    public EmissaryReceptionState? Emissary { get; init; }
    public AllyHelpDecision? Offer { get; init; }
}
public sealed partial class AllyHelp
{
    public Operation Restore(AllyHelpState saved)
    {
        ValidateState(saved);
        return new(this, saved.Ally, saved.Enemy, saved.Call, saved);
    }
    public static void ValidateState(AllyHelpState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Ally is < 0 or >= EntityLimits.Civilizations || saved.Enemy is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.Recipient is < 0 or >= EntityLimits.Civilizations || (saved.Phase == AllyHelpPhase.Initial) != (saved.Recipient is null)
            || (saved.Phase == AllyHelpPhase.Emissary) != (saved.Emissary is not null)
            || saved.Phase is AllyHelpPhase.Emissary or AllyHelpPhase.Demand or AllyHelpPhase.Bonus && !saved.Admitted
            || saved.Helped && (saved.Phase != AllyHelpPhase.Completed || !saved.Admitted)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == AllyHelpPhase.Initial && (saved.Admitted || saved.PresentationFailures.Count != 0))
        { throw new ArgumentException("Invalid ally-help checkpoint"); }
        bool offer = saved.Offer switch
        {
            null => saved.Phase is AllyHelpPhase.Initial or AllyHelpPhase.Emissary or AllyHelpPhase.Completed,
            AllyHelpDecision.Demand d => saved.Phase == AllyHelpPhase.Demand && ValidRequest(d.Request) && d.Request.Payment == 0,
            AllyHelpDecision.Bonus b => saved.Phase == AllyHelpPhase.Bonus && ValidRequest(b.Request) && b.Request.Payment != 0,
            _ => false
        };
        if (!offer)
        { throw new ArgumentException("Invalid retained ally-help offer"); }
        if (saved.Emissary is { } emissary)
        {
            EmissaryReception.ValidateState(emissary);
            if (emissary.Actor != saved.Recipient || emissary.Counterpart != saved.Ally || emissary.Focus is not null
                || emissary.Call != saved.Call + "/emissary" || emissary.Accepted is not null || emissary.Pending is null)
            { throw new ArgumentException("Invalid ally-help emissary child"); }
        }
        bool ValidRequest(AllyHelpRequest? request) => request is not null && request.Recipient == saved.Recipient
            && ValidParty(request.Ally) && request.Ally.Civilization == saved.Ally && ValidParty(request.Enemy) && request.Enemy.Civilization == saved.Enemy;
        static bool ValidParty(DiplomaticParty? party) => party is not null && party.Civilization is >= 0 and < EntityLimits.Civilizations
            && party.Plural is not null && party.Adjective is not null;
    }
    public sealed partial class Operation
    {
        public bool CanCapture => cancellation == null && !disposed && !faulted && !advancing
            && ally is >= 0 and < EntityLimits.Civilizations && enemy is >= 0 and < EntityLimits.Civilizations
            && (local is null or >= 0 and < EntityLimits.Civilizations) && (reception?.CanCapture ?? true);
        public AllyHelpState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Ally help has no checkpoint boundary"); }
            var saved = new AllyHelpState(ally, enemy, call, phase, local, Admitted, Helped, new(failures.Select(error => error.Message)))
            { Offer = phase is AllyHelpPhase.Demand or AllyHelpPhase.Bonus ? Pending : null, Emissary = reception?.Capture() };
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(AllyHelpState saved)
        {
            phase = saved.Phase;
            local = saved.Recipient;
            Admitted = saved.Admitted;
            Helped = saved.Helped;
            Pending = saved.Offer;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Emissary is { } child)
            {
                reception = parent.Emissaries.Restore(child);
                Pending = new AllyHelpDecision.Emissary(reception.Pending!);
            }
        }
    }
}
