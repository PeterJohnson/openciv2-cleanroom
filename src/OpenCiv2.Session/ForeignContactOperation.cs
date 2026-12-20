using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>P07 §10 local Contact action. Its S02 veto precedes contact publication;
/// the subsequent V05 audience retains its own independently required entry check.</summary>
public sealed partial class ForeignContactOperation(int actor, int target, ScenarioPermissionActions permissions,
    DiplomaticAudience audiences, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec> intelligence, string call) : IContinuation
{
    private ScenarioPermissionActions.Operation? permission;
    private DiplomaticAudienceOperation? audience;
    private InteractionSpec? window, denied;
    private OperationStep? completed;
    private bool started, permissionFailed, disposed, faulted, advancing;

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        {
            throw new InvalidOperationException("A failed foreign contact cannot resume");
        }

        if (completed is not null)
        {
            return completed;
        }

        advancing = true;
        try
        {
            if (denied is not null)
            {
                if (input.Kind == OperationInputKind.Choice && input.Choice == 0
                    || input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
                {
                    return completed = Finish(new());
                }

                return new(CommandStatus.AwaitingInteraction, Interaction: denied);
            }
            if (audience is not null)
            {
                return ResumeAudience(context, input);
            }

            if (!started)
            {
                if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
                {
                    return completed = new(CommandStatus.Cancelled, Code: "cancelled");
                }

                if (context.World.Globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat) && context.World.NetworkDecisions == null)
                {
                    throw new InvalidOperationException("Foreign contact requires a local game owner");
                }

                ArgumentException.ThrowIfNullOrEmpty(call);
                if (!Available(context))
                {
                    return completed = new(CommandStatus.Failed, Code: "civilization_not_available");
                }

                started = true;
                if (context.World.Events.Loaded)
                {
                    permission = permissions.BeginNegotiation(actor, target, call + "/permission");
                }
            }
            if (permission is not null)
            {
                var previous = permission.Pending;
                var pending = permission.Resume(LifecycleInteraction.ResearchReply(previous, input));
                if (!ReferenceEquals(previous, pending))
                {
                    window = null;
                }

                context.Publish();
                if (permission.Allowed is null)
                {
                    if (pending is null)
                    {
                        return new(CommandStatus.Pending) { ReadyToContinue = true };
                    }

                    return new(CommandStatus.AwaitingInteraction, Interaction:
                        window ??= LifecycleInteraction.Prompt(context, pending, recipient, ref window, intelligence));
                }
                bool allowed = permission.Allowed.Value;
                permissionFailed = permission.PresentationFailures.Count != 0;
                permission.Dispose();
                permission = null;
                window = null;
                if (!allowed)
                {
                    denied = new(ForeignText.Read(context, ForeignTextKind.NegotiationDenied, "Scenario rules prohibit this negotiation."), recipient(actor), null, new([0]))
                    { Options = new([new(0, ForeignText.Read(context, ForeignTextKind.Close, "Close"))]) };
                    ForeignDisplay.Notice(denied, ForeignMinisterView.Intelligence, true);
                    return new(CommandStatus.AwaitingInteraction, Interaction: denied);
                }
            }
            // Permission actions can destroy a participant. Preserve their effects and stop
            // before reading a vanished civilization or opening its audience.
            if (!Available(context))
            {
                return completed = new(CommandStatus.Failed, Code: "civilization_not_available");
            }
            // P07's outer handshake condition reduces to !human(actor) in local modes.
            // Human-to-human hotseat contact therefore follows the local audience branch.
            if (!context.World.Globals.HumanPlayers.Contains(actor))
            {
                return completed = Finish(new());
            }

            if (context.World.NetworkDecisions is { } network && context.World.Globals.HumanPlayers.Contains(target))
            {
                if (!network.Invite(target))
                { return completed = new(CommandStatus.Failed, Code: "civilization_not_available"); }
                context.Effect("diplomacy.contact.established", new([new("civilization", new CommandValue.Integer(target))]));
                return completed = Finish(new());
            }
            DiplomaticRelations.Set(context.World, actor, target, new() { Contact = true });
            context.Effect("diplomacy.contact.established", new([new("civilization", new CommandValue.Integer(target))]));
            audience = new(audiences.Begin(actor, target, true, new(-1, -1), call + "/audience"), recipient, intelligence);
            return ResumeAudience(context, new());
        }
        catch { faulted = true; permission?.Dispose(); audience?.Dispose(); context.Publish(); throw; }
        finally { advancing = false; }
    }

    private bool Available(OperationContext context) => actor is > 0 and < EntityLimits.Civilizations
        && target is > 0 and < EntityLimits.Civilizations && actor != target
        && context.World.Globals.CivsAlive.Contains(actor) && context.World.Globals.CivsAlive.Contains(target);

    private OperationStep Finish(OperationStep step) => permissionFailed && step.Status != CommandStatus.Failed
        ? new(CommandStatus.Failed, Code: "foreign_contact_presentation_failed") : step;

    private OperationStep ResumeAudience(OperationContext context, OperationInput input)
    {
        var step = audience!.Resume(context, input);
        if (!step.Status.Terminal())
        {
            return step;
        }

        audience.Dispose();
        audience = null;
        return completed = Finish(step);
    }

    public void Dispose() { disposed = true; permission?.Dispose(); audience?.Dispose(); }
}
