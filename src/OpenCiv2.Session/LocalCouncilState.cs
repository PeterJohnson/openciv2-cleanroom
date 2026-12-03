using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

internal sealed record PendingCouncilCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, CouncilOperationState? Council);

public abstract partial class LocalGameplaySession
{
    internal static CommandDescriptor CouncilDescriptor { get; } = new(1, Council,
        "Consult the High Council using the selected authored advice when available.", AccessClass.Player, new([]), new([]));

    private IContinuation CouncilCommand(CouncilOperationState? saved = null) => new Scoped(this,
        context => PlayerAdmission(context.Actor), context => new PlayerActionTail(
            Gameplay.BeginCouncil(context.Actor.Civilization.Value, context.Actor.Participant), hall, Reports),
        true, saved is null ? null : new PlayerActionTail(Gameplay.RestoreCouncil(runtime.World, saved), hall, Reports));
    private CouncilOperation? RetainedCouncil(IContinuation value) => !disposed && current is null
        && value is Scoped scoped && scoped.RetainedChild(this, playerInput: true) is PlayerActionTail tail
        && tail.RetainedAction is CouncilOperation { CanCapture: true } council ? council : null;
    internal bool CanCaptureCouncil(IContinuation value) => RetainedCouncil(value) is not null;
    internal CouncilOperationState CaptureCouncil(IContinuation value) => RetainedCouncil(value)?.Capture()
        ?? throw new InvalidOperationException("Council report belongs to another owner or boundary");
    internal IContinuation RestoreCouncil(CouncilOperationState saved) => CouncilCommand(saved);
}

public sealed partial class SessionRuntime
{
    internal bool CloseExpiredCouncil()
    {
        state.RequireActive();
        if (World.PlayerPhaseActive || PendingCouncilRecord() is not { Update.Interaction: not null, Continuation: { } continuation } record
            || record.Actor.Civilization.Value != World.Multiplayer.LocalHuman
            || state.LocalGameplay?.CanCaptureCouncil(continuation) != true)
        { return false; }
        // Only withdraw an unanswered explicit council. An accepted reply keeps its
        // queue position; the host checks again after that reply has resumed.
        return CancelCommand(record.Update.Correlation.Command).Accepted;
    }
    private CommandRecord? PendingCouncilRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == LocalGameplaySession.Council ? pending[0] : null;
    }
    private bool CanCaptureCouncilCommand(CommandRecord record)
    {
        if (record.Continuation is not null && state.LocalGameplay?.CanCaptureCouncil(record.Continuation) != true)
        { return false; }
        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (ready.Length > 1 || state.Ready.Any(w => w.Command != record.Update.Correlation.Command))
        { return false; }
        try
        {
            NativeScenarioOwnerStateCodec.ValidateCouncilCommand(CouncilCommand(record, ready.SingleOrDefault()?.Input));
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (InvalidDataException) { return false; }
    }
    private PendingCouncilCommand CouncilCommand(CommandRecord record, OperationInput? input) => new(record.Actor, record.Request,
        record.Definition.Descriptor, Snapshot(record), input, record.Continuation is null ? null : state.LocalGameplay!.CaptureCouncil(record.Continuation));
    private PendingCouncilCommand? CaptureCouncilCommand() => PendingCouncilRecord() is { } record
        ? CouncilCommand(record, state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input) : null;
    private CommandRecord RestoreCouncilCommand(PendingCouncilCommand saved)
    {
        if (!state.Definitions.TryGetValue(saved.Request.Name, out var definition) || definition.Descriptor != saved.Descriptor)
        { throw new InvalidDataException("Council report descriptor changed"); }
        var record = new CommandRecord(saved.Actor, saved.Request, definition, saved.Update)
        { Continuation = saved.Council is { } council ? state.LocalGameplay!.RestoreCouncil(council) : null };
        record.Effects.AddRange(saved.Update.Committed);
        return record;
    }
}
