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
        if ((edit.Position is null) == (edit.Civilization is null))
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
        var record = new CommandRecord(actor, request, state.SinglePlayer!.EditorDestructionDefinition(), EmptyUpdate(correlation, CommandStatus.Pending));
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
    internal CommandDefinition EditorDestructionDefinition() => new(SessionRuntime.EditorDestructionDescriptor,
        (_, _, _) => new("command_not_available"), request => new EditorDestructionContinuation(this, request));

    private sealed class EditorDestructionContinuation(LocalGameplaySession host, CommandRequest request) : IContinuation
    {
        private WorldDestructionEditorOperation? child;
        private bool disposed, faulted;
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
                    string call = FormattableString.Invariant($"editor-destruction/{context.Correlation.Session.Value}/{context.Correlation.Command.Value}");
                    bool civilization = ((CommandValue.Boolean)CommandDescriptor.Value(request.Arguments, "civilization")).Value;
                    var owner = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "owner")).Value;
                    var point = new MapPoint(((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "x")).Value,
                        ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "y")).Value);
                    var editor = host.DestructionEditor();
                    child = new(civilization ? editor.BeginCivilization(owner, call) : editor.BeginUnits(point, call),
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
