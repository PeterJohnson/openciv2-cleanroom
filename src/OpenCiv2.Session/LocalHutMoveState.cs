using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

internal sealed record PendingHutMoveCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, PlayerHutMoveState Move);

public abstract partial class LocalGameplaySession
{
    private readonly Func<Func<OperationContext>, PlayerMovementBinding> movementBinding;
    private PlayerMovementCommands.Operation? RetainedHutMove(IContinuation value) => !disposed && current is null
        && value is Scoped scoped && scoped.RetainedChild(this, playerInput: true) is PlayerMovementCommands.Operation { CanCaptureHut: true } move ? move : null;
    internal bool CanCaptureHutMove(IContinuation value) => RetainedHutMove(value) is not null;
    internal PlayerHutMoveState CaptureHutMove(IContinuation value) => RetainedHutMove(value)?.CaptureHut()
        ?? throw new InvalidOperationException("Movement is not at a supported hut grant boundary");
    internal IContinuation RestoreHutMove(CommandRequest request, PlayerHutMoveState saved) => new Scoped(this,
        context => PlayerAdmission(context.Actor), _ => throw new InvalidOperationException("Accepted movement cannot restart"), true,
        PlayerMovementCommands.Operation.RestoreHut(request, movementBinding, saved));
}

public sealed partial class SessionRuntime
{
    internal bool HasPendingHutMove => PendingHutMoveRecord() is not null;
    private CommandRecord? PendingHutMoveRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == PlayerMovementCommands.Move ? pending[0] : null;
    }
    private bool CanCaptureHutMoveCommand(CommandRecord record)
    {
        if (record.Continuation is null || state.LocalGameplay?.CanCaptureHutMove(record.Continuation) != true)
        {
            return false;
        }

        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (ready.Length > 1 || state.Ready.Any(w => w.Command != record.Update.Correlation.Command))
        {
            return false;
        }

        try
        { NativeScenarioOwnerStateCodec.ValidateHutMoveCommand(HutMoveCommand(record, ready.SingleOrDefault()?.Input)); return true; }
        catch (ArgumentException) { return false; }
        catch (InvalidDataException) { return false; }
    }
    private PendingHutMoveCommand HutMoveCommand(CommandRecord record, OperationInput? input) => new(record.Actor, record.Request,
        record.Definition.Descriptor, Snapshot(record), input, state.LocalGameplay!.CaptureHutMove(record.Continuation!));
    private PendingHutMoveCommand? CaptureHutMoveCommand() => PendingHutMoveRecord() is { } record
        ? HutMoveCommand(record, state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input) : null;
    private CommandRecord RestoreHutMoveCommand(PendingHutMoveCommand saved)
    {
        if (!state.Definitions.TryGetValue(saved.Request.Name, out var definition) || definition.Descriptor != saved.Descriptor)
        { throw new InvalidDataException("Movement command descriptor changed"); }
        var record = new CommandRecord(saved.Actor, saved.Request, definition, saved.Update)
        { Continuation = state.LocalGameplay!.RestoreHutMove(saved.Request, saved.Move) };
        record.Effects.AddRange(saved.Update.Committed);
        return record;
    }
}
