using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal const string EditorTechnology = "editor.technology";
    internal static CommandDescriptor EditorTechnologyDescriptor { get; } = new(1, EditorTechnology,
        "Edit technology through the trusted world editor.", AccessClass.Player,
        new([new("civilization", ValueKind.Civilization), new("advance", ValueKind.Integer), new("all", ValueKind.Boolean)]),
        new([new("edited", ValueKind.Boolean)]));

    internal WorldEditorTechnologies? InspectEditorTechnologies(CivilizationSlot civilization)
    {
        var status = EditorStatus;
        if (!status.Available || !status.Enabled || civilization.Value is < 1 or >= EntityLimits.Civilizations
            || !state.World.Globals.CivsAlive.Contains(civilization.Value))
        { return null; }
        var options = state.SinglePlayer!.TechnologyEditor().Options(civilization);
        return new(state.Revision, civilization, state.World.Civilizations[civilization.Value].FutureTechs, new(options.Select(o => new EditorTechnology(o.Advance, o.Name, o.Known, o.MissingPrerequisites))));
    }

    internal CommandUpdate SubmitEditorTechnology(TechnologyWorldEdit edit, IPlayerClient frontend)
    {
        var status = EditorStatus;
        var identity = frontend.Identity;
        if (!state.Leases.TryGetValue(identity.Controller.Value, out var lease) || lease.Identity != identity || !lease.Active
            || identity.Kind != ControllerKind.Frontend || identity.Access != AccessClass.Player)
        { throw new InvalidOperationException("Technology editing requires the owning frontend"); }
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
        if (edit.Advance is < 0 or >= RuleLimits.Advances || !state.Process.Rules.Definitions.Advances[edit.Advance].Enabled)
        { return EmptyUpdate(correlation, code: "invalid_choice"); }
        var request = new CommandRequest(EditorTechnology, new([
            new("civilization", new CommandValue.Civilization(edit.Civilization)),
            new("advance", new CommandValue.Integer(edit.Advance)), new("all", new CommandValue.Boolean(edit.All))]));
        var actor = new CommandActor(identity.Participant, identity.Observer, identity.Controller, identity.Access);
        var record = new CommandRecord(actor, request, state.SinglePlayer!.EditorTechnologyDefinition(), EmptyUpdate(correlation, CommandStatus.Pending));
        state.Commands.Add(correlation.Command.Value, record);
        state.Ready.Enqueue(new(correlation.Command, new()));
        Deliver(state, record);
        return Snapshot(record);
    }
}

public abstract partial class LocalGameplaySession
{
    internal TechnologyEditor TechnologyEditor() => new(runtime.World, runtime.Process.Rules, Gameplay.Research.Grants, new TechnologyEffects(this));

    // Intentionally absent from the player/scenario command registries. Only trusted host
    // admission can enqueue this definition; terminal native records resolve it explicitly.
    internal CommandDefinition EditorTechnologyDefinition() => new(SessionRuntime.EditorTechnologyDescriptor, (_, _, _) => new("command_not_available"),
        request => new EditorTechnologyContinuation(this, request));
    internal bool CanCaptureTechnology(IContinuation value) => value is EditorTechnologyContinuation command && command.CanCapture(this);
    internal TechnologyEditorOperationState CaptureTechnology(IContinuation value) =>
        value is EditorTechnologyContinuation command && command.CanCapture(this) ? command.Capture()
        : throw new InvalidOperationException("Technology continuation belongs to another owner or boundary");
    internal IContinuation RestoreTechnology(CommandRequest request, TechnologyEditorOperationState saved) =>
        new EditorTechnologyContinuation(this, request, saved);
    internal static string TechnologyCall(CommandCorrelation correlation) =>
        FormattableString.Invariant($"editor-technology/{correlation.Session.Value}/{correlation.Command.Value}");

    private sealed class TechnologyEffects(LocalGameplaySession host) : ITechnologyEditorEffects
    {
        public void AllKnowledge(int civilization, bool granted)
        {
            var context = host.Current();
            string name = CivilizationText.Adjective(context.World, context.Process.Rules, civilization);
            context.Notify!(context.Actor.Civilization, granted
                ? $"All technologies given to the {name} civilization." : $"All technologies removed from the {name} civilization.");
        }
        public void RefreshCities() => host.Current().Publish();
    }

    private sealed class EditorTechnologyContinuation(LocalGameplaySession host, CommandRequest request,
        TechnologyEditorOperationState? saved = null) : IContinuation
    {
        private TechnologyEditorOperation? child = saved is null ? null : TechnologyEditorOperation.Restore(host.TechnologyEditor(), saved,
            host.scenarioRecipient, host.presentation.Intelligence);
        private bool disposed, faulted;
        internal bool CanCapture(LocalGameplaySession candidate) => ReferenceEquals(host, candidate) && !disposed && !faulted
            && !host.disposed && host.current is null && child is { CanCapture: true };
        internal TechnologyEditorOperationState Capture() => child!.Capture();
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed || host.disposed, this);
            if (faulted || host.current is not null || !ReferenceEquals(context.World, host.runtime.World)
                || !ReferenceEquals(context.Process, host.runtime.Process))
            { throw new InvalidOperationException("Technology editing requires its idle owning gameplay graph"); }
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
                    int advance = ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "advance")).Value;
                    bool all = ((CommandValue.Boolean)CommandDescriptor.Value(request.Arguments, "all")).Value;
                    var operation = host.TechnologyEditor().Begin(civilization, advance, all, TechnologyCall(context.Correlation));
                    if (operation is null)
                    { return new(CommandStatus.Rejected, Code: "edit_unavailable"); }
                    child = new(operation, host.scenarioRecipient, host.presentation.Intelligence);
                }
                return child.Resume(context, input);
            }
            catch { faulted = true; child?.Dispose(); context.Publish(); throw; }
            finally { host.current = null; }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
