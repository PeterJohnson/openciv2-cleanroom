using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal const string EditorResearchCompletion = "editor.research-completion";
    internal static CommandDescriptor EditorResearchCompletionDescriptor { get; } = new(1, EditorResearchCompletion,
        "Complete current research through the trusted world editor.", AccessClass.Player,
        new([new("civilization", ValueKind.Civilization)]), new([new("advance", ValueKind.Integer)]));

    internal CommandUpdate SubmitEditorResearchCompletion(ResearchCompletionWorldEdit edit, IPlayerClient frontend)
    {
        var status = EditorStatus;
        var identity = frontend.Identity;
        if (!state.Leases.TryGetValue(identity.Controller.Value, out var lease) || lease.Identity != identity || !lease.Active
            || identity.Kind != ControllerKind.Frontend || identity.Access != AccessClass.Player)
        { throw new InvalidOperationException("Research editing requires the owning frontend"); }
        var correlation = Correlation(state);
        lease.SubmissionCursor = correlation.Command.Value;
        if (!status.Available)
        { return EmptyUpdate(correlation, code: "editor_busy"); }
        if (!status.Enabled)
        { return EmptyUpdate(correlation, code: "editor_disabled"); }
        if (state.Revision == ulong.MaxValue)
        { return EmptyUpdate(correlation, code: "revision_exhausted"); }
        if (edit.Revision != state.Revision)
        { return EmptyUpdate(correlation, code: "stale_target"); }
        if (edit.Civilization.Value is < 1 or >= EntityLimits.Civilizations || !state.World.Globals.CivsAlive.Contains(edit.Civilization.Value))
        { return EmptyUpdate(correlation, code: "edit_unavailable"); }
        var request = new CommandRequest(EditorResearchCompletion, new([new("civilization", new CommandValue.Civilization(edit.Civilization))]));
        var actor = new CommandActor(identity.Participant, identity.Observer, identity.Controller, identity.Access);
        var record = new CommandRecord(actor, request, state.SinglePlayer!.EditorResearchCompletionDefinition(), EmptyUpdate(correlation, CommandStatus.Pending));
        state.Commands.Add(correlation.Command.Value, record);
        state.Ready.Enqueue(new(correlation.Command, new()));
        Deliver(state, record);
        return Snapshot(record);
    }
}

public abstract partial class LocalGameplaySession
{
    private ResearchFlow EditorCompletionFlow() => Gameplay.Research.Flow(Gameplay.Production,
        presentation.Cities.Effects.ResearchChoices, presentation.Cities.Effects.ResearchCompletion);
    // Only trusted host admission can enqueue this definition; it is never registered on a client.
    internal CommandDefinition EditorResearchCompletionDefinition() => new(SessionRuntime.EditorResearchCompletionDescriptor,
        (_, _, _) => new("command_not_available"), request => new EditorResearchCompletionContinuation(this, request));
    internal bool CanCaptureResearchCompletion(IContinuation value) => value is EditorResearchCompletionContinuation command && command.CanCapture(this);
    internal ResearchCompletionOperationState CaptureResearchCompletion(IContinuation value) =>
        value is EditorResearchCompletionContinuation command && command.CanCapture(this) ? command.Capture()
        : throw new InvalidOperationException("Research completion belongs to another owner or boundary");
    internal IContinuation RestoreResearchCompletion(CommandRequest request, ResearchCompletionOperationState saved) =>
        new EditorResearchCompletionContinuation(this, request, saved);
    internal static string ResearchCompletionCall(CommandCorrelation correlation) =>
        FormattableString.Invariant($"editor-research-completion/{correlation.Session.Value}/{correlation.Command.Value}");

    private sealed class EditorResearchCompletionContinuation(LocalGameplaySession host, CommandRequest request,
        ResearchCompletionOperationState? saved = null) : IContinuation
    {
        private ResearchCompletionOperation? child = saved is null ? null : ResearchCompletionOperation.Restore(host.EditorCompletionFlow(), saved, host.presentation.Intelligence);
        private bool disposed, faulted;
        internal bool CanCapture(LocalGameplaySession candidate) => ReferenceEquals(host, candidate) && !disposed && !faulted
            && !host.disposed && host.current is null && child is { CanCapture: true };
        internal ResearchCompletionOperationState Capture() => child!.Capture();
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed || host.disposed, this);
            if (faulted || host.current is not null || !ReferenceEquals(context.World, host.runtime.World)
                || !ReferenceEquals(context.Process, host.runtime.Process))
            { throw new InvalidOperationException("Research editing requires its idle owning gameplay graph"); }
            host.current = context;
            try
            {
                host.stackBudget.Steps = StackStepsPerSlice;
                if (child is null)
                {
                    if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
                    { return new(CommandStatus.Cancelled, Code: "cancelled"); }
                    if (!context.World.Globals.GameOptions.CheatMode)
                    { return new(CommandStatus.Failed, Code: "editor_disabled"); }
                    var civilization = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "civilization")).Value;
                    if (civilization.Value is < 1 or >= EntityLimits.Civilizations || !context.World.Globals.CivsAlive.Contains(civilization.Value))
                    { return new(CommandStatus.Failed, Code: "edit_unavailable"); }
                    child = new(host.EditorCompletionFlow().Complete(civilization.Value, 0, ResearchCompletionCall(context.Correlation)),
                        context.Actor.Participant, host.presentation.Intelligence);
                }
                return child.Resume(context, input);
            }
            catch { faulted = true; child?.Dispose(); context.Publish(); throw; }
            finally { host.current = null; }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
