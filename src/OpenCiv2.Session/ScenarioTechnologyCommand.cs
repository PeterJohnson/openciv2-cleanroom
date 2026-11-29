using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>Resolved V03 state and its already prepared private prompt, without an event or VM stack.</summary>
internal sealed record ScenarioTechnologyCommandState(ResearchGrantState Grant, InteractionSpec Prepared);

public abstract partial class LocalGameplaySession
{
    internal ScenarioTechnologyContinuation BeginScenarioTechnology(CommandRequest request) => new(this, request);
    internal ScenarioTechnologyContinuation RestoreScenarioTechnology(
        CommandRequest request, ScenarioTechnologyCommandState saved) => new(this, request, saved);

    /// <summary>S02 GiveTechnology with explicit operands. Every resume uses the owning presentation
    /// scope. The invocation receipt precedes V03's effects and survives failure or denied prompts.</summary>
    internal sealed class ScenarioTechnologyContinuation : IContinuation
    {
        private readonly LocalGameplaySession host;
        private readonly CommandRequest request;
        private ResearchGrants.Operation? grant;
        private InteractionSpec? prepared;
        private bool disposed, faulted;

        internal ScenarioTechnologyContinuation(LocalGameplaySession host, CommandRequest request,
            ScenarioTechnologyCommandState? saved = null)
        {
            this.host = host;
            this.request = request;
            if (saved is not null)
            {
                grant = host.Gameplay.Research.Grants.Restore(saved.Grant);
                prepared = saved.Prepared;
            }
        }

        internal bool CanCapture => !disposed && !faulted && prepared is not null
            && grant is { CanCapture: true, Completed: false, Pending: not null };

        internal ScenarioTechnologyCommandState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Scenario technology has no retained decision boundary");
            }
            return new(grant!.Capture(), prepared!);
        }

        internal static string Call(CommandCorrelation correlation) =>
            FormattableString.Invariant($"scenario-technology/{correlation.Session.Value}/{correlation.Command.Value}");

        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed || host.disposed, this);
            if (faulted || host.current is not null || !ReferenceEquals(context.World, host.runtime.World)
                || !ReferenceEquals(context.Process, host.runtime.Process))
            {
                throw new InvalidOperationException("Scenario technology requires its idle owning gameplay graph");
            }
            host.current = context;
            try
            {
                host.stackBudget.Steps = StackStepsPerSlice;
                if (grant is null)
                {
                    int civilization = ((CommandValue.Civilization)CommandDescriptor.Value(
                        request.Arguments, "civilization")).Value.Value;
                    int advance = ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "advance")).Value;
                    grant = host.Gameplay.Lifecycle.ScenarioCivilizations.BeginGrant(
                        civilization, advance, Call(context.Correlation));
                    if (grant is null)
                    {
                        return new(Result: new([new("result", new CommandValue.Integer(0))]));
                    }
                    context.Effect(SessionRuntime.ScenarioTechnology, request.Arguments);
                }
                var previous = grant.Pending;
                var pending = grant.Resume(ResearchGrantInteraction.Reply(previous, input));
                if (!ReferenceEquals(previous, pending))
                {
                    prepared = null;
                }
                if (pending is not null)
                {
                    prepared ??= ResearchGrantInteraction.Prompt(context, pending, host.scenarioRecipient,
                        host.presentation.Intelligence, ref prepared);
                    context.Publish();
                    return new(CommandStatus.AwaitingInteraction, Interaction: prepared);
                }
                if (!grant.Completed)
                {
                    context.Publish();
                    return new(CommandStatus.Pending) { ReadyToContinue = true };
                }
                var result = new OpenCiv2.Base.OwnedList<NamedValue>([new("result", new CommandValue.Integer(1))]);
                return grant.PresentationFailures.Count == 0 ? new(Result: result)
                    : new(CommandStatus.Failed, result, "scenario_technology_presentation_failed");
            }
            catch
            {
                faulted = true;
                grant?.Dispose();
                context.Publish();
                throw;
            }
            finally
            {
                host.current = null;
            }
        }

        public void Dispose()
        {
            disposed = true;
            grant?.Dispose();
        }
    }
}
