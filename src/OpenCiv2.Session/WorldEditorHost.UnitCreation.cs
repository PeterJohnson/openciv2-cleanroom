using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal const string EditorUnitCreation = "editor.unit-creation";
    internal static CommandDescriptor EditorUnitCreationDescriptor { get; } = new(1, EditorUnitCreation,
        "Create a unit through the trusted world editor.", AccessClass.Player,
        new([new("owner", ValueKind.Civilization), new("type", ValueKind.Integer), new("x", ValueKind.Integer),
            new("y", ValueKind.Integer), new("veteran", ValueKind.Boolean), new("obsolete", ValueKind.Boolean), new("prerequisites", ValueKind.Boolean)]),
        new([new("created", ValueKind.Boolean), new("unit", ValueKind.Unit, false)]));

    internal WorldEditorUnitCreation? InspectEditorUnitCreation(CivilizationSlot owner, bool showObsolete, bool ignorePrerequisites)
    {
        var status = EditorStatus;
        if (!status.Available || !status.Enabled || owner.Value >= EntityLimits.Civilizations)
        { return null; }
        var editor = state.SinglePlayer!.UnitCreationEditor();
        return new(state.Revision, state.World.Multiplayer.LocalHuman, owner,
            new(editor.Owners().Select(c => new EditorUnitOwner(c, CivilizationText.Adjective(state.World, state.Process.Rules, c.Value)))),
            new(editor.Options(owner, showObsolete, ignorePrerequisites).Select(t => new EditorUnitCreationType(t.Type, t.Name))));
    }

    internal CommandUpdate SubmitEditorUnitCreation(UnitCreationWorldEdit edit, IPlayerClient frontend)
    {
        var status = EditorStatus;
        var identity = frontend.Identity;
        if (!state.Leases.TryGetValue(identity.Controller.Value, out var lease) || lease.Identity != identity || !lease.Active
            || identity.Kind != ControllerKind.Frontend || identity.Access != AccessClass.Player)
        { throw new InvalidOperationException("Unit creation editing requires the owning frontend"); }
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
        if (!state.SinglePlayer!.UnitCreationEditor().Options(edit.Owner, edit.ShowObsolete, edit.IgnorePrerequisites).Any(t => t.Type == edit.Type))
        { return EmptyUpdate(correlation, code: "invalid_choice"); }
        var request = new CommandRequest(EditorUnitCreation, new([
            new("owner", new CommandValue.Civilization(edit.Owner)), new("type", new CommandValue.Integer(edit.Type)),
            new("x", new CommandValue.Integer(edit.Position.X)), new("y", new CommandValue.Integer(edit.Position.Y)),
            new("veteran", new CommandValue.Boolean(edit.Veteran)), new("obsolete", new CommandValue.Boolean(edit.ShowObsolete)),
            new("prerequisites", new CommandValue.Boolean(edit.IgnorePrerequisites))]));
        var actor = new CommandActor(identity.Participant, identity.Observer, identity.Controller, identity.Access);
        var record = new CommandRecord(actor, request, state.SinglePlayer.EditorUnitCreationDefinition(), EmptyUpdate(correlation, CommandStatus.Pending));
        state.Commands.Add(correlation.Command.Value, record);
        state.Ready.Enqueue(new(correlation.Command, new()));
        Deliver(state, record);
        return Snapshot(record);
    }
}

public abstract partial class LocalGameplaySession
{
    internal UnitCreationEditor UnitCreationEditor() => new(runtime.World, runtime.Process.Rules.Definitions, Gameplay.Lifecycle.Units);
    // Only the trusted editor port can enqueue this definition. It is not a player/scenario capability.
    internal CommandDefinition EditorUnitCreationDefinition() => new(SessionRuntime.EditorUnitCreationDescriptor,
        (_, _, _) => new("command_not_available"), request => new EditorUnitCreationContinuation(this, request));
    internal bool CanCaptureUnitCreation(IContinuation value) => value is EditorUnitCreationContinuation command && command.CanCapture(this);
    internal UnitCreationEditorOperationState CaptureUnitCreation(IContinuation value) =>
        value is EditorUnitCreationContinuation command && command.CanCapture(this) ? command.Capture()
        : throw new InvalidOperationException("Unit creation belongs to another owner or boundary");
    internal IContinuation RestoreUnitCreation(CommandRequest request, UnitCreationEditorOperationState saved) =>
        new EditorUnitCreationContinuation(this, request, saved);
    internal static string UnitCreationCall(CommandCorrelation correlation) =>
        FormattableString.Invariant($"editor-unit/{correlation.Session.Value}/{correlation.Command.Value}");
    internal static EditorUnitCreation UnitCreationRequest(CommandRequest request) => new(
        ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "owner")).Value,
        ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "type")).Value,
        new(((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "x")).Value,
            ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "y")).Value),
        ((CommandValue.Boolean)CommandDescriptor.Value(request.Arguments, "veteran")).Value,
        ((CommandValue.Boolean)CommandDescriptor.Value(request.Arguments, "obsolete")).Value,
        ((CommandValue.Boolean)CommandDescriptor.Value(request.Arguments, "prerequisites")).Value);

    private sealed class EditorUnitCreationContinuation(LocalGameplaySession host, CommandRequest request,
        UnitCreationEditorOperationState? saved = null) : IContinuation
    {
        private UnitCreationEditorOperation? child = saved is null ? null : UnitCreationEditorOperation.Restore(host.UnitCreationEditor(), saved,
            host.scenarioRecipient, host.presentation.Intelligence);
        private bool disposed, faulted;
        internal bool CanCapture(LocalGameplaySession candidate) => ReferenceEquals(host, candidate) && !disposed && !faulted
            && !host.disposed && host.current is null && child is { CanCapture: true };
        internal UnitCreationEditorOperationState Capture() => child!.Capture();
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed || host.disposed, this);
            if (faulted || host.current is not null || !ReferenceEquals(context.World, host.runtime.World)
                || !ReferenceEquals(context.Process, host.runtime.Process))
            { throw new InvalidOperationException("Unit creation editing requires its idle owning gameplay graph"); }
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
                    child = new(host.UnitCreationEditor().Begin(UnitCreationRequest(request), UnitCreationCall(context.Correlation)),
                        host.scenarioRecipient, host.presentation.Intelligence);
                }
                return child.Resume(context, input);
            }
            catch { faulted = true; child?.Dispose(); context.Publish(); throw; }
            finally { host.current = null; }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
