using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2OWN04 extends the original metadata without changing older value encodings.
public static partial class NativeScenarioOwnerStateCodec
{
    private static void WritePlayers(ByteWriter output, SinglePlayerOwnerState owner)
    {
        output.U64(owner.FrontendSubmissionCursor);
        Count(output, owner.Automations.Count);
        foreach (var player in owner.Automations)
        {
            Write(output, player.Identity);
            output.U64(player.SubmissionCursor);
            Write(output, player.Updates);
            Write(output, player.DeliveredEffects);
            output.I32(player.Production.Dropped);
            Count(output, player.Production.Events.Count);
            foreach (var notification in player.Production.Events)
            {
                Write(output, notification.Cause);
                output.U64(notification.Revision);
                Write(output, notification.City);
                output.I32(notification.Item);
            }
            Budget(output);
        }
        Flag(output, owner.Dialog is not null);
        if (owner.Dialog is { } dialog)
        {
            Write(output, dialog.Actor);
            Write(output, dialog.Request);
            Write(output, dialog.Descriptor);
            Write(output, dialog.Update);
            Write(output, dialog.Input);
            Flag(output, dialog.Started);
            output.U64(dialog.Clock);
        }
        Budget(output);
    }
    private static SinglePlayerOwnerState ReadPlayers(ref ByteReader input, SinglePlayerOwnerState owner, bool allowEmpty = false)
    {
        ulong cursor = input.U64();
        int count = Count(ref input);
        Require(count >= (allowEmpty ? 0 : 1) && count <= 128, "invalid automation count");
        var players = new PlayerAutomationState[count];
        for (int i = 0; i < count; ++i)
        {
            var identity = Required(ReadClientIdentity(ref input));
            ulong submission = input.U64();
            var updates = Required(ReadOwnedListCommandUpdate(ref input));
            var effects = Required(ReadOwnedListKeyValuePairCommandIdInt32(ref input));
            int dropped = input.I32(), notifications = Count(ref input);
            Require(notifications is >= 0 and <= 32, "invalid production delivery count");
            var production = new CityProductionEvent[notifications];
            for (int j = 0; j < notifications; ++j)
            {
                production[j] = new(ReadCommandCorrelation(ref input), input.U64(), ReadCityTarget(ref input), input.I32());
            }
            players[i] = new(identity, submission, updates, effects, new(new(production), dropped));
        }
        var dialog = Flag(ref input) ? new PendingPlayerDialog(Required(ReadCommandActor(ref input)),
            Required(ReadCommandRequest(ref input)), Required(ReadCommandDescriptor(ref input)),
            Required(ReadCommandUpdate(ref input)), ReadOperationInput(ref input), Flag(ref input), input.U64()) : null;
        return owner with { FrontendSubmissionCursor = cursor, Automations = new(players), Dialog = dialog };
    }

