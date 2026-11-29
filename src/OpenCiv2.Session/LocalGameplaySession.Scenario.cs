using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public abstract partial class LocalGameplaySession
{
    internal OperationStep ScenarioAggression(OperationContext context, CommandRequest request)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (current is not null || !ReferenceEquals(context.World, runtime.World) || !ReferenceEquals(context.Process, runtime.Process))
        { throw new InvalidOperationException("Scenario action requires its idle owning gameplay graph"); }
        int who = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "who")).Value.Value;
        int whom = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "whom")).Value.Value;
        // Check live recipients again on execution, including restored queued commands.
        bool invoked = ScenarioCivilizationActions.AggressionRecipients(context.World, who, whom);
        int result = 0;
        current = context;
        try
        {
            stackBudget.Steps = StackStepsPerSlice;
            if (invoked)
            {
                result = Gameplay.Lifecycle.ScenarioCivilizations.MakeAggression(who, whom);
                // Force-war's false return is not a no-change guarantee.
                context.Effect(SessionRuntime.ScenarioAggression, request.Arguments);
            }
        }
        finally { current = null; }
        return new(Result: new OwnedList<NamedValue>([new("result", new CommandValue.Integer(result)), new("invoked", new CommandValue.Boolean(invoked))]));
    }
}
