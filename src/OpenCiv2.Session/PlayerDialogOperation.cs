using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    private IPlatformClock? dialogClock;
    internal static readonly CommandDescriptor PlayerDialogDescriptor = new(1, PlayerDialog.CommandName, "Present a private authored dialog to this player.", AccessClass.Player,
            new([new("spec", ValueKind.Text)]), new([new("outcome", ValueKind.Text), new("default_used", ValueKind.Boolean),
                new("choice", ValueKind.Text, false), new("text", ValueKind.Text, false)]));

    /// <summary>Opt-in local player dialogs. The host owns the clock and seat admission;
    /// no scenario/network authority is implied. Register before beginning the session.</summary>
    public void RegisterPlayerDialogs(IPlatformClock? clock = null, Func<CommandActor, string?>? admit = null)
    {
        var registeredClock = clock ?? new SystemPlatformClock();
        string? Allowed(CommandActor actor) => actor.Source is not null || actor.Controller is not { } controller
            || !state.Leases.TryGetValue(controller.Value, out var lease) || lease.Identity.Kind != ControllerKind.Automation
            ? "dialog_controller_not_permitted" : admit?.Invoke(actor);
        RegisterCommand(new(PlayerDialogDescriptor,
            (actor, request, world) =>
            {
                if (Allowed(actor) is { } error)
                {
                    return new(error);
                }

                try
                { _ = PlayerDialog.Parse(((CommandValue.Text)CommandDescriptor.Value(request.Arguments, "spec")).Value); }
                catch (ArgumentException invalid) { return new(invalid.Message); }
                return new();
            }, request => new AuthoredDialogOperation(PlayerDialog.Parse(((CommandValue.Text)CommandDescriptor.Value(request.Arguments, "spec")).Value),
                dialogClock ?? registeredClock, Allowed)));
        dialogClock = registeredClock;
    }

    private void CancelAuthoredDialogs(ControllerId controller)
    {
        foreach (var record in state.Commands.Values.Where(r => r.PlayerActor?.Controller == controller
            && r.Request.Name == PlayerDialog.CommandName && !r.Update.Status.Terminal()))
        {
            if (record.Update.Interaction is not null)
            {
                QueueInput(state, record, new(OperationInputKind.Cancel));
            }
            else if (record.Continuation is null)
            {
                Finish(state, record, CommandStatus.Cancelled, OwnedList<NamedValue>.Empty, "dialog_controller_revoked");
            }
            // An already accepted choice/timeout remains queued and settles exactly once.
        }
    }
}

internal sealed class AuthoredDialogOperation(PlayerDialog dialog, IPlatformClock clock, Func<CommandActor, string?>? admit, ParticipantId? recipient = null) : IContinuation
{
    internal static InteractionSpec Specification(PlayerDialog dialog, ParticipantId recipient, ulong? deadline, bool scenario = false)
    {
        int Index(string id) => Array.FindIndex(dialog.Options, o => o.Id == id);
        var spec = new InteractionSpec(dialog.Prompt, recipient, null, new(Enumerable.Range(0, dialog.Options.Length)), deadline,
            dialog.Default is { } selected ? Index(selected) : null)
        {
            Options = new(dialog.Options.Select((option, index) => new InteractionOption(index, option.Label, option.Detail))),
            TextInput = dialog.Text is { } text ? new(text.Label, text.Initial, text.MaximumLength, Index(text.Submit)) : null
        };
        return scenario ? ScenarioDisplay.Attach(spec, dialog) : spec;
    }

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (input.Kind == OperationInputKind.Begin)
        {
            if (admit is not null && admit(context.Actor) is { } error)
            {
                return new(CommandStatus.Failed, Code: error);
            }

            return new(CommandStatus.AwaitingInteraction, Interaction: Specification(dialog, recipient ?? context.Actor.Participant,
                dialog.TimeoutMs is { } duration ? checked(clock.Milliseconds + (ulong)duration) : null, scenario: recipient is not null));
        }
        bool timeout = input.Kind == OperationInputKind.Timeout;
        string outcome = timeout ? "TimedOut" : input.Kind == OperationInputKind.Cancel ? "Cancelled" : "Accepted";
        var result = new List<NamedValue> { new("outcome", new CommandValue.Text(outcome)),
            new("default_used", new CommandValue.Boolean(timeout && input.Choice is not null)) };
        if (input.Choice is { } choice)
        {
            result.Add(new("choice", new CommandValue.Text(dialog.Options[choice].Id)));
        }

        if (input.Text is { } value)
        {
            result.Add(new("text", new CommandValue.Text(value)));
        }

        return new(Result: new(result));
    }
}
