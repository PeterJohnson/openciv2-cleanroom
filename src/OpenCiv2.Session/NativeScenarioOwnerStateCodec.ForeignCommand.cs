using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    private static void WriteForeignExtension(ByteWriter output, SinglePlayerOwnerState owner)
    {
        WriteHolds(output, owner.RateHolds);
        WriteForeignCommand(output, owner.Foreign!);
    }
    private static SinglePlayerOwnerState ReadForeignExtension(ref ByteReader input, SinglePlayerOwnerState owner)
        => owner with { RateHolds = ReadHolds(ref input), Foreign = ReadForeignCommand(ref input) };

    private static void WriteForeignCommand(ByteWriter output, PendingForeignCommand command)
    {
        Write(output, command.Actor);
        Write(output, command.Request);
        Write(output, command.Descriptor);
        Write(output, command.Update);
        Write(output, command.Input);
        Flag(output, command.Foreign is not null);
        if (command.Foreign is { } foreign)
        { Block(output, EncodeForeignMinister(foreign), MaximumForeignMinisterBytes); }
    }
    private static PendingForeignCommand ReadForeignCommand(ref ByteReader input) => new(
        Required(ReadCommandActor(ref input)), Required(ReadCommandRequest(ref input)), Required(ReadCommandDescriptor(ref input)),
        Required(ReadCommandUpdate(ref input)), ReadOperationInput(ref input),
        Flag(ref input) ? DecodeForeignMinister(Block(ref input, MaximumForeignMinisterBytes)) : null);

    private static InteractionSpec? ForeignPrompt(ForeignMinisterOperationState foreign) => foreign.Meeting is not { } meeting
        ? foreign.Prompt : meeting.Prepared ?? meeting.Denied ?? meeting.Audience?.Prepared;

    internal static void ValidateForeignCommand(PendingForeignCommand command)
    {
        Require(command.Descriptor == LocalGameplaySession.ForeignDescriptor && command.Request.Name == LocalGameplaySession.Foreign
            && command.Request.Arguments.Count == 0 && command.Update.Code.Length == 0 && command.Update.Result.Count == 0,
            "invalid foreign report command");
        var input = command.Input;
        var update = command.Update;
        if (command.Foreign is not { } foreign)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null && update.Committed.Count == 0
                && (input == new OperationInput() || input is { Kind: OperationInputKind.Cancel, Choice: null, Text: null }), "invalid queued foreign report");
            return;
        }
        ForeignMinisterOperation.ValidateState(foreign);
        Require(foreign.Foreign is not null && foreign.Foreign.Actor == command.Actor.Civilization.Value
            && foreign.Chooser!.Recipient == command.Actor.Participant, "foreign report identity differs from command");
        if (foreign.Meeting is { } meeting)
        {
            Require(meeting.Call == FormattableString.Invariant($"foreign/{update.Correlation.Session.Value}/{update.Correlation.Command.Value}/{foreign.Preparation}"),
                "foreign meeting call differs from command");
        }
        var prepared = ForeignPrompt(foreign);
        if (input is null)
        {
            Require(prepared is not null && update.Status == CommandStatus.AwaitingInteraction
                && update.Interaction is { } interaction && interaction.Spec == prepared, "foreign prompt differs from retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && input.Text is null, "invalid pending foreign reply");
        Require(prepared is null
            ? input == new OperationInput(OperationInputKind.Proceed) || input is { Kind: OperationInputKind.Cancel, Choice: null }
            : input.Kind == OperationInputKind.Choice && input.Source is not null && input.Choice is { } choice && prepared.Choices.Contains(choice)
                || input.Kind == OperationInputKind.Cancel && input.Choice is null && prepared.Cancellable
                || input.Kind == OperationInputKind.Timeout && input.Source is null && input.Choice is null && prepared.Deadline is not null,
            "invalid accepted foreign reply");
    }
    private static void ValidateForeignOwner(SinglePlayerOwnerState owner, PendingForeignCommand command,
        OwnedList<ScenarioAuthorization> authorizations)
    {
        ValidateForeignCommand(command);
        var front = owner.Frontend;
        Require(command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && (command.Actor.Controller == front.Controller || owner.Automations.Any(a => a.Identity.Controller == command.Actor.Controller)),
            "foreign report command owner mismatch");
        ulong cursor = command.Actor.Controller == front.Controller ? owner.FrontendSubmissionCursor
            : owner.Automations.Single(a => a.Identity.Controller == command.Actor.Controller).SubmissionCursor;
        Require(cursor >= command.Update.Correlation.Command.Value, "cursor predates foreign command");
        if (command.Foreign is { } foreign && ForeignPrompt(foreign) is { } prepared)
        {
            var meeting = foreign.Meeting;
            int observer = meeting?.Permission is { } permission ? ContactCheckpointInteraction.Describe(permission)!.Observer
                : meeting?.Audience is { } audience ? ContactCheckpointInteraction.Describe(audience.Audience)!.Observer
                : command.Actor.Civilization.Value;
            Require(prepared.Recipient == front.Participant && observer == front.Observer.Value, "foreign report private route mismatch");
        }
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && authorizations.All(a => a.Identity.Controller != controller) && Enum.IsDefined(source.Access)
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access),
                "foreign report reply authority mismatch");
        }
    }
}