    private static void ValidatePlayers(OwnerValidation saved, Dictionary<CommandId, CommandUpdate> commands,
        Action<CommandUpdate> validateUpdate)
    {
        var owner = saved.Owner;
        var front = owner.Frontend;
        Require(owner.Automations.Count <= 128, "too many automation bindings");
        if (owner.Automations.Count == 0)
        {
            Require(owner.Dialog is null, "player dialog without bindings");
            if (!saved.ExactFrontendCursor)
            { Require(owner.FrontendSubmissionCursor == 0, "player extension without bindings"); return; }
        }
        var cursors = new HashSet<ulong>();
        void Cursor(ControllerId controller, ulong value)
        {
            Require(value < owner.Counters.Command && (value == 0 || cursors.Add(value)), "invalid submission cursor");
            foreach (var command in owner.PlayerCommands)
            {
                Require(command.Actor.Controller != controller || command.Update.Correlation.Command.Value <= value,
                    "submission cursor predates owned command");
                Require(command.Update.Correlation.Command.Value != value || command.Actor.Controller == controller,
                    "submission cursor belongs to another controller");
            }
            Require(saved.Authorizations.All(a => a.Identity.Controller != controller), "overlapping player/scenario authority");
            Require(!commands.ContainsKey(new(value))
                || owner.PlayerCommands.Any(c => c.Update.Correlation.Command.Value == value && c.Actor.Controller == controller)
                || saved.RoundCommand is { } round && round.Update.Correlation.Command.Value == value && round.Actor.Controller == controller
                || owner.Destruction is { } destruction && destruction.Update.Correlation.Command.Value == value && destruction.Actor.Controller == controller
                || owner.UnitCreation is { } creation && creation.Update.Correlation.Command.Value == value && creation.Actor.Controller == controller
                || owner.Technology is { } technology && technology.Update.Correlation.Command.Value == value && technology.Actor.Controller == controller
                || owner.ArrivalMove is { } arrival && arrival.Update.Correlation.Command.Value == value && arrival.Actor.Controller == controller
                || owner.Council is { } council && council.Update.Correlation.Command.Value == value && council.Actor.Controller == controller
                || owner.Foreign is { } foreign && foreign.Update.Correlation.Command.Value == value && foreign.Actor.Controller == controller
                || owner.RateEdit is { } rates && rates.Update.Correlation.Command.Value == value && rates.Actor.Controller == controller
                || owner.GovernmentSelection is { } government && government.Update.Correlation.Command.Value == value && government.Actor.Controller == controller
                || owner.ResearchCompletion is { } completion && completion.Update.Correlation.Command.Value == value && completion.Actor.Controller == controller
                || owner.ResearchChoice is { } research && research.Update.Correlation.Command.Value == value && research.Actor.Controller == controller
                || owner.Dialog is { } dialog && dialog.Update.Correlation.Command.Value == value && dialog.Actor.Controller == controller,
                "submission cursor references another command owner");
        }
        Cursor(front.Controller, owner.FrontendSubmissionCursor);
        ulong previous = 0;
        foreach (var player in owner.Automations)
        {
            var identity = player.Identity;
            Require(identity.Runtime == front.Runtime && identity.Session == front.Session
                && identity.Participant == front.Participant && identity.Observer == front.Observer
                && identity.Kind == ControllerKind.Automation && identity.Access == AccessClass.Player
                && identity.Controller.Value > previous && identity.Controller.Value < owner.Counters.Controller
                && identity.Controller != front.Controller, "invalid automation identity/order");
            previous = identity.Controller.Value;
            Cursor(identity.Controller, player.SubmissionCursor);
            foreach (var update in player.Updates)
            {
                validateUpdate(update);
                Require(commands.ContainsKey(update.Correlation.Command), "automation delivery references missing command");
            }
            Unique(player.DeliveredEffects.Select(p => p.Key));
            foreach (var effect in player.DeliveredEffects)
            {
                Require(commands.TryGetValue(effect.Key, out var command) && effect.Value >= 0 && effect.Value <= command.Committed.Count,
                    "invalid automation effect cursor");
            }
            Require(player.Production.Events.Count <= 32 && player.Production.Dropped >= 0, "invalid production queue");
            foreach (var notification in player.Production.Events)
            {
                Require(notification.Cause.Runtime == front.Runtime && notification.Cause.Session == front.Session
                    && notification.Cause.Command.Value > 0 && notification.Cause.Command.Value < owner.Counters.Command
                    && notification.Revision <= owner.Counters.Revision && notification.City.Token.Occupied
                    && notification.City.Slot.Value >= 0 && notification.City.Slot.Value < EntityLimits.Cities,
                    "invalid production notification");
            }
        }
        if (saved.RoundCommand is { } round)
        { Require(round.Update.Correlation.Command.Value <= owner.FrontendSubmissionCursor, "cursor predates round command"); }
        if (owner.Dialog is { } dialog)
        {
            Require(owner.Automations.Single(a => a.Identity.Controller == dialog.Actor.Controller).SubmissionCursor
                >= dialog.Update.Correlation.Command.Value, "cursor predates dialog command");
        }
    }

