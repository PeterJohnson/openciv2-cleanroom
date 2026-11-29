using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    private CommandRecord? PendingResearchCompletionRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == EditorResearchCompletion ? pending[0] : null;
    }
    private bool CanCaptureResearchCompletionCommand(CommandRecord record)
    {
        if (record.Continuation is not null && state.SinglePlayer?.CanCaptureResearchCompletion(record.Continuation) != true)
        { return false; }
        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (ready.Length > 1 || state.Ready.Any(w => w.Command != record.Update.Correlation.Command))
        { return false; }
        try
        {
            var saved = ResearchCompletionCommand(record, ready.SingleOrDefault()?.Input);
            NativeScenarioOwnerStateCodec.ValidateResearchCompletionCommand(saved);
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (InvalidDataException) { return false; }
    }
    private PendingResearchCompletionCommand ResearchCompletionCommand(CommandRecord record, OperationInput? input) =>
        new(record.Actor, record.Request, record.Definition.Descriptor, Snapshot(record), input,
            record.Continuation is null ? null : state.SinglePlayer!.CaptureResearchCompletion(record.Continuation));
    private PendingResearchCompletionCommand? CaptureResearchCompletionCommand() => PendingResearchCompletionRecord() is { } record
        ? ResearchCompletionCommand(record, state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input) : null;
}
