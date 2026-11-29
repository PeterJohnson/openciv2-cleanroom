using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    private CommandRecord? PendingResearchChoiceRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == EditorResearchChoice ? pending[0] : null;
    }
    private bool CanCaptureResearchChoiceCommand(CommandRecord record)
    {
        if (record.Continuation is not null && state.SinglePlayer?.CanCaptureResearchChoice(record.Continuation) != true)
        { return false; }
        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (ready.Length > 1 || state.Ready.Any(w => w.Command != record.Update.Correlation.Command))
        { return false; }
        try
        {
            var saved = ResearchChoiceCommand(record, ready.SingleOrDefault()?.Input);
            NativeScenarioOwnerStateCodec.ValidateResearchChoiceCommand(saved);
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (InvalidDataException) { return false; }
    }
    private PendingResearchChoiceCommand ResearchChoiceCommand(CommandRecord record, OperationInput? input) =>
        new(record.Actor, record.Request, record.Definition.Descriptor, Snapshot(record), input,
            record.Continuation is null ? null : state.SinglePlayer!.CaptureResearchChoice(record.Continuation));
    private PendingResearchChoiceCommand? CaptureResearchChoiceCommand() => PendingResearchChoiceRecord() is { } record
        ? ResearchChoiceCommand(record, state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input) : null;
}
