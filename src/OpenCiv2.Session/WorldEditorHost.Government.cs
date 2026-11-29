using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal const string EditorGovernmentSelection = "editor.government-selection";
    internal static CommandDescriptor EditorGovernmentSelectionDescriptor { get; } = new(1, EditorGovernmentSelection,
        "Choose any government through the trusted world editor.", AccessClass.Player,
        new([new("civilization", ValueKind.Civilization)]), new([new("government", ValueKind.Integer)]));

    internal CommandUpdate SubmitEditorGovernmentSelection(GovernmentSelectionWorldEdit edit, IPlayerClient frontend)
    {
        var status = EditorStatus;
        var identity = frontend.Identity;
        if (!state.Leases.TryGetValue(identity.Controller.Value, out var lease) || lease.Identity != identity || !lease.Active
            || identity.Kind != ControllerKind.Frontend || identity.Access != AccessClass.Player)
        { throw new InvalidOperationException("Government editing requires the owning frontend"); }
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
        var request = new CommandRequest(EditorGovernmentSelection, new([new("civilization", new CommandValue.Civilization(edit.Civilization))]));
        var actor = new CommandActor(identity.Participant, identity.Observer, identity.Controller, identity.Access);
        var record = new CommandRecord(actor, request, state.SinglePlayer!.EditorGovernmentSelectionDefinition(), EmptyUpdate(correlation, CommandStatus.Pending));
        state.Commands.Add(correlation.Command.Value, record);
        state.Ready.Enqueue(new(correlation.Command, new()));
        Deliver(state, record);
        return Snapshot(record);
    }
}

public abstract partial class LocalGameplaySession
{
    // Only trusted host admission can enqueue this definition; it is never registered on a client.
    internal CommandDefinition EditorGovernmentSelectionDefinition() => new(SessionRuntime.EditorGovernmentSelectionDescriptor,
        (_, _, _) => new("command_not_available"), request => new EditorGovernmentSelectionContinuation(this, request));
    internal bool CanCaptureGovernmentSelection(IContinuation value) => value is EditorGovernmentSelectionContinuation command && command.CanCapture(this);
    internal GovernmentSelectionOperationState CaptureGovernmentSelection(IContinuation value) =>
        value is EditorGovernmentSelectionContinuation command && command.CanCapture(this) ? command.Capture()
        : throw new InvalidOperationException("Government selection belongs to another owner or boundary");
    internal IContinuation RestoreGovernmentSelection(CommandRequest request, GovernmentSelectionOperationState saved)
    {
        GovernmentSelectionOperation.ValidateState(saved);
        var civilization = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "civilization")).Value;
        if (!saved.AllGovernments || saved.Civilization != civilization.Value)
        { throw new ArgumentException("Government editor checkpoint does not match its request"); }
        editorRateChoices.Holds = saved.PreferenceHolds;
        return new EditorGovernmentSelectionContinuation(this, request, saved);
    }

    private sealed class EditorGovernmentSelectionContinuation(LocalGameplaySession host, CommandRequest request,
        GovernmentSelectionOperationState? saved = null) : IContinuation
    {
        private GovernmentSelectionOperation? child = saved is null ? null : GovernmentSelectionOperation.Restore(host.editorPreferences, host.editorRateChoices, saved);
        private bool disposed, faulted;
        internal bool CanCapture(LocalGameplaySession candidate) => ReferenceEquals(host, candidate) && !disposed && !faulted
            && !host.disposed && host.current is null && child is { CanCapture: true };
        internal GovernmentSelectionOperationState Capture() => child!.Capture();
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed || host.disposed, this);
            if (faulted || host.current is not null || !ReferenceEquals(context.World, host.runtime.World)
                || !ReferenceEquals(context.Process, host.runtime.Process))
            { throw new InvalidOperationException("Government editing requires its idle owning gameplay graph"); }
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
                    child = new(civilization.Value, context.Actor.Participant, host.editorPreferences, host.editorRateChoices, allGovernments: true);
                }
                return child.Resume(context, input);
            }
            catch { faulted = true; child?.Dispose(); context.Publish(); throw; }
            finally { host.current = null; }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
