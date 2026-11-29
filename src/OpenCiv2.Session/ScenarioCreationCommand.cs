using System.Text.Json;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

internal sealed record ScenarioCreationCommandState(ScenarioUnitCreationState Creation, InteractionSpec Prepared);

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
    internal ScenarioCreationContinuation BeginScenarioCreation(CommandRequest request) => new(this, request);
    internal ScenarioCreationContinuation RestoreScenarioCreation(CommandRequest request, ScenarioCreationCommandState saved) => new(this, request, saved);

    internal sealed class ScenarioCreationContinuation : IContinuation
    {
        private readonly LocalGameplaySession host;
        private readonly CommandRequest request;
        private ScenarioUnitActions.CreateOperation? creation;
        private DiplomaticContactDecision? pending;
        private InteractionSpec? prepared;
        private bool disposed, faulted, recorded;

        internal ScenarioCreationContinuation(LocalGameplaySession host, CommandRequest request, ScenarioCreationCommandState? saved = null)
        {
            this.host = host;
            this.request = request;
            if (saved is not null)
            {
                creation = host.Gameplay.Lifecycle.ScenarioUnits.Restore(saved.Creation);
                pending = creation.Pending;
                prepared = saved.Prepared;
                recorded = creation.Invoked;
            }
        }
        internal bool CanCapture => !disposed && !faulted && recorded && prepared is not null
            && creation is { CanCapture: true, Completed: false, Pending: not null };
        internal ScenarioCreationCommandState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Scenario creation has no retained decision boundary"); }
            return new(creation!.Capture(), prepared!);
        }
        internal static string Call(CommandCorrelation correlation) =>
            FormattableString.Invariant($"scenario-creation/{correlation.Session.Value}/{correlation.Command.Value}");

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
                    Call(context.Correlation));
                var previous = pending;
                pending = creation.Resume(DiplomaticContactInteraction.Reply(pending, input));
                RecordInvocation();
                if (!ReferenceEquals(previous, pending))
                { prepared = null; }
                if (pending is not null)
                {
                    prepared ??= DiplomaticContactInteraction.Prompt(context, pending, host.scenarioRecipient, host.presentation.Intelligence, ref prepared);
                    context.Publish();
                    return new(CommandStatus.AwaitingInteraction, Interaction: prepared);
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
