using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed record GovernmentSelectionOperationState(int Civilization, ParticipantId Recipient, bool AllGovernments,
    RateHolds PreferenceHolds, InteractionSpec? Prepared, int Selected, CivilizationRateDecisionState? Rates);

public sealed partial class GovernmentSelectionOperation
{
    public bool CanCapture => !disposed && !faulted && !advancing && completed is null && (rates is null || rates.CanCapture);
    public GovernmentSelectionOperationState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Government selection has no checkpoint boundary"); }
        var saved = new GovernmentSelectionOperationState(owner, recipient, allGovernments, choices.Holds, decision, selected, rates?.Capture());
        ValidateState(saved);
        return saved;
    }
    public static GovernmentSelectionOperation Restore(IPreferenceWriter preferences, RateDecisionPreferences choices,
        GovernmentSelectionOperationState saved)
    {
        ValidateState(saved);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(choices);
        if (choices.Holds != saved.PreferenceHolds)
        { throw new ArgumentException("Government rate preference state must be restored by its owner"); }
        return new(saved.Civilization, saved.Recipient, preferences, choices, saved.AllGovernments)
        {
            decision = saved.Prepared,
            selected = saved.Selected,
            rates = saved.Rates is null ? null : CivilizationRateDecision.Restore(preferences, choices, saved.Rates)
        };
    }
    public static void ValidateState(GovernmentSelectionOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Civilization is < 0 or >= EntityLimits.Civilizations || saved.Recipient.Value == 0)
        { throw new ArgumentException("Invalid government selection identity"); }
        if (saved.Prepared is null)
        {
            if (saved.Selected != -1 || saved.Rates is not null)
            { throw new ArgumentException("Unstarted government selection contains children"); }
            return;
        }
        var values = saved.Prepared.Choices;
        if (values is null || values.Count == 0 || !values.SequenceEqual(values.Distinct().Order())
            || values.Any(g => g < (saved.AllGovernments ? 0 : 1) || g > 6)
            || saved.AllGovernments && !values.SequenceEqual(Enumerable.Range(0, 7)))
        { throw new ArgumentException("Invalid retained government choices"); }
        RetainedInteraction.Validate(saved.Prepared, saved.Recipient, values, true);
        if (saved.Rates is null)
        {
            if (saved.Selected != -1)
            { throw new ArgumentException("Selected government has no pending rate child"); }
            return;
        }
        CivilizationRateDecision.ValidateState(saved.Rates);
        if (saved.Selected <= 0 || !values.Contains(saved.Selected) || saved.Rates.Civilization != saved.Civilization
            || saved.Rates.Recipient != saved.Recipient || saved.Rates.DuringTurn || saved.Rates.Draft is null
            || saved.Rates.Government != saved.Selected || saved.Rates.PreferenceHolds != saved.PreferenceHolds)
        { throw new ArgumentException("Mismatched government rate child"); }
    }
}
