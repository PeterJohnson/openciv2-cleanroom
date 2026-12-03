using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed record DiplomaticAudienceOperationState(DiplomaticAudienceState Audience, InteractionSpec? Prepared);

public sealed partial class DiplomaticAudienceOperation
{
    public bool CanCapture => !disposed && !faulted && !advancing && completed is null && operation.CanCapture;
    public DiplomaticAudienceOperationState Capture()
    {
        if (!CanCapture)
        {
            throw new InvalidOperationException("Audience presentation has no checkpoint boundary");
        }

        var saved = new DiplomaticAudienceOperationState(operation.Capture(), window);
        ValidateState(saved);
        return saved;
    }
    public static void ValidateState(DiplomaticAudienceOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        DiplomaticAudience.ValidateState(saved.Audience);
        var choice = ContactCheckpointInteraction.Describe(saved.Audience);
        if (saved.Audience.Phase == AudiencePhase.Completed || (choice is null) != (saved.Prepared is null))
        {
            throw new ArgumentException("Invalid retained audience presentation");
        }

        if (saved.Prepared is { } prepared)
        {
            ContactCheckpointInteraction.Validate(choice, prepared);
        }
    }
    public static DiplomaticAudienceOperation Restore(DiplomaticAudience audiences, DiplomaticAudienceOperationState saved,
        Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec> intelligence)
    {
        ValidateState(saved);
        if (saved.Prepared is { } prepared && recipient(ContactCheckpointInteraction.Describe(saved.Audience)!.Observer) != prepared.Recipient)
        {
            throw new ArgumentException("Audience recipient changed");
        }

        var child = audiences.Restore(saved.Audience);
        return new(child, recipient, intelligence) { pending = child.Pending, window = saved.Prepared };
    }
}
