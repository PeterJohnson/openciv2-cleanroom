using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

public enum ForeignMinisterView { Contacts, Intelligence, Attitude, Advances, Advance }
public sealed record ForeignMinisterOperationState(ForeignMinisterView View, ForeignMinisterReport? Foreign,
    EmbassyReport? Embassy, InteractionSpec? Chooser, InteractionSpec? Prompt, InteractionSpec? EmbassyPrompt,
    InteractionSpec? AdvancesPrompt, int? Target, int Preparation, ForeignContactOperationState? Meeting);

public sealed partial class ForeignMinisterOperation
{
    public bool CanCapture => !disposed && !faulted && !advancing && completed is null && (meeting?.CanCapture ?? true);
    public ForeignMinisterOperationState Capture()
    {
        if (!CanCapture)
        {
            throw new InvalidOperationException("Foreign report has no checkpoint boundary");
        }

        var saved = new ForeignMinisterOperationState(view, foreign, embassy, chooser, prompt, embassyPrompt,
            advancesPrompt, target, preparation, meeting?.Capture());
        ValidateState(saved);
        return saved;
    }
    public static ForeignMinisterOperation Restore(DiplomaticReports reports, Func<int, string, ForeignContactOperation> contact,
        Func<ForeignContactOperationState, ForeignContactOperation> restoreContact, ForeignMinisterOperationState saved)
    {
        ValidateState(saved);
        ForeignDisplay.Attach(saved.Chooser, saved.Foreign, null);
        ForeignDisplay.Attach(saved.EmbassyPrompt, null, saved.Embassy);
        ForeignDisplay.Notice(saved.AdvancesPrompt, ForeignMinisterView.Advances);
        ForeignDisplay.Pending(saved.Prompt, saved);
        return new(reports, contact)
        {
            view = saved.View,
            foreign = saved.Foreign,
            embassy = saved.Embassy,
            chooser = saved.Chooser,
            prompt = saved.Prompt,
            embassyPrompt = saved.EmbassyPrompt,
            advancesPrompt = saved.AdvancesPrompt,
            target = saved.Target,
            preparation = saved.Preparation,
            meeting = saved.Meeting is null ? null : restoreContact(saved.Meeting)
        };
    }
    public static void ValidateState(ForeignMinisterOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (!Enum.IsDefined(saved.View))
        {
            throw new ArgumentException("Invalid foreign report view");
        }

        if (saved.Foreign is not { } report)
        {
            if (saved.View != ForeignMinisterView.Contacts || saved.Embassy is not null || saved.Chooser is not null || saved.Prompt is not null
                || saved.EmbassyPrompt is not null || saved.AdvancesPrompt is not null || saved.Target is not null
                || saved.Preparation != 0 || saved.Meeting is not null)
            {
                throw new ArgumentException("Unstarted foreign report contains prepared state");
            }

            return;
        }
        if (report.Actor is < 0 or >= EntityLimits.Civilizations || report.Contacts is null || saved.Preparation <= 0
            || saved.Chooser is null || saved.Prompt is null || saved.Chooser.Recipient is not { Value: > 0 })
        {
            throw new ArgumentException("Invalid prepared foreign report");
        }

        int previous = 0;
        foreach (var row in report.Contacts)
        {
            if (row is null)
            {
                throw new ArgumentException("Missing foreign contact");
            }

            ValidateContact(row.Contact);
            if (row.Contact.Civilization <= previous || row.Contact.Civilization == report.Actor
                || row.MilitaryCount is not null && row.Gold is null)
            {
                throw new ArgumentException("Invalid ordered foreign contacts");
            }

            previous = row.Contact.Civilization;
        }
        var ids = report.Contacts.Select(row => row.Contact.Civilization).ToArray();
        var recipient = saved.Chooser.Recipient;
        RetainedInteraction.Validate(saved.Chooser, recipient, ids.Concat(ids.Select(c => c + EntityLimits.Civilizations))
            .Concat(ids.Select(c => c + 2 * EntityLimits.Civilizations)).Concat([0, -1]), true);
        if (saved.View == ForeignMinisterView.Contacts)
        {
            if (saved.Target is not null || saved.Embassy is not null || saved.EmbassyPrompt is not null || saved.AdvancesPrompt is not null
                || saved.Prompt != saved.Chooser)
            {
                throw new ArgumentException("Invalid foreign chooser state");
            }
        }
        else if (saved.Target is not { } target || !ids.Contains(target) || saved.Meeting is not null)
        {
            throw new ArgumentException("Invalid foreign report selection");
        }

        if (saved.Embassy is { } embassy)
        {
            ValidateEmbassy(embassy);
            if (embassy.Actor != report.Actor || embassy.Contact.Civilization != saved.Target
                || saved.View is ForeignMinisterView.Contacts or ForeignMinisterView.Attitude || saved.EmbassyPrompt is null)
            {
                throw new ArgumentException("Invalid captured embassy selection");
            }

            RetainedInteraction.Validate(saved.EmbassyPrompt, recipient, embassy.Advances.Count == 0 ? [-2, 0, -1] : [-2, 3, 0, -1], true);
        }
        else if (saved.EmbassyPrompt is not null && saved.EmbassyPrompt != saved.Prompt || saved.AdvancesPrompt is not null)
        {
            throw new ArgumentException("Orphaned embassy navigation");
        }

        switch (saved.View)
        {
            case ForeignMinisterView.Intelligence:
                if (saved.AdvancesPrompt is not null || saved.Embassy is not null && saved.Prompt != saved.EmbassyPrompt)
                {
                    throw new ArgumentException("Invalid intelligence presentation");
                }

                if (saved.Embassy is null)
                {
                    RetainedInteraction.Validate(saved.Prompt, recipient, [0, -1], true);
                }

                break;
            case ForeignMinisterView.Attitude:
                if (saved.EmbassyPrompt is not null || saved.AdvancesPrompt is not null)
                {
                    throw new ArgumentException("Attitude draft contains intelligence navigation");
                }

                RetainedInteraction.Validate(saved.Prompt, recipient, Enumerable.Range(0, 9).Concat([-2, -1]), true);
                break;
            case ForeignMinisterView.Advances:
            case ForeignMinisterView.Advance:
                if (saved.Embassy is not { Advances.Count: > 0 } known || saved.AdvancesPrompt is null)
                {
                    throw new ArgumentException("Missing retained advance list");
                }

                RetainedInteraction.Validate(saved.AdvancesPrompt, recipient, known.Advances.Select(a => 100 + a.Advance).Concat([0, -1]), true);
                if (saved.View == ForeignMinisterView.Advances)
                {
                    if (saved.Prompt != saved.AdvancesPrompt)
                    {
                        throw new ArgumentException("Invalid advance-list presentation");
                    }
                }
                else
                {
                    var subject = EncyclopediaSubject.FromTarget(saved.Prompt.Target);
                    if (subject is not { Kind: EncyclopediaSubjectKind.Advance } || !known.Advances.Any(a => a.Advance == subject.Slot))
                    {
                        throw new ArgumentException("Invalid retained advance reference");
                    }

                    RetainedInteraction.Validate(saved.Prompt, recipient, [0, -1], true, target: saved.Prompt.Target);
                }
                break;
        }
        if (saved.Meeting is { } meeting)
        {
            ForeignContactOperation.ValidateState(meeting);
            if (meeting.Actor != report.Actor || !ids.Contains(meeting.Target))
            {
                throw new ArgumentException("Invalid selected foreign meeting");
            }
        }
    }
    private static void ValidateContact(DiplomaticReportContact contact)
    {
        if (contact is null || contact.Civilization is <= 0 or >= EntityLimits.Civilizations || contact.Title is null
            || contact.Leader is null || contact.Name is null || contact.Attitude is null || contact.AttitudeCategory is < 0 or > 8
            || !Enum.IsDefined(contact.Treaty))
        {
            throw new ArgumentException("Invalid captured diplomatic contact");
        }
    }
    private static void ValidateEmbassy(EmbassyReport report)
    {
        ValidateContact(report.Contact);
        if (report.GovernmentName is null || (int)report.Government is < 0 or >= RuleLimits.Governments
            || report.Research is < 0 or >= RuleLimits.Advances || report.Research.HasValue != (report.ResearchName is not null)
            || report.Relations is null || report.Advances is null || report.Cities is null)
        {
            throw new ArgumentException("Invalid captured embassy report");
        }

        int previous = 0;
        foreach (var row in report.Relations)
        {
            if (row is null || row.Civilization <= previous || row.Civilization >= EntityLimits.Civilizations
                || row.Civilization == report.Contact.Civilization || row.Title is null || row.Leader is null || row.Name is null || !Enum.IsDefined(row.Treaty))
            {
                throw new ArgumentException("Invalid captured embassy relations");
            }

            previous = row.Civilization;
        }
        previous = -1;
        foreach (var row in report.Advances)
        {
            if (row is null || row.Advance <= previous || row.Advance >= RuleLimits.Advances || row.Name is null)
            {
                throw new ArgumentException("Invalid captured embassy advances");
            }

            previous = row.Advance;
        }
        previous = -1;
        foreach (var row in report.Cities)
        {
            if (row is null || row.City.Slot.Value <= previous || row.City.Slot.Value >= EntityLimits.Cities || !row.City.Token.Occupied || row.Name is null)
            {
                throw new ArgumentException("Invalid captured embassy cities");
            }

            previous = row.City.Slot.Value;
        }
    }
}
