using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public static partial class ScenarioCommandStateCodec
{
    private const int MaximumTechnologyEffects = ResearchGrants.MaximumCheckpointDepth + 1;
    private static void ValidateTechnology(ScenarioCommandState saved, ScenarioCommandState.Command command,
        ScenarioCommandState.Binding binding, Dictionary<ControllerId, ScenarioCommandState.Binding> bindings,
        Dictionary<ParticipantId, Participant> participants, OperationInput? input)
    {
        var update = command.Update;
        int civilization = ((CommandValue.Civilization)CommandDescriptor.Value(command.Request.Arguments, "civilization")).Value.Value;
        int advance = ((CommandValue.Integer)CommandDescriptor.Value(command.Request.Arguments, "advance")).Value;
        Require(advance >= 0 && !command.DialogStarted, "invalid technology request/continuation");
        Require(update.Committed.Count <= MaximumTechnologyEffects, "technology effect budget exceeded");
        for (int i = 0; i < update.Committed.Count; ++i)
        {
            var effect = update.Committed[i];
            ValuesValid(effect.Values);
            Require(effect.Index == (ulong)i + 1, "invalid technology effect order");
            if (i == 0)
            {
                Require(civilization is >= 1 and <= 7 && effect.Name == command.Request.Name
                    && effect.Values.Equals(command.Request.Arguments), "invalid technology invocation");
            }
            else
            {
                Require(effect.Name == "government.revolution_started" && effect.Values.Count == 1
                    && effect.Values[0].Name == "civilization"
                    && effect.Values[0].Value is CommandValue.Integer { Value: >= 1 and <= 7 },
                    "invalid technology government effect");
            }
        }
        if (update.Status.Terminal())
        {
            Require(command.Technology is null && update.Interaction is null, "terminal technology retains work");
            Require(input is null || update.Status == CommandStatus.Cancelled && input == new OperationInput(),
                "terminal technology has executable input");
            if (update.Status == CommandStatus.Cancelled)
            {
                Require(update.Result.Count == 0 && update.Committed.Count == 0, "cancelled technology has effects");
            }
            if (update.Status == CommandStatus.Completed || update.Result.Count != 0)
            {
                Require(update.Result.Equals(new OwnedList<NamedValue>([
                    new("result", new CommandValue.Integer(update.Committed.Count == 0 ? 0 : 1))])),
                    "invalid technology result");
            }
            return;
        }
        Require(update.Result.Count == 0 && update.Code.Length == 0, "pending technology has terminal output");
        if (command.Technology is not { } technology)
        {
            Require(binding.Active && update.Status == CommandStatus.Pending && update.Interaction is null
                && update.Committed.Count == 0 && input == new OperationInput(), "invalid queued technology");
            return;
        }
        ResearchGrants.ValidateState(technology.Grant);
        Require(update.Committed.Count > 0 && technology.Grant.Civilization == civilization
            && technology.Grant.Advance == advance && technology.Grant.Source == 0 && !technology.Grant.SkipPedia
            && technology.Grant.Retained && technology.Grant.Phase is not (ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            && technology.Grant.Call == LocalGameplaySession.ScenarioTechnologyContinuation.Call(update.Correlation),
            "technology continuation differs from request");
        var spec = technology.Prepared;
        ScenarioGrantCheckpointInteraction.Validate(technology.Grant, spec);
        var leaf = ScenarioGrantCheckpointInteraction.Leaf(technology.Grant);
        int observer = leaf.Government?.Civilization ?? leaf.Emissary!.Actor;
        ValidatePrivateDecision(saved, command, binding, bindings, participants, input, spec, observer);
    }

    private static void ValidatePrivateDecision(ScenarioCommandState saved, ScenarioCommandState.Command command,
        ScenarioCommandState.Binding binding, Dictionary<ControllerId, ScenarioCommandState.Binding> bindings,
        Dictionary<ParticipantId, Participant> participants, OperationInput? input, InteractionSpec spec, int observer)
    {
        var update = command.Update;
        var recipient = spec.Recipient!.Value;
        var granted = binding.Authorization.Grant.Recipients.SingleOrDefault(r => r.Participant == recipient);
        Require(granted is not null && granted.Civilization.Value == observer && spec.Deadline is null
            && spec.DefaultChoice is null && spec.TextInput is null, "invalid gameplay recipient/prompt");
        TextValid(spec.Prompt);
        foreach (var option in spec.Options)
        {
            TextValid(option.Label);
            TextValid(option.Detail);
        }
        if (update.Interaction is { } interaction)
        {
            Require(binding.Active && update.Status == CommandStatus.AwaitingInteraction && input is null
                && interaction.Id.Value > 0 && interaction.Id.Value < saved.NextInteraction
                && interaction.Recipient == recipient && interaction.Observer.Value == observer && interaction.Spec == spec
                && participants.TryGetValue(recipient, out var participant) && participant.Civilization.Value == observer,
                "invalid waiting gameplay");
            return;
        }
        Require(update.Status == CommandStatus.Pending && input is not null
            && input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel && input.Text is null,
            "invalid gameplay resume input");
        if (input!.Source is { } source)
        {
            Require(source.Participant == recipient && source.Civilization.Value == observer && source.Source is null
                && source.Controller is { } controller && controller.Value > 0 && controller.Value < saved.NextController
                && !bindings.ContainsKey(controller) && Enum.IsDefined(source.Access), "invalid gameplay reply actor");
        }
        Require(input.Kind == OperationInputKind.Cancel ? input.Choice is null
            : input.Source is not null && input.Choice is { } choice && spec.Choices.Contains(choice),
            "invalid gameplay reply");
    }
}