    private static void ValidatePlayerDialog(OwnerValidation saved, PendingPlayerDialog pending)
        => ValidatePlayerDialog(saved.Owner, saved.RoundCommand is null && saved.Input is not null, saved.Authorizations, pending);

    private static void ValidatePlayerDialog(SinglePlayerOwnerState owner, bool supportedBoundary,
        OwnedList<ScenarioAuthorization> authorizations, PendingPlayerDialog pending)
    {
        var front = owner.Frontend;
        Require(supportedBoundary
            && pending.Actor.Participant == front.Participant && pending.Actor.Civilization == front.Observer
            && owner.Automations.Any(a => a.Identity.Controller == pending.Actor.Controller)
            && pending.Actor.Access == AccessClass.Player && pending.Actor.Source is null,
            "invalid pending player dialog authority/boundary");
        Require(pending.Descriptor == SessionRuntime.PlayerDialogDescriptor && pending.Request.Name == PlayerDialog.CommandName
            && CommandDescriptor.ValidateValues(pending.Descriptor.Arguments, pending.Request.Arguments) is null
            && pending.Update.Code.Length == 0 && pending.Update.Result.Count == 0 && pending.Update.Committed.Count == 0,
            "invalid player dialog command");
        var dialog = PlayerDialog.Parse(((CommandValue.Text)CommandDescriptor.Value(pending.Request.Arguments, "spec")).Value);
        if (pending.Input is null)
        {
            var interaction = pending.Update.Interaction;
            Require(pending.Started && pending.Update.Status == CommandStatus.AwaitingInteraction && interaction is not null,
                "missing player dialog interaction");
            ulong? deadline = interaction!.Spec.Deadline;
            Require((deadline is null) == (dialog.TimeoutMs is null)
                && (deadline is null || deadline <= pending.Clock || deadline - pending.Clock <= (ulong)dialog.TimeoutMs!.Value)
                && interaction.Spec == AuthoredDialogOperation.Specification(dialog, front.Participant, deadline),
                "altered player dialog interaction");
            return;
        }
        Require(pending.Update.Status == CommandStatus.Pending && pending.Update.Interaction is null, "invalid queued player dialog");
        var input = pending.Input;
        if (!pending.Started)
        {
            if (input == new OperationInput(OperationInputKind.Begin))
            { return; }
            Require(input.Kind == OperationInputKind.Cancel, "invalid unstarted player dialog");
        }
        Require(input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel or OperationInputKind.Timeout,
            "invalid player dialog input kind");
        if (input.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && authorizations.All(a => a.Identity.Controller != controller)
                && (input.Kind == OperationInputKind.Cancel || owner.Automations.All(a => a.Identity.Controller != controller))
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access)
                && Enum.IsDefined(source.Access),
                "invalid player dialog reply authority");
        }
        if (input.Kind == OperationInputKind.Cancel)
        { Require(input.Choice is null && input.Text is null, "cancel carries dialog input"); return; }
        if (input.Kind == OperationInputKind.Timeout)
        {
            int? choice = dialog.Default is { } id ? Array.FindIndex(dialog.Options, o => o.Id == id) : null;
            string? text = dialog.Text is { } field && field.Submit == dialog.Default ? field.Initial : null;
            Require(dialog.TimeoutMs is not null && input.Source is null && input.Choice == choice && input.Text == text,
                "altered player dialog timeout/default");
            return;
        }
        Require(input.Source is not null && input.Choice is { } selected && selected >= 0 && selected < dialog.Options.Length,
            "invalid player dialog accepted choice");
        if (dialog.Text is { } textInput && textInput.Submit == dialog.Options[input.Choice!.Value].Id)
        { Require(input.Text is not null && input.Text.EnumerateRunes().Count() <= textInput.MaximumLength, "invalid player dialog text"); }
        else
        { Require(input.Text is null, "unexpected player dialog text"); }
    }
}
