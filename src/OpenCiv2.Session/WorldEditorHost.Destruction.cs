using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal const string EditorDestruction = "editor.destruction";
    internal static CommandDescriptor EditorDestructionDescriptor { get; } = new(1, EditorDestruction,
        "Destroy a civilization or the units at a cursor through the trusted world editor.", AccessClass.Player,
        new([new("civilization", ValueKind.Boolean), new("owner", ValueKind.Civilization), new("x", ValueKind.Integer), new("y", ValueKind.Integer)]), new([]));

    // P05 menu 750 adds U04 focusActive(0). Keep the entire operation on the
    // trusted editor port, including after a queued destruction is restored.
    internal static CommandDescriptor EditorMenuDestructionDescriptor { get; } =
        EditorDestructionDescriptor with { Version = 2, Help = "Destroy the cursor stack and refocus the active unit." };

    internal CommandUpdate SubmitEditorDestruction(DestructionWorldEdit edit, IPlayerClient frontend)
    {
        var status = EditorStatus;
        var identity = frontend.Identity;
        if (!state.Leases.TryGetValue(identity.Controller.Value, out var lease) || lease.Identity != identity || !lease.Active
            || identity.Kind != ControllerKind.Frontend || identity.Access != AccessClass.Player)
        { throw new InvalidOperationException("Destruction editing requires the owning frontend"); }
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
        if ((edit.Position is null) == (edit.Civilization is null) || edit.Refocus && edit.Position is null)
        { return EmptyUpdate(correlation, code: "invalid_edit"); }
        if (edit.Civilization is { } civilization && (civilization.Value is 0 or >= EntityLimits.Civilizations
            || !state.World.Globals.CivsAlive.Contains(civilization.Value)))
        { return EmptyUpdate(correlation, code: "invalid_choice"); }
        var point = edit.Position ?? default;
        var request = new CommandRequest(EditorDestruction, new([
            new("civilization", new CommandValue.Boolean(edit.Civilization is not null)),
            new("owner", new CommandValue.Civilization(edit.Civilization ?? new(0))),
            new("x", new CommandValue.Integer(point.X)), new("y", new CommandValue.Integer(point.Y))]));
        var actor = new CommandActor(identity.Participant, identity.Observer, identity.Controller, identity.Access);
        var record = new CommandRecord(actor, request, state.SinglePlayer!.EditorDestructionDefinition(edit.Refocus), EmptyUpdate(correlation, CommandStatus.Pending));
        state.Commands.Add(correlation.Command.Value, record);
        state.Ready.Enqueue(new(correlation.Command, new()));
        Deliver(state, record);
        return Snapshot(record);
    }
}

public abstract partial class LocalGameplaySession
{
    private WorldDestructionEditor DestructionEditor() => new(runtime.World, Gameplay.Stacks, Gameplay.Lifecycle.Loss,
        Gameplay.Lifecycle.Cities, Gameplay.Lifecycle.Elimination, Gameplay.Lifecycle.Incidents);
    // Host-only definition: it is not registered in player, developer or scenario catalogs.
    internal CommandDefinition EditorDestructionDefinition(bool refocus) =>
        new(refocus ? SessionRuntime.EditorMenuDestructionDescriptor : SessionRuntime.EditorDestructionDescriptor,
            (_, _, _) => new("command_not_available"), request => new EditorDestructionContinuation(this, request, refocus));
    internal bool CanCaptureDestruction(IContinuation value) => value is EditorDestructionContinuation command && command.CanCapture(this);
    internal WorldDestructionEditorOperationState CaptureDestruction(IContinuation value) =>
        value is EditorDestructionContinuation command && command.CanCapture(this) ? command.Capture()
        : throw new InvalidOperationException("Destruction belongs to another owner or boundary");
    internal IContinuation RestoreDestruction(CommandRequest request, WorldDestructionEditorOperationState saved, bool refocus) =>
        new EditorDestructionContinuation(this, request, refocus, saved);
    internal static string DestructionCall(CommandCorrelation correlation) =>
        FormattableString.Invariant($"editor-destruction/{correlation.Session.Value}/{correlation.Command.Value}");
    internal static (CivilizationSlot? Civilization, MapPoint Cursor) DestructionRequest(CommandRequest request)
    {
        bool civilization = ((CommandValue.Boolean)CommandDescriptor.Value(request.Arguments, "civilization")).Value;
        var owner = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "owner")).Value;
        var point = new MapPoint(((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "x")).Value,
            ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "y")).Value);
        return (civilization ? owner : null, point);
    }
    private CivilizationCreation RestoreDestructionCreation(CivilizationCreationState saved)
    {
        using var factory = Gameplay.Lifecycle.Create(saved.Civilization, saved.Call);
        return factory.Restore(saved);
    }

    private sealed class EditorDestructionContinuation(LocalGameplaySession host, CommandRequest request, bool refocus,
        WorldDestructionEditorOperationState? saved = null) : IContinuation
    {
        private WorldDestructionEditorOperation? child = saved is null ? null : WorldDestructionEditorOperation.Restore(host.DestructionEditor(), saved,
            host.scenarioRecipient, host.presentation.Intelligence, host.RestoreDestructionCreation);
        private UnitFocusOperation? focus;
        private bool disposed, faulted;
        internal bool CanCapture(LocalGameplaySession candidate) => ReferenceEquals(host, candidate) && !disposed && !faulted
            && !host.disposed && host.current is null && child is { CanCapture: true };
        internal WorldDestructionEditorOperationState Capture() => child!.Capture();
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed || host.disposed, this);
            if (faulted || host.current is not null || !ReferenceEquals(context.World, host.runtime.World)
                || !ReferenceEquals(context.Process, host.runtime.Process))
            { throw new InvalidOperationException("Destruction editing requires its idle owning gameplay graph"); }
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
                    string call = DestructionCall(context.Correlation);
                    var edit = DestructionRequest(request);
                    var editor = host.DestructionEditor();
                    child = new(edit.Civilization is { } owner ? editor.BeginCivilization(owner, call) : editor.BeginUnits(edit.Cursor, call),
                        host.scenarioRecipient, host.presentation.Intelligence);
                }
                if (focus is not null)
                { return focus.Resume(context, input); }
                var step = child.Resume(context, input);
                if (!refocus || step.Status != CommandStatus.Completed)
                { return step; }
                focus = new(host.Gameplay.Focus.Begin(DestructionRequest(request).Cursor, 0,
                    context.World.Multiplayer.LocalHuman, DestructionCall(context.Correlation) + "/focus"),
                    host.scenarioRecipient, host.presentation.Intelligence);
                return focus.Resume(context, new());
            }
            catch { faulted = true; child?.Dispose(); context.Publish(); throw; }
            finally { host.current = null; }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; focus?.Dispose(); child?.Dispose(); }
    }
}
