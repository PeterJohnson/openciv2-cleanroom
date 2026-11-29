using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2OWN06 / OC2ONE03 append one trusted editor continuation to frozen owner layouts.
public static partial class NativeScenarioOwnerStateCodec
{
    private static void WriteTechnologyCommand(ByteWriter output, PendingTechnologyCommand value)
    {
        Write(output, value.Actor);
        Write(output, value.Request);
        Write(output, value.Descriptor);
        Write(output, value.Update);
        Write(output, value.Input);
        Flag(output, value.Technology is not null);
        if (value.Technology is { } technology)
        {
            var edit = technology.Edit;
            output.I32(edit.Civilization);
            output.I32(edit.Advance);
            Flag(output, edit.All);
            Write(output, edit.Call);
            output.U8((byte)edit.Phase);
            output.I32(edit.NextAdvance);
            WriteGrant(output, edit.Grant, 0);
            Write(output, edit.PresentationFailures);
            Write(output, technology.Prepared);
        }
        Budget(output);
    }
    private static PendingTechnologyCommand ReadTechnologyCommand(ref ByteReader input)
    {
        var actor = Required(ReadCommandActor(ref input));
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var accepted = ReadOperationInput(ref input);
        TechnologyEditorOperationState? technology = null;
        if (Flag(ref input))
        {
            var edit = new TechnologyEditState(input.I32(), input.I32(), Flag(ref input), Required(ReadString(ref input)),
                (TechnologyEditPhase)input.U8(), input.I32(), null, ReadGrant(ref input, 0), Required(ReadOwnedListString(ref input)));
            technology = new(edit, ReadInteractionSpec(ref input));
        }
        return new(actor, request, descriptor, update, accepted, technology);
    }

    internal static void ValidateTechnologyCommand(PendingTechnologyCommand command)
    {
        Require(command.Descriptor == SessionRuntime.EditorTechnologyDescriptor && command.Request.Name == SessionRuntime.EditorTechnology
            && CommandDescriptor.ValidateValues(command.Descriptor.Arguments, command.Request.Arguments) is null
            && command.Update.Code.Length == 0 && command.Update.Result.Count == 0, "invalid technology editor command");
        int civilization = ((CommandValue.Civilization)CommandDescriptor.Value(command.Request.Arguments, "civilization")).Value.Value;
        int advance = ((CommandValue.Integer)CommandDescriptor.Value(command.Request.Arguments, "advance")).Value;
        bool all = ((CommandValue.Boolean)CommandDescriptor.Value(command.Request.Arguments, "all")).Value;
        Require(civilization is > 0 and < EntityLimits.Civilizations && advance is >= 0 and < RuleLimits.Advances,
            "invalid technology editor operands");
        var input = command.Input;
        var update = command.Update;
        if (command.Technology is not { } technology)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null && update.Committed.Count == 0
                && (input == new OperationInput() || input is { Kind: OperationInputKind.Cancel, Choice: null, Text: null }),
                "invalid queued technology editor");
            return;
        }
        TechnologyEditorOperation.ValidateState(technology);
        var edit = technology.Edit;
        Require(edit.Civilization == civilization && edit.Advance == advance && edit.All == all
            && edit.Call == LocalGameplaySession.TechnologyCall(update.Correlation)
            && edit.Phase is TechnologyEditPhase.GrantOne or TechnologyEditPhase.GrantAll,
            "technology editor continuation differs from request");
        if (technology.Prepared is not { } prepared)
        {
            Require(edit.Phase == TechnologyEditPhase.GrantAll && edit.NextAdvance > 0
                && update.Status == CommandStatus.Pending && update.Interaction is null && input == new OperationInput(OperationInputKind.Proceed),
                "invalid cooperative technology editor boundary");
            return;
        }
        if (input is null)
        {
            Require(update.Status == CommandStatus.AwaitingInteraction && update.Interaction is { } interaction && interaction.Spec == prepared,
                "technology editor prompt does not match retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && input.Text is null
            && (input.Kind == OperationInputKind.Choice && input.Source is not null && input.Choice is { } choice && prepared.Choices.Contains(choice)
                || input.Kind == OperationInputKind.Cancel && input.Choice is null && prepared.Cancellable),
            "invalid technology editor accepted reply");
    }

    private static void ValidateTechnologyOwner(OwnerValidation saved, PendingTechnologyCommand command)
    {
        ValidateTechnologyCommand(command);
        var owner = saved.Owner;
        var front = owner.Frontend;
        Require(saved.Input is not null && saved.RoundCommand is null && owner.Dialog is null && owner.GovernmentSelection is null && owner.ResearchChoice is null && owner.ResearchCompletion is null
            && command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Controller == front.Controller && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && owner.FrontendSubmissionCursor >= command.Update.Correlation.Command.Value,
            "invalid technology editor owner/boundary");
        if (command.Technology?.Prepared is { } prepared)
        {
            var leaf = ScenarioGrantCheckpointInteraction.Leaf(command.Technology.Edit.Grant!);
            int observer = leaf.Government?.Civilization ?? leaf.Emissary!.Actor;
            Require(observer == front.Observer.Value && prepared.Recipient == front.Participant, "foreign technology editor decision");
        }
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && saved.Authorizations.All(a => a.Identity.Controller != controller) && Enum.IsDefined(source.Access)
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access),
                "invalid technology editor reply authority");
        }
    }
}
