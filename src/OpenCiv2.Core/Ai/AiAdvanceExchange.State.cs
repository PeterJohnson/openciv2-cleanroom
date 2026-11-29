using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Ai;

public enum AiAdvanceExchangePhase { Initial, Grant, Completed }
public sealed record AiAdvanceTransfer(int Owner, int Advance, int Source);
public sealed record AiAdvanceExchangeState(int First, int Second, string Call, AiAdvanceExchangePhase Phase,
    OwnedList<AiAdvanceTransfer>? Selections, int Next, bool? Result, ResearchGrantState? Grant, OwnedList<string> PresentationFailures);

public sealed partial class AiAdvanceExchange
{
    public Operation Restore(AiAdvanceExchangeState saved)
    {
        ValidateState(saved);
        return new(this, saved.First, saved.Second, saved.Call, saved);
    }
    public static void ValidateState(AiAdvanceExchangeState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.First is < 0 or >= EntityLimits.Civilizations || saved.Second is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase) || saved.Next < 0
            || (saved.Phase == AiAdvanceExchangePhase.Initial) != (saved.Selections is null)
            || (saved.Phase == AiAdvanceExchangePhase.Grant) != (saved.Grant is not null)
            || (saved.Phase == AiAdvanceExchangePhase.Completed) != saved.Result.HasValue
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == AiAdvanceExchangePhase.Initial && (saved.Next != 0 || saved.PresentationFailures.Count != 0))
        { throw new ArgumentException("Invalid AI advance exchange checkpoint"); }
        if (saved.Selections is { } selections)
        {
            if (selections.Count > 2 || saved.Next > selections.Count
                || selections.Any(s => s is null || s.Advance is < 0 or >= RuleLimits.Advances || s.Owner == s.Source
                    || !((s.Owner == saved.First && s.Source == saved.Second) || (s.Owner == saved.Second && s.Source == saved.First)))
                || selections.Count == 2 && (selections[0].Owner != saved.First || selections[1].Owner != saved.Second || selections[0].Advance == selections[1].Advance)
                || saved.Phase == AiAdvanceExchangePhase.Completed && (saved.Next != selections.Count || saved.Result != (selections.Count != 0))
                || saved.Phase == AiAdvanceExchangePhase.Grant && saved.Next >= selections.Count)
            { throw new ArgumentException("Invalid retained AI advance selections"); }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            var selected = saved.Selections![saved.Next];
            if (grant.Civilization != selected.Owner || grant.Advance != selected.Advance || grant.Source != selected.Source || grant.SkipPedia
                || grant.Call != saved.Call + "/grant/" + saved.Next || grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Invalid AI advance exchange grant child"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing
            && first is >= 0 and < EntityLimits.Civilizations && second is >= 0 and < EntityLimits.Civilizations && (grant?.CanCapture ?? true);
        public AiAdvanceExchangeState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("AI advance exchange has no checkpoint boundary"); }
            var saved = new AiAdvanceExchangeState(first, second, call,
                Completed ? AiAdvanceExchangePhase.Completed : selections is null ? AiAdvanceExchangePhase.Initial : AiAdvanceExchangePhase.Grant,
                selections is null ? null : new(selections.Select(s => new AiAdvanceTransfer(s.Owner, s.Advance, s.Source))),
                next, Result, grant?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(AiAdvanceExchangeState saved)
        {
            selections = saved.Selections?.Select(s => (s.Owner, s.Advance, s.Source)).ToArray();
            next = saved.Next;
            Result = saved.Result;
            Completed = saved.Phase == AiAdvanceExchangePhase.Completed;
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Grant is { } child)
            { grant = parent.Grants.Restore(child); Pending = grant.Pending; }
        }
    }
}
