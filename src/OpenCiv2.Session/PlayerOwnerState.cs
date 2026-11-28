using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

internal sealed record PlayerAutomationState(ClientIdentity Identity, ulong SubmissionCursor,
    OwnedList<CommandUpdate> Updates, OwnedList<KeyValuePair<CommandId, int>> DeliveredEffects,
    CityProductionEvents Production);
internal sealed record PendingPlayerDialog(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, bool Started, ulong Clock);

public sealed partial class SessionRuntime
{
    private bool CanCaptureAutomations(ClientIdentity frontend, OwnedList<ClientIdentity> automations) =>
        automations.Count <= 128 && automations.Select(a => a.Controller).Distinct().Count() == automations.Count
        && automations.All(a => a.Runtime == frontend.Runtime && a.Session == frontend.Session
            && a.Participant == frontend.Participant && a.Observer == frontend.Observer
            && a.Kind == ControllerKind.Automation && a.Access == AccessClass.Player
            && state.Leases.TryGetValue(a.Controller.Value, out var lease) && lease.Active && lease.Identity == a);

    private CommandRecord? PendingPlayerDialogRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == PlayerDialog.CommandName
            && pending[0].Continuation is null or AuthoredDialogOperation ? pending[0] : null;
    }
    private bool CanCapturePlayerDialog(CommandRecord dialog)
    {
        var ready = state.Ready.Where(w => w.Command == dialog.Update.Correlation.Command).ToArray();
        return dialogClock is not null && state.Ready.All(w => w.Command == dialog.Update.Correlation.Command)
            && (dialog.Update.Status == CommandStatus.AwaitingInteraction && dialog.Update.Interaction is not null
                    && dialog.Continuation is AuthoredDialogOperation && ready.Length == 0
                || dialog.Update.Status == CommandStatus.Pending && dialog.Update.Interaction is null && ready.Length == 1
                    && (dialog.Continuation is null && ready[0].Input.Kind is OperationInputKind.Begin or OperationInputKind.Cancel
                        || dialog.Continuation is AuthoredDialogOperation && ready[0].Input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel or OperationInputKind.Timeout));
    }
    private PendingPlayerDialog? CapturePlayerDialog() => PendingPlayerDialogRecord() is { } record
        ? new(record.Actor, record.Request, record.Definition.Descriptor, Snapshot(record),
            state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input,
            record.Continuation is not null, dialogClock!.Milliseconds) : null;

    private CommandRecord RestorePlayerDialog(PendingPlayerDialog saved, IPlatformClock clock)
    {
        if (!state.Definitions.TryGetValue(saved.Request.Name, out var definition) || definition.Descriptor != saved.Descriptor
            || state.Commands.ContainsKey(saved.Update.Correlation.Command.Value))
        { throw new InvalidDataException("Player dialog descriptor changed"); }
        var dialog = PlayerDialog.Parse(((CommandValue.Text)CommandDescriptor.Value(saved.Request.Arguments, "spec")).Value);
        return new(saved.Actor, saved.Request, definition, RestoredPlayerDialogUpdate(saved, clock))
        { Continuation = saved.Started ? new AuthoredDialogOperation(dialog, clock, null) : null };
    }

    private static CommandUpdate RestoredPlayerDialogUpdate(PendingPlayerDialog saved, IPlatformClock clock)
    {
        var update = saved.Update;
        if (update.Interaction is { Spec.Deadline: { } deadline } interaction)
        {
            ulong remaining = deadline > saved.Clock ? deadline - saved.Clock : 0;
            update = update with { Interaction = interaction with { Spec = interaction.Spec with { Deadline = checked(clock.Milliseconds + remaining) } } };
        }
        return update;
    }
}
