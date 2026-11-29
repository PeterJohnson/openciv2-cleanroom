using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2OWN11 / OC2ONE08 retain one trusted unit-creation command and shared rate holds.
public static partial class NativeScenarioOwnerStateCodec
{
    private static void WriteUnitCreationExtension(ByteWriter output, SinglePlayerOwnerState owner)
    {
        WriteHolds(output, owner.RateHolds);
        var command = owner.UnitCreation!;
        Write(output, command.Actor);
        Write(output, command.Request);
        Write(output, command.Descriptor);
        Write(output, command.Update);
        Write(output, command.Input);
        Flag(output, command.UnitCreation is not null);
        if (command.UnitCreation is { } creation)
        {
            // The request owns the accepted edit. A retained operation can only be in Creation;
            // terminal operations are stored as terminal command receipts in the frozen layout.
            Write(output, creation.Edit.Call);
            Block(output, NativeContactStateCodec.Encode(creation.Edit.Creation!), NativeContactStateCodec.MaximumBytes);
            Write(output, creation.Prepared);
        }
        Budget(output);
    }
    private static SinglePlayerOwnerState ReadUnitCreationExtension(ref ByteReader input, SinglePlayerOwnerState owner)
    {
        var holds = ReadHolds(ref input);
        var actor = Required(ReadCommandActor(ref input));
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var accepted = ReadOperationInput(ref input);
        ValidateUnitCreationRequest(request, descriptor);
        UnitCreationEditorOperationState? creation = null;
        if (Flag(ref input))
        {
            string call = Required(ReadString(ref input));
            var child = NativeContactStateCodec.DecodeUnitCreation(Block(ref input, NativeContactStateCodec.MaximumBytes));
            creation = new(new(LocalGameplaySession.UnitCreationRequest(request), call, UnitCreationEditPhase.Creation, null, child),
                Required(ReadInteractionSpec(ref input)));
        }
        return owner with { RateHolds = holds, UnitCreation = new(actor, request, descriptor, update, accepted, creation) };
    }
    private static void ValidateUnitCreationRequest(CommandRequest request, CommandDescriptor descriptor)
    {
        Require(descriptor == SessionRuntime.EditorUnitCreationDescriptor && request.Name == SessionRuntime.EditorUnitCreation
            && CommandDescriptor.ValidateValues(descriptor.Arguments, request.Arguments) is null, "invalid unit editor request");
        var edit = LocalGameplaySession.UnitCreationRequest(request);
        Require(edit.Owner.Value < EntityLimits.Civilizations && edit.Type is >= 0 and < RuleLimits.UnitTypes, "invalid unit editor operands");
    }
    internal static void ValidateUnitCreationCommand(PendingUnitCreationCommand command)
    {
        ValidateUnitCreationRequest(command.Request, command.Descriptor);
        var input = command.Input;
        var update = command.Update;
        Require(update.Code.Length == 0 && update.Result.Count == 0, "invalid pending unit editor result");
        if (command.UnitCreation is not { } creation)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null && update.Committed.Count == 0
                && (input == new OperationInput() || input is { Kind: OperationInputKind.Cancel, Choice: null, Text: null }), "invalid queued unit editor");
            return;
        }
        UnitCreationEditorOperation.ValidateState(creation);
        Require(creation.Edit.Edit == LocalGameplaySession.UnitCreationRequest(command.Request)
            && creation.Edit.Call == LocalGameplaySession.UnitCreationCall(update.Correlation)
            && creation.Edit.Phase == UnitCreationEditPhase.Creation && creation.Prepared is not null,
            "unit editor continuation differs from request");
        var prepared = creation.Prepared!;
        if (input is null)
        {
            Require(update.Status == CommandStatus.AwaitingInteraction && update.Interaction is { } interaction && interaction.Spec == prepared,
                "unit editor prompt differs from retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && input.Text is null
            && (input.Kind == OperationInputKind.Choice && input.Source is not null && input.Choice is { } choice && prepared.Choices.Contains(choice)
                || input.Kind == OperationInputKind.Cancel && input.Choice is null && prepared.Cancellable), "invalid accepted unit editor reply");
    }
    private static void ValidateUnitCreationOwner(OwnerValidation saved, PendingUnitCreationCommand command)
    {
        ValidateUnitCreationCommand(command);
        var owner = saved.Owner;
        var front = owner.Frontend;
        Require(saved.Input is not null && saved.RoundCommand is null && owner.Dialog is null && owner.Technology is null
            && owner.ResearchChoice is null && owner.ResearchCompletion is null && owner.GovernmentSelection is null && owner.RateEdit is null
            && command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Controller == front.Controller && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && owner.FrontendSubmissionCursor >= command.Update.Correlation.Command.Value, "invalid unit editor owner/boundary");
        if (command.UnitCreation?.Prepared is { } prepared)
        {
            var decision = ContactCheckpointInteraction.Describe(command.UnitCreation.Edit.Creation!)!;
            Require(decision.Observer == front.Observer.Value && prepared.Recipient == front.Participant, "foreign unit editor decision");
        }
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && saved.Authorizations.All(a => a.Identity.Controller != controller) && Enum.IsDefined(source.Access)
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access), "foreign unit editor reply authority");
        }
    }
}
