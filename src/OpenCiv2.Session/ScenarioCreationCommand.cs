using System.Text.Json;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal static ScenarioUnitCreation ParseScenarioCreation(CommandRequest request)
    {
        var values = request.Arguments;
        string locations = ((CommandValue.Text)CommandDescriptor.Value(values, "locations")).Value;
        if (locations.Length > 1024)
        { throw new ArgumentException("invalid_creation_locations"); }
        var points = new List<MapPoint>();
        try
        {
            using var document = JsonDocument.Parse(locations, new JsonDocumentOptions { MaxDepth = 3 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() > 10)
            { throw new ArgumentException("invalid_creation_locations"); }
            foreach (var point in root.EnumerateArray())
            {
                if (point.ValueKind != JsonValueKind.Array || point.GetArrayLength() != 2
                    || point[0].ValueKind != JsonValueKind.Number || !point[0].TryGetInt32(out int x)
                    || point[1].ValueKind != JsonValueKind.Number || !point[1].TryGetInt32(out int y))
                { throw new ArgumentException("invalid_creation_locations"); }
                points.Add(new(x, y));
            }
        }
        catch (JsonException error) { throw new ArgumentException("invalid_creation_locations", error); }
        var input = new ScenarioUnitCreation(
            ((CommandValue.Civilization)CommandDescriptor.Value(values, "civilization")).Value.Value,
            ((CommandValue.Integer)CommandDescriptor.Value(values, "type")).Value, new(points),
            ((CommandValue.Boolean)CommandDescriptor.Value(values, "veteran")).Value,
            (values.FirstOrDefault(v => v.Name == "home")?.Value as CommandValue.Text)?.Value);
        try
        { input.Validate(); }
        catch (ArgumentException error) { throw new ArgumentException("invalid_creation_operands", error); }
        return input;
    }
}

public abstract partial class LocalGameplaySession
{
    internal IContinuation BeginScenarioCreation(CommandRequest request) => new ScenarioCreationContinuation(this, request);

    private sealed class ScenarioCreationContinuation(LocalGameplaySession host, CommandRequest request) : IContinuation
    {
        private ScenarioUnitActions.CreateOperation? creation;
        private DiplomaticContactDecision? pending;
        private InteractionSpec? prepared;
        private bool disposed, faulted, recorded;

        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed || host.disposed, this);
            if (faulted || host.current is not null || !ReferenceEquals(context.World, host.runtime.World)
                || !ReferenceEquals(context.Process, host.runtime.Process))
            { throw new InvalidOperationException("Scenario creation requires its idle owning gameplay graph"); }
            host.current = context;
            try
            {
                host.stackBudget.Steps = StackStepsPerSlice;
                creation ??= host.Gameplay.Lifecycle.ScenarioUnits.BeginCreate(SessionRuntime.ParseScenarioCreation(request),
                    FormattableString.Invariant($"scenario-creation/{context.Correlation.Session.Value}/{context.Correlation.Command.Value}"));
                var previous = pending;
                pending = creation.Resume(DiplomaticContactInteraction.Reply(pending, input));
                RecordInvocation();
                if (!ReferenceEquals(previous, pending))
                { prepared = null; }
                if (pending is not null)
                {
                    var prompt = DiplomaticContactInteraction.Prompt(context, pending, host.scenarioRecipient, host.presentation.Intelligence, ref prepared);
                    context.Publish();
                    return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
                }
                if (!creation.Completed)
                { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
                var result = new List<NamedValue> { new("result", new CommandValue.Integer(creation.Result!.Value)),
                    new("invoked", new CommandValue.Boolean(creation.Invoked)) };
                if (creation.Created is { } target)
                { result.Add(new("unit", new CommandValue.Unit(target))); }
                return creation.PresentationFailures.Count == 0 ? new(Result: new(result))
                    : new(CommandStatus.Failed, new(result), "scenario_creation_presentation_failed");
            }
            catch
            {
                faulted = true;
                RecordInvocation();
                creation?.Dispose();
                context.Publish();
                throw;
            }
            finally { host.current = null; }

            void RecordInvocation()
            {
                if (creation is { Invoked: true } && !recorded)
                {
                    recorded = true;
                    context.Effect(SessionRuntime.ScenarioCreateUnit, request.Arguments);
                }
            }
        }
        public void Dispose() { disposed = true; creation?.Dispose(); }
    }
}
