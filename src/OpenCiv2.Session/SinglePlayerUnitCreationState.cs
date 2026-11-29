using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    private CommandRecord? PendingUnitCreationRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == EditorUnitCreation ? pending[0] : null;
    }
    private bool CanCaptureUnitCreationCommand(CommandRecord record)
    {
        if (record.Continuation is not null && state.SinglePlayer?.CanCaptureUnitCreation(record.Continuation) != true)
        { return false; }
        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (ready.Length > 1 || state.Ready.Any(w => w.Command != record.Update.Correlation.Command))
        { return false; }
        try
        {
            var saved = UnitCreationCommand(record, ready.SingleOrDefault()?.Input);
            NativeScenarioOwnerStateCodec.ValidateUnitCreationCommand(saved);
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (InvalidDataException) { return false; }
    }
    private PendingUnitCreationCommand UnitCreationCommand(CommandRecord record, OperationInput? input) =>
        new(record.Actor, record.Request, record.Definition.Descriptor, Snapshot(record), input,
            record.Continuation is null ? null : state.SinglePlayer!.CaptureUnitCreation(record.Continuation));
    private PendingUnitCreationCommand? CaptureUnitCreationCommand() => PendingUnitCreationRecord() is { } record
        ? UnitCreationCommand(record, state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input) : null;
}
