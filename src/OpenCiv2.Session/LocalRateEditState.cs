using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

internal sealed record PendingRateEditCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, CivilizationRateDecisionState? Rates);

public abstract partial class LocalGameplaySession
{
    internal static CommandDescriptor RateEditDescriptor { get; } = new(1, EditRates,
        "Preview and edit civilization rates with balancing and holds.", AccessClass.Player,
        new([]), new([new("tax"), new("science"), new("luxury")]));

    private IContinuation RateEditCommand(CivilizationRateDecisionState? saved = null) => new Scoped(this,
        context => PlayerAdmission(context.Actor), _ => new PlayerActionTail(new CivilizationRateDecision(editorPreferences, editorRateChoices), hall, Reports),
        true, saved is null ? null : new PlayerActionTail(CivilizationRateDecision.Restore(editorPreferences, editorRateChoices, saved), hall, Reports));
    private CivilizationRateDecision? RetainedRates(IContinuation value) => !disposed && current is null
        && value is Scoped scoped && scoped.RetainedChild(this, playerInput: true) is PlayerActionTail tail
        && tail.RetainedAction is CivilizationRateDecision { CanCapture: true } rates ? rates : null;
    internal bool CanCaptureRateEdit(IContinuation value) => RetainedRates(value) is not null;
    internal CivilizationRateDecisionState CaptureRateEdit(IContinuation value) => RetainedRates(value)?.Capture()
        ?? throw new InvalidOperationException("Rate edit belongs to another owner or boundary");
    internal IContinuation RestoreRateEdit(CivilizationRateDecisionState saved) => RateEditCommand(saved);
}

public sealed partial class SessionRuntime
{
    private CommandRecord? PendingRateEditRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == LocalGameplaySession.EditRates ? pending[0] : null;
    }
    private bool CanCaptureRateEditCommand(CommandRecord record)
    {
        if (record.Continuation is not null && state.LocalGameplay?.CanCaptureRateEdit(record.Continuation) != true)
        { return false; }
        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (ready.Length > 1 || state.Ready.Any(w => w.Command != record.Update.Correlation.Command))
        { return false; }
        try
        {
            NativeScenarioOwnerStateCodec.ValidateRateEditCommand(RateEditCommand(record, ready.SingleOrDefault()?.Input));
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (InvalidDataException) { return false; }
    }
    private PendingRateEditCommand RateEditCommand(CommandRecord record, OperationInput? input) => new(record.Actor, record.Request,
        record.Definition.Descriptor, Snapshot(record), input, record.Continuation is null ? null : state.LocalGameplay!.CaptureRateEdit(record.Continuation));
    private PendingRateEditCommand? CaptureRateEditCommand() => PendingRateEditRecord() is { } record
        ? RateEditCommand(record, state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input) : null;
    private CommandRecord RestoreRateEditCommand(PendingRateEditCommand saved)
    {
        if (!state.Definitions.TryGetValue(saved.Request.Name, out var definition) || definition.Descriptor != saved.Descriptor)
        { throw new InvalidDataException("Rate edit descriptor changed"); }
        var record = new CommandRecord(saved.Actor, saved.Request, definition, saved.Update)
        { Continuation = saved.Rates is { } rates ? state.LocalGameplay!.RestoreRateEdit(rates) : null };
        RateDisplay.Restore(saved.Update.Interaction?.Spec, saved.Rates, state.Process.Rules.Definitions);
        record.Effects.AddRange(saved.Update.Committed);
        return record;
    }
}
