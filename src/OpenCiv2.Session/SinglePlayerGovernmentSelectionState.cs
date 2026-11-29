using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    private CommandRecord? PendingGovernmentSelectionRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == EditorGovernmentSelection ? pending[0] : null;
    }
    private bool CanCaptureGovernmentSelectionCommand(CommandRecord record)
    {
        if (record.Continuation is not null && state.SinglePlayer?.CanCaptureGovernmentSelection(record.Continuation) != true)
        { return false; }
        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (ready.Length > 1 || state.Ready.Any(w => w.Command != record.Update.Correlation.Command))
        { return false; }
        try
        {
            var saved = GovernmentSelectionCommand(record, ready.SingleOrDefault()?.Input);
            NativeScenarioOwnerStateCodec.ValidateGovernmentSelectionCommand(saved);
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (InvalidDataException) { return false; }
    }
    private PendingGovernmentSelectionCommand GovernmentSelectionCommand(CommandRecord record, OperationInput? input) =>
        new(record.Actor, record.Request, record.Definition.Descriptor, Snapshot(record), input,
            record.Continuation is null ? null : state.SinglePlayer!.CaptureGovernmentSelection(record.Continuation));
    private PendingGovernmentSelectionCommand? CaptureGovernmentSelectionCommand() => PendingGovernmentSelectionRecord() is { } record
        ? GovernmentSelectionCommand(record, state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input) : null;
}
