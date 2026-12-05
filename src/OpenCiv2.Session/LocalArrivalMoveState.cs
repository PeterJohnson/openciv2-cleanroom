using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

internal sealed record PendingArrivalMoveCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, PlayerArrivalMoveState Move);

public abstract partial class LocalGameplaySession
{
    private readonly Func<Func<OperationContext>, PlayerMovementBinding> movementBinding;
    private PlayerMovementCommands.Operation? RetainedArrivalMove(IContinuation value) => !disposed && current is null
        && value is Scoped scoped && scoped.RetainedChild(this, playerInput: true) is PlayerMovementCommands.Operation { CanCaptureArrival: true } move ? move : null;
    internal bool CanCaptureArrivalMove(IContinuation value) => RetainedArrivalMove(value) is not null;
    internal PlayerArrivalMoveState CaptureArrivalMove(IContinuation value) => RetainedArrivalMove(value)?.CaptureArrival()
        ?? throw new InvalidOperationException("Movement is not at a supported arrival boundary");
    internal IContinuation RestoreArrivalMove(CommandRequest request, PlayerArrivalMoveState saved) => new Scoped(this,
        context => PlayerAdmission(context.Actor), _ => throw new InvalidOperationException("Accepted movement cannot restart"), true,
        PlayerMovementCommands.Operation.RestoreArrival(request, movementBinding, saved));
}

public sealed partial class SessionRuntime
{
    internal bool CanCaptureScenarioArrivalBoundary => PendingArrivalMoveRecord() is not { } pending
        || CanCaptureArrivalMoveCommand(pending) && state.LocalGameplay!.CaptureArrivalMove(pending.Continuation!).Movement.Finish.Capture is not null;
    private CommandRecord? PendingArrivalMoveRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == PlayerMovementCommands.Move ? pending[0] : null;
    }
    private bool CanCaptureArrivalMoveCommand(CommandRecord record)
    {
        if (record.Continuation is null || state.LocalGameplay?.CanCaptureArrivalMove(record.Continuation) != true)
        {
            return false;
        }

        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (ready.Length > 1 || state.Ready.Any(w => w.Command != record.Update.Correlation.Command))
        {
            return false;
        }

        try
        { NativeScenarioOwnerStateCodec.ValidateArrivalMoveCommand(ArrivalMoveCommand(record, ready.SingleOrDefault()?.Input)); return true; }
        catch (ArgumentException) { return false; }
        catch (InvalidDataException) { return false; }
    }
    private PendingArrivalMoveCommand ArrivalMoveCommand(CommandRecord record, OperationInput? input) => new(record.Actor, record.Request,
        record.Definition.Descriptor, Snapshot(record), input, state.LocalGameplay!.CaptureArrivalMove(record.Continuation!));
    private PendingArrivalMoveCommand? CaptureArrivalMoveCommand() => PendingArrivalMoveRecord() is { } record
        ? ArrivalMoveCommand(record, state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input) : null;
    private CommandRecord RestoreArrivalMoveCommand(PendingArrivalMoveCommand saved)
    {
        if (!state.Definitions.TryGetValue(saved.Request.Name, out var definition) || definition.Descriptor != saved.Descriptor)
        { throw new InvalidDataException("Movement command descriptor changed"); }
        var record = new CommandRecord(saved.Actor, saved.Request, definition, saved.Update)
        { Continuation = state.LocalGameplay!.RestoreArrivalMove(saved.Request, saved.Move) };
        record.Effects.AddRange(saved.Update.Committed);
        return record;
    }
}
