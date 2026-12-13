using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>C07 private city-entry choices and actual nested deletion incidents.</summary>
public sealed class CaravanOperation(CaravanTrade.Operation operation, Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation
{
    private CaravanDecision? pending;
    private OperationStep? completed;
    private InteractionSpec? intelligenceWindow;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed caravan presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            var previous = pending;
            pending = operation.ResumeDecision(CaravanInteraction.Reply(pending, input));
            if (!ReferenceEquals(previous, pending))
            { intelligenceWindow = null; }
            if (pending is not null)
            {
                context.Publish();
                var prompt = CaravanInteraction.Prompt(context, pending, recipient, ref intelligenceWindow, intelligence);
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = new OwnedList<NamedValue>([new("result", new CommandValue.Integer(operation.Result!.Value))]);
            context.Effect("trade.caravan", result);
            return completed = new(Result: result);
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() => operation.Dispose();
}

internal static class CaravanInteraction
{
    internal static ResearchReply? Reply(CaravanDecision? pending, OperationInput input) => pending switch
    {
        CaravanDecision.Lifecycle lifecycle => LifecycleInteraction.ResearchReply(lifecycle.Decision, input),
        CaravanDecision.Menu => LifecycleInteraction.Selection(AttackConfirmationInteraction.Reply(input)),
        _ => null
    };
    internal static InteractionSpec Prompt(OperationContext context, CaravanDecision decision, Func<int, ParticipantId> recipient, ref InteractionSpec? intelligenceWindow, Func<EmissaryIntelligence, InteractionSpec>? intelligence = null)
    {
        InteractionSpec prompt;
        if (decision is CaravanDecision.Menu menu)
        {
            var request = menu.Request;
            var options = new OwnedList<InteractionOption>(request.Actions.Select(action => new InteractionOption((int)action,
                action switch { CaravanAction.Deliver => MovementText.Read(context, MovementTextKind.Deliver, "Deliver"), CaravanAction.HelpBuildWonder => MovementText.Read(context, MovementTextKind.HelpWonder, "Help build wonder"), _ => MovementText.Read(context, MovementTextKind.Continue, "Continue") })));
            string demand = request.Demanded is null ? "" : request.Demanded.Value ? MovementText.Read(context, MovementTextKind.Demanded, " This cargo is demanded.") : MovementText.Read(context, MovementTextKind.NotDemanded, " This cargo is not demanded.");
            prompt = new(MovementText.Read(context, MovementTextKind.Caravan, $"{request.CargoName} caravan at {request.CityName}.{demand}", new(Cargo: request.CargoName, City: request.CityName, Demand: demand)), recipient(request.Actor),
                new CommandValue.City(request.City), new(options.Select(o => o.Value)))
            { Options = options };
            CaravanDisplay.Bind(context, prompt, request);
        }
        else if (decision is CaravanDecision.Lifecycle incident)
        { prompt = LifecycleInteraction.Prompt(context, incident.Decision, recipient, ref intelligenceWindow, intelligence); }
        else
        { throw new InvalidOperationException("Unknown caravan decision"); }
        return prompt;
    }
}
