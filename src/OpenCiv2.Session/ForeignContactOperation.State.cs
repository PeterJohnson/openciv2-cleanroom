using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed record ForeignContactOperationState(int Actor, int Target, string Call, bool Started,
    bool PermissionFailed, ScenarioPermissionState? Permission, InteractionSpec? Prepared,
    InteractionSpec? Denied, DiplomaticAudienceOperationState? Audience);

public sealed partial class ForeignContactOperation
{
    public bool CanCapture => !disposed && !faulted && !advancing && completed is null
        && (permission?.CanCapture ?? true) && (audience?.CanCapture ?? true);
    public ForeignContactOperationState Capture()
    {
        if (!CanCapture)
        {
            throw new InvalidOperationException("Foreign contact has no checkpoint boundary");
        }

        var saved = new ForeignContactOperationState(actor, target, call, started, permissionFailed,
            permission?.Capture(), window, denied, audience?.Capture());
        ValidateState(saved);
        return saved;
    }
    public static void ValidateState(ForeignContactOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Actor is <= 0 or >= EntityLimits.Civilizations || saved.Target is <= 0 or >= EntityLimits.Civilizations
            || saved.Actor == saved.Target || string.IsNullOrEmpty(saved.Call))
        {
            throw new ArgumentException("Invalid foreign contact identity");
        }

        int children = (saved.Permission is null ? 0 : 1) + (saved.Denied is null ? 0 : 1) + (saved.Audience is null ? 0 : 1);
        if ((saved.Started ? children != 1 : children != 0 || saved.PermissionFailed)
            || saved.Prepared is not null && saved.Permission is null)
        {
            throw new ArgumentException("Invalid foreign contact progress");
        }

        if (saved.Permission is { } permission)
        {
            ScenarioPermissionActions.ValidateState(permission);
            if (permission.First != saved.Actor || permission.Second != saved.Target || permission.Schism
                || permission.Call != saved.Call + "/permission" || permission.Allowed is not null || saved.PermissionFailed)
            {
                throw new ArgumentException("Invalid foreign contact permission");
            }

            var choice = ContactCheckpointInteraction.Describe(permission);
            if ((choice is null) != (saved.Prepared is null))
            {
                throw new ArgumentException("Missing foreign contact event presentation");
            }

            if (saved.Prepared is { } prepared)
            {
                ContactCheckpointInteraction.Validate(choice, prepared);
            }
        }
        if (saved.Denied is { } denied)
        {
            RetainedInteraction.Validate(denied, denied.Recipient is { Value: > 0 } ? denied.Recipient
                : throw new ArgumentException("Missing veto recipient"), [0], true);
        }

        if (saved.Audience is { } audience)
        {
            DiplomaticAudienceOperation.ValidateState(audience);
            if (audience.Audience.Actor != saved.Actor || audience.Audience.Other != saved.Target
                || !audience.Audience.PlayerInitiated || audience.Audience.Call != saved.Call + "/audience"
                || audience.Audience.Focus != new MapPoint(-1, -1))
            {
                throw new ArgumentException("Invalid foreign contact audience");
            }
        }
        if (saved.Permission is null && saved.Prepared is not null)
        {
            throw new ArgumentException("Orphaned foreign contact event presentation");
        }
    }
    public static ForeignContactOperation Restore(ScenarioPermissionActions permissions, DiplomaticAudience audiences,
        Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec> intelligence, ForeignContactOperationState saved)
    {
        ValidateState(saved);
        if (saved.Denied is { } denied && denied.Recipient != recipient(saved.Actor)
            || saved.Prepared is { } prepared && prepared.Recipient != recipient(ContactCheckpointInteraction.Describe(saved.Permission!)!.Observer))
        {
            throw new ArgumentException("Foreign contact recipient changed");
        }

        return new(saved.Actor, saved.Target, permissions, audiences, recipient, intelligence, saved.Call)
        {
            started = saved.Started,
            permissionFailed = saved.PermissionFailed,
            permission = saved.Permission is null ? null : permissions.Restore(saved.Permission),
            window = saved.Prepared,
            denied = saved.Denied,
            audience = saved.Audience is null ? null : DiplomaticAudienceOperation.Restore(audiences, saved.Audience, recipient, intelligence)
        };
    }
}
