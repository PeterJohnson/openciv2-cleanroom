using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;

namespace OpenCiv2.Session;

public static partial class ScenarioCommandStateCodec
{
    private const int MaximumCreationEffects = NativeContactStateCodec.MaximumNodes;
    private static void ValidateCreation(ScenarioCommandState saved, ScenarioCommandState.Command command,
        ScenarioCommandState.Binding binding, Dictionary<ControllerId, ScenarioCommandState.Binding> bindings,
        Dictionary<ParticipantId, Participant> participants, OperationInput? input)
    {
        ScenarioUnitCreation operands;
        try
        { operands = SessionRuntime.ParseScenarioCreation(command.Request); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid scenario creation operands", error); }
        var update = command.Update;
        Require(!command.DialogStarted && update.Committed.Count <= MaximumCreationEffects, "invalid creation continuation/effect budget");
        int invocations = 0;
        for (int i = 0; i < update.Committed.Count; ++i)
        {
            var effect = update.Committed[i];
            ValuesValid(effect.Values);
            Require(effect.Index == (ulong)i + 1, "invalid creation effect order");
            if (effect.Name == command.Request.Name)
            {
                ++invocations;
                Require(effect.Values.Equals(command.Request.Arguments), "invalid creation invocation");
            }
            else
            {
                Require(effect.Name == "government.revolution_started" && effect.Values.Count == 1
                    && effect.Values[0].Name == "civilization"
                    && effect.Values[0].Value is CommandValue.Integer { Value: >= 1 and <= 7 }, "invalid creation government effect");
            }
        }
        // The receipt follows the first creation slice, which may already have entered diplomacy.
        Require(invocations <= 1 && (update.Committed.Count == 0 || invocations == 1), "invalid creation invocation count");
        if (update.Status.Terminal())
        {
            Require(command.Creation is null && update.Interaction is null, "terminal creation retains work");
            Require(input is null || update.Status == CommandStatus.Cancelled && input == new OperationInput(),
                "terminal creation has executable input");
            if (update.Status == CommandStatus.Cancelled)
            { Require(update.Result.Count == 0 && update.Committed.Count == 0, "cancelled creation has effects"); }
            if (update.Status == CommandStatus.Completed || update.Result.Count != 0)
            {
                var descriptor = SessionRuntime.ScenarioDescriptors.Single(d => d.Name == command.Request.Name);
                Require(CommandDescriptor.ValidateValues(descriptor.Result, update.Result) is null, "invalid creation result");
                Require(CommandDescriptor.Value(update.Result, "invoked") == new CommandValue.Boolean(invocations != 0), "inconsistent creation invocation");
                int result = ((CommandValue.Integer)CommandDescriptor.Value(update.Result, "result")).Value;
                var unit = update.Result.FirstOrDefault(v => v.Name == "unit")?.Value as CommandValue.Unit;
                Require(result is 0 or 1 && (result == 0 || invocations == 1)
                    && (result == 1) == (unit is not null), "invalid created target");
            }
            return;
        }
        Require(update.Result.Count == 0 && update.Code.Length == 0, "pending creation has terminal output");
        if (command.Creation is not { } creation)
        {
            Require(binding.Active && update.Status == CommandStatus.Pending && update.Interaction is null
                && update.Committed.Count == 0 && input == new OperationInput(), "invalid queued creation");
            return;
        }
        var choice = ContactCheckpointInteraction.Validate(creation.Creation, creation.Prepared);
        Require(invocations == 1 && creation.Creation.Resolved == operands && creation.Creation.EventIdentity is null
            && creation.Creation.Phase == ScenarioUnitCreationPhase.Creation
            && creation.Creation.Call == LocalGameplaySession.ScenarioCreationContinuation.Call(update.Correlation),
            "creation continuation differs from request");
        ValidatePrivateDecision(saved, command, binding, bindings, participants, input, creation.Prepared, choice.Observer);
    }
}
