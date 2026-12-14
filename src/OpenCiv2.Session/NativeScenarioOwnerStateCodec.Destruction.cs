using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2OWN12 / OC2ONE09 retain one trusted destruction command and shared rate holds.
public static partial class NativeScenarioOwnerStateCodec
{
    private static void WriteDestructionExtension(ByteWriter output, SinglePlayerOwnerState owner)
    {
        WriteHolds(output, owner.RateHolds);
        var command = owner.Destruction!;
        Write(output, command.Actor);
        Write(output, command.Request);
        Write(output, command.Descriptor);
        Write(output, command.Update);
        Write(output, command.Input);
        Flag(output, command.Destruction is not null);
        if (command.Destruction is { } destruction)
        {
            Block(output, NativeContactStateCodec.Encode(destruction.Edit), NativeContactStateCodec.MaximumBytes);
            Write(output, destruction.Prepared);
        }
        Budget(output);
    }
    private static SinglePlayerOwnerState ReadDestructionExtension(ref ByteReader input, SinglePlayerOwnerState owner)
    {
        var holds = ReadHolds(ref input);
        var actor = Required(ReadCommandActor(ref input));
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var accepted = ReadOperationInput(ref input);
        ValidateDestructionRequest(request, descriptor);
        WorldDestructionEditorOperationState? destruction = null;
        if (Flag(ref input))
        {
            var edit = NativeContactStateCodec.DecodeDestruction(Block(ref input, NativeContactStateCodec.MaximumBytes));
            destruction = new(edit, ReadInteractionSpec(ref input));
        }
        return owner with { RateHolds = holds, Destruction = new(actor, request, descriptor, update, accepted, destruction) };
    }
    private static void ValidateDestructionRequest(CommandRequest request, CommandDescriptor descriptor)
    {
        bool refocus = descriptor == SessionRuntime.EditorMenuDestructionDescriptor;
        Require((refocus || descriptor == SessionRuntime.EditorDestructionDescriptor) && request.Name == SessionRuntime.EditorDestruction
            && CommandDescriptor.ValidateValues(descriptor.Arguments, request.Arguments) is null, "invalid destruction editor request");
        var edit = LocalGameplaySession.DestructionRequest(request);
        var owner = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "owner")).Value;
        Require(edit.Civilization is { } civilization
            ? !refocus && civilization.Value is > 0 and < EntityLimits.Civilizations && edit.Cursor == default
            : owner.Value == 0, "invalid destruction editor operands");
    }
    internal static void ValidateDestructionCommand(PendingDestructionCommand command)
    {
        ValidateDestructionRequest(command.Request, command.Descriptor);
        var input = command.Input;
        var update = command.Update;
        Require(update.Code.Length == 0 && update.Result.Count == 0, "invalid pending destruction editor result");
        if (command.Destruction is not { } destruction)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null && update.Committed.Count == 0
                && (input == new OperationInput() || input is { Kind: OperationInputKind.Cancel, Choice: null, Text: null }), "invalid queued destruction editor");
            return;
        }
        WorldDestructionEditorOperation.ValidateState(destruction);
        var request = LocalGameplaySession.DestructionRequest(command.Request);
        Require(destruction.Edit.Civilization == request.Civilization && destruction.Edit.Cursor == request.Cursor
            && destruction.Edit.Call == LocalGameplaySession.DestructionCall(update.Correlation)
            && destruction.Edit.CandidateBudget == 64
            && destruction.Edit.Phase is not (WorldDestructionPhase.Initial or WorldDestructionPhase.Completed),
            "destruction editor continuation differs from request");
        if (destruction.Prepared is not { } prepared)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null
                && input == new OperationInput(OperationInputKind.Proceed),
                "invalid destruction editor search continuation");
            return;
        }
        if (input is null)
        {
            Require(update.Status == CommandStatus.AwaitingInteraction && update.Interaction is { } interaction && interaction.Spec == prepared,
                "destruction editor prompt differs from retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && input.Text is null
            && (input.Kind == OperationInputKind.Choice && input.Source is not null && input.Choice is { } choice && prepared.Choices.Contains(choice)
                || input.Kind == OperationInputKind.Cancel && input.Choice is null && prepared.Cancellable), "invalid accepted destruction editor reply");
    }
    private static void ValidateDestructionOwner(OwnerValidation saved, PendingDestructionCommand command)
    {
        ValidateDestructionCommand(command);
        var owner = saved.Owner;
        var front = owner.Frontend;
        Require(saved.Input is not null && saved.RoundCommand is null && owner.Dialog is null && owner.Technology is null
            && owner.UnitCreation is null && owner.ResearchChoice is null && owner.ResearchCompletion is null && owner.GovernmentSelection is null && owner.RateEdit is null
            && command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Controller == front.Controller && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && owner.FrontendSubmissionCursor >= command.Update.Correlation.Command.Value, "invalid destruction editor owner/boundary");
        if (command.Destruction?.Prepared is { } prepared)
        {
            var decision = ContactCheckpointInteraction.Describe(command.Destruction.Edit.Child!)!;
            Require(decision.Observer == front.Observer.Value && prepared.Recipient == front.Participant, "foreign destruction editor decision");
        }
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && saved.Authorizations.All(a => a.Identity.Controller != controller) && Enum.IsDefined(source.Access)
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access), "foreign destruction editor reply authority");
        }
    }
}
