using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

// OC2OWN08 / OC2ONE05 retain source-zero completion and its prepared private decision.
public static partial class NativeScenarioOwnerStateCodec
{
    private static void WriteResearchCompletionCommand(ByteWriter output, PendingResearchCompletionCommand value)
    {
        Write(output, value.Actor);
        Write(output, value.Request);
        Write(output, value.Descriptor);
        Write(output, value.Update);
        Write(output, value.Input);
        Flag(output, value.Research is not null);
        if (value.Research is { } research)
        {
            var s = research.Completion;
            output.I32(s.Civilization);
            output.I32(s.Source);
            Write(output, s.Call);
            output.U8((byte)s.Phase);
            output.I32(s.CompletedAdvance);
            Flag(output, s.Finished);
            Write(output, s.Result);
            Flag(output, s.Selection is not null);
            if (s.Selection is { } selection)
            {
                WriteResearchSelection(output, selection);
            }

            WriteGrant(output, s.Grant, 0);
            Write(output, s.Government);
            Write(output, s.PresentationFailures);
            Write(output, research.Recipient);
            Write(output, research.Prepared);
        }
        Budget(output);
    }
    private static PendingResearchCompletionCommand ReadResearchCompletionCommand(ref ByteReader input)
    {
        var actor = Required(ReadCommandActor(ref input));
        var request = Required(ReadCommandRequest(ref input));
        var descriptor = Required(ReadCommandDescriptor(ref input));
        var update = Required(ReadCommandUpdate(ref input));
        var accepted = ReadOperationInput(ref input);
        ResearchCompletionOperationState? research = null;
        if (Flag(ref input))
        {
            int civ = input.I32(), source = input.I32();
            string call = Required(ReadString(ref input));
            var phase = (ResearchCompletionPhase)input.U8();
            int completed = input.I32();
            bool finished = Flag(ref input);
            int? result = ReadNullableInt32(ref input);
            var selection = Flag(ref input) ? ReadResearchSelection(ref input) : null;
            var grant = ReadGrant(ref input, 0);
            var government = ReadResearchGovernmentState(ref input);
            var failures = Required(ReadOwnedListString(ref input));
            research = new(new(civ, source, call, phase, completed, finished, result, selection, grant, government, failures),
                ReadParticipantId(ref input), ReadInteractionSpec(ref input));
        }
        return new(actor, request, descriptor, update, accepted, research);
    }
    internal static void ValidateResearchCompletionCommand(PendingResearchCompletionCommand command)
    {
        Require(command.Descriptor == SessionRuntime.EditorResearchCompletionDescriptor && command.Request.Name == SessionRuntime.EditorResearchCompletion
            && CommandDescriptor.ValidateValues(command.Descriptor.Arguments, command.Request.Arguments) is null
            && command.Update.Code.Length == 0 && command.Update.Result.Count == 0, "invalid research editor command");
        int civilization = ((CommandValue.Civilization)CommandDescriptor.Value(command.Request.Arguments, "civilization")).Value.Value;
        Require(civilization is > 0 and < EntityLimits.Civilizations, "invalid research editor civilization");
        var input = command.Input;
        var update = command.Update;
        if (command.Research is not { } research)
        {
            Require(update.Status == CommandStatus.Pending && update.Interaction is null && update.Committed.Count == 0
                && (input == new OperationInput() || input is { Kind: OperationInputKind.Cancel, Choice: null, Text: null }),
                "invalid queued research editor");
            return;
        }
        ResearchCompletionOperation.ValidateState(research);
        Require(research.Completion.Civilization == civilization && research.Completion.Source == 0 && research.Completion.Phase != ResearchCompletionPhase.Begin
            && research.Completion.Call == LocalGameplaySession.ResearchCompletionCall(update.Correlation)
            && research.Prepared is not null, "research editor continuation differs from request");
        var prepared = research.Prepared!;
        if (input is null)
        {
            Require(update.Status == CommandStatus.AwaitingInteraction && update.Interaction is { } interaction && interaction.Spec == prepared,
                "research editor prompt differs from retained decision");
            return;
        }
        Require(update.Status == CommandStatus.Pending && update.Interaction is null && input.Text is null
            && (input.Kind == OperationInputKind.Choice && input.Source is not null && input.Choice is { } choice && prepared.Choices.Contains(choice)
                || input.Kind == OperationInputKind.Cancel && input.Choice is null && prepared.Cancellable),
            "invalid research editor accepted reply");
    }
    private static void ValidateResearchCompletionOwner(OwnerValidation saved, PendingResearchCompletionCommand command)
    {
        ValidateResearchCompletionCommand(command);
        var owner = saved.Owner;
        var front = owner.Frontend;
        Require(saved.Input is not null && saved.RoundCommand is null && owner.Dialog is null && owner.GovernmentSelection is null && owner.Technology is null && owner.ResearchChoice is null
            && command.Actor.Participant == front.Participant && command.Actor.Civilization == front.Observer
            && command.Actor.Controller == front.Controller && command.Actor.Access == AccessClass.Player && command.Actor.Source is null
            && owner.FrontendSubmissionCursor >= command.Update.Correlation.Command.Value, "invalid research editor owner/boundary");
        if (command.Research is { } research)
        { Require(research.Recipient == front.Participant && research.Prepared!.Recipient == front.Participant, "foreign research editor recipient"); }
        if (command.Update.Interaction is { } interaction)
        { Require(interaction.Recipient == front.Participant && interaction.Observer == front.Observer, "foreign research editor interaction"); }
        if (command.Input?.Source is { } source)
        {
            Require(source.Participant == front.Participant && source.Civilization == front.Observer && source.Source is null
                && source.Controller is { Value: > 0 } controller && controller.Value < owner.Counters.Controller
                && saved.Authorizations.All(a => a.Identity.Controller != controller) && Enum.IsDefined(source.Access)
                && (controller != front.Controller || source.Access == front.Access)
                && owner.Automations.All(a => a.Identity.Controller != controller || a.Identity.Access == source.Access),
                "invalid research editor reply authority");
        }
    }
}
