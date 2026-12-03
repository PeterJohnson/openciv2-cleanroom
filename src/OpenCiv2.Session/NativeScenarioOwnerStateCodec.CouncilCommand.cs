using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    private static void WriteCouncilExtension(ByteWriter output, SinglePlayerOwnerState owner)
    {
        WriteHolds(output, owner.RateHolds);
        WriteCouncilCommand(output, owner.Council!);
    }
    private static SinglePlayerOwnerState ReadCouncilExtension(ref ByteReader input, SinglePlayerOwnerState owner)
        => owner with { RateHolds = ReadHolds(ref input), Council = ReadCouncilCommand(ref input) };

    private static void WriteCouncilCommand(ByteWriter output, PendingCouncilCommand command)
    {
        Write(output, command.Actor);
        Write(output, command.Request);
        Write(output, command.Descriptor);
        Write(output, command.Update);
        Write(output, command.Input);
        Flag(output, command.Council is not null);
        if (command.Council is { } council)
        { Block(output, EncodeCouncil(council), MaximumCouncilBytes); }
    }
    private static PendingCouncilCommand ReadCouncilCommand(ref ByteReader input) => new(
        Required(ReadCommandActor(ref input)), Required(ReadCommandRequest(ref input)), Required(ReadCommandDescriptor(ref input)),
        Required(ReadCommandUpdate(ref input)), ReadOperationInput(ref input),
        Flag(ref input) ? DecodeCouncil(Block(ref input, MaximumCouncilBytes)) : null);

    internal static void ValidateCouncilCommand(PendingCouncilCommand command)
    {
        Require(command.Descriptor == LocalGameplaySession.CouncilDescriptor && command.Request.Name == LocalGameplaySession.Council
            && command.Request.Arguments.Count == 0 && command.Update.Code.Length == 0 && command.Update.Result.Count == 0,
            "invalid council report command");
        var input = command.Input;
        var update = command.Update;
        if (command.Council is not { } council)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null && update.Committed.Count == 0
                && (input == new OperationInput() || input is { Kind: OperationInputKind.Cancel, Choice: null, Text: null }), "invalid queued council report");
            return;
        }
        CouncilOperation.ValidateState(council);
        Require(council.Actor == command.Actor.Civilization.Value && council.Recipient == command.Actor.Participant,
            "council identity differs from command");
        var prepared = council.Prompt;
        if (input is null)
        {
            Require(prepared is not null && update.Status == CommandStatus.AwaitingInteraction
                && update.Interaction is { } interaction && interaction.Spec == prepared, "council prompt differs from retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && input.Text is null, "invalid pending council reply");
        Require(input.Kind == OperationInputKind.Choice && input.Source is not null && input.Choice is { } choice && prepared.Choices.Contains(choice)
                || input.Kind == OperationInputKind.Cancel && input.Choice is null && prepared.Cancellable
                || input.Kind == OperationInputKind.Timeout && input.Source is null && input.Choice is null && prepared.Deadline is not null,
            "invalid accepted council reply");
    }
    private static void ValidateCouncilOwner(SinglePlayerOwnerState owner, PendingCouncilCommand command,
        OwnedList<ScenarioAuthorization> authorizations)
    {
        ValidateCouncilCommand(command);
        var front = owner.Frontend;
        Require(command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && (command.Actor.Controller == front.Controller || owner.Automations.Any(a => a.Identity.Controller == command.Actor.Controller)),
            "council report command owner mismatch");
        ulong cursor = command.Actor.Controller == front.Controller ? owner.FrontendSubmissionCursor
            : owner.Automations.Single(a => a.Identity.Controller == command.Actor.Controller).SubmissionCursor;
        Require(cursor >= command.Update.Correlation.Command.Value, "cursor predates council command");
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && authorizations.All(a => a.Identity.Controller != controller) && Enum.IsDefined(source.Access)
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access),
                "council report reply authority mismatch");
        }
    }
}
