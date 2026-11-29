using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed record CivilizationRateDecisionState(bool DuringTurn, int? Civilization, ParticipantId? Recipient,
    RateHolds PreferenceHolds, RateDraftState? Draft, RateReport Report, int Menu,
    int Government, int LiveTax, int LiveScience, InteractionSpec? Prepared);

public sealed partial class CivilizationRateDecision
{
    public bool CanCapture => !disposed && !faulted && !advancing && completed is null;
    public CivilizationRateDecisionState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Rate decision has no checkpoint boundary"); }
        var saved = new CivilizationRateDecisionState(duringTurn, civilization, recipient, choices.Holds,
            draft?.Capture(), report, menu, government, liveTax, liveScience, prepared);
        ValidateState(saved);
        return saved;
    }
    public static CivilizationRateDecision Restore(IPreferenceWriter preferences, RateDecisionPreferences choices,
        CivilizationRateDecisionState saved)
    {
        ValidateState(saved);
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(choices);
        if (choices.Holds != saved.PreferenceHolds)
        { throw new ArgumentException("Rate preference state must be restored by its owner"); }
        return new(preferences, choices, saved.DuringTurn, saved.Civilization, saved.Recipient)
        {
            draft = saved.Draft is null ? null : RateDraft.Restore(saved.Draft),
            report = saved.Report,
            menu = saved.Menu,
            government = saved.Government,
            liveTax = saved.LiveTax,
            liveScience = saved.LiveScience,
            prepared = saved.Prepared
        };
    }
    public static void ValidateState(CivilizationRateDecisionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Civilization.HasValue != saved.Recipient.HasValue || saved.Civilization is < 0 or >= EntityLimits.Civilizations
            || saved.Recipient is { Value: 0 } || saved.Menu is not (0 or 2 or 3 or 4 or 5))
        { throw new ArgumentException("Invalid rate decision identity or menu"); }
        if (saved.Draft is null)
        {
            if (saved.Prepared is not null || saved.Menu != 0 || saved.Report != default
                || saved.Government != 0 || saved.LiveTax != 0 || saved.LiveScience != 0)
            { throw new ArgumentException("Unstarted rate decision contains prepared state"); }
            return;
        }
        RateDraft.ValidateState(saved.Draft);
        if (saved.Prepared is null || saved.Government is < 0 or > byte.MaxValue
            || saved.LiveTax != saved.Draft.Preferred.Tax || saved.LiveScience != saved.Draft.Preferred.Science
            || saved.Report.Preview.Science < 1
            || saved.Draft.Cap != (saved.Government < 2 ? 6 : saved.Government == 2 ? 7 : saved.Government < 6 ? 8 : 10))
        { throw new ArgumentException("Invalid prepared rate decision"); }
        IEnumerable<int> offered = saved.Menu == 0 ? [1, 2, 3, 4, 5]
            : saved.Menu == 5 ? [0, 1, 2, 3] : Enumerable.Range(0, saved.Draft.Cap + 1);
        RetainedInteraction.Validate(saved.Prepared, saved.Recipient, offered, true);
    }
}
