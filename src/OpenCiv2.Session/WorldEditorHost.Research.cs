using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal const string EditorResearchChoice = "editor.research-choice";
    internal static CommandDescriptor EditorResearchChoiceDescriptor { get; } = new(1, EditorResearchChoice,
        "Choose research through the trusted world editor.", AccessClass.Player,
        new([new("civilization", ValueKind.Civilization)]), new([new("advance", ValueKind.Integer)]));

    internal CommandUpdate SubmitEditorResearchChoice(ResearchChoiceWorldEdit edit, IPlayerClient frontend)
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
        var request = new CommandRequest(EditorResearchChoice, new([new("civilization", new CommandValue.Civilization(edit.Civilization))]));
        var actor = new CommandActor(identity.Participant, identity.Observer, identity.Controller, identity.Access);
        var record = new CommandRecord(actor, request, state.SinglePlayer!.EditorResearchChoiceDefinition(), EmptyUpdate(correlation, CommandStatus.Pending));
        state.Commands.Add(correlation.Command.Value, record);
        state.Ready.Enqueue(new(correlation.Command, new()));
        Deliver(state, record);
        return Snapshot(record);
    }
}

public abstract partial class LocalGameplaySession
{
    // Only trusted host admission can enqueue this definition; it is never registered on a client.
    internal CommandDefinition EditorResearchChoiceDefinition() => new(SessionRuntime.EditorResearchChoiceDescriptor,
        (_, _, _) => new("command_not_available"), request => new EditorResearchChoiceContinuation(this, request));
    internal bool CanCaptureResearchChoice(IContinuation value) => value is EditorResearchChoiceContinuation command && command.CanCapture(this);
    internal ResearchSelectionOperationState CaptureResearchChoice(IContinuation value) =>
        value is EditorResearchChoiceContinuation command && command.CanCapture(this) ? command.Capture()
        : throw new InvalidOperationException("Research choice belongs to another owner or boundary");
    internal IContinuation RestoreResearchChoice(CommandRequest request, ResearchSelectionOperationState saved) =>
        new EditorResearchChoiceContinuation(this, request, saved);
    internal static string ResearchChoiceCall(CommandCorrelation correlation) =>
        FormattableString.Invariant($"editor-research/{correlation.Session.Value}/{correlation.Command.Value}");

    private sealed class EditorResearchChoiceContinuation(LocalGameplaySession host, CommandRequest request,
        ResearchSelectionOperationState? saved = null) : IContinuation
    {
        private ResearchSelectionOperation? child = saved is null ? null : ResearchSelectionOperation.Restore(host.runtime.World,
            host.runtime.Process.Rules, host.runtime.GameplayRandom, host.presentation.Cities.Effects.ResearchChoices, saved);
        private bool disposed, faulted;
        internal bool CanCapture(LocalGameplaySession candidate) => ReferenceEquals(host, candidate) && !disposed && !faulted
            && !host.disposed && host.current is null && child is { CanCapture: true };
        internal ResearchSelectionOperationState Capture() => child!.Capture();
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
                    { return new(CommandStatus.Rejected, Code: "editor_disabled"); }
                    var civilization = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "civilization")).Value;
                    if (civilization.Value is < 1 or >= EntityLimits.Civilizations || !context.World.Globals.CivsAlive.Contains(civilization.Value))
                    { return new(CommandStatus.Rejected, Code: "edit_unavailable"); }
                    child = new(new(context.World, context.Process.Rules, context.Gameplay, host.presentation.Cities.Effects.ResearchChoices,
                        civilization.Value, 1, ResearchChoiceCall(context.Correlation)), context.Actor.Participant);
                }
                return child.Resume(context, input);
            }
            catch { faulted = true; child?.Dispose(); context.Publish(); throw; }
            finally { host.current = null; }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
