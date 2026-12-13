using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

internal sealed record PendingForeignCommand(CommandActor Actor, CommandRequest Request, CommandDescriptor Descriptor,
    CommandUpdate Update, OperationInput? Input, ForeignMinisterOperationState? Foreign);

public abstract partial class LocalGameplaySession
{
    internal static CommandDescriptor ForeignDescriptor { get; } = new(1, Foreign,
        "View foreign reports, set attitudes and contact a known civilization.", AccessClass.Player, new([]), new([]));

    private ForeignContactOperation ForeignContact(int actor, int target, string call) => new(actor, target,
        new(runtime.World, () => Gameplay.Lifecycle.Events), Gameplay.Diplomacy.Audience, scenarioRecipient, presentation.Intelligence, call);
    private ForeignMinisterOperation RestoreForeignOperation(ForeignMinisterOperationState saved, int actor) =>
        ForeignMinisterOperation.Restore(Gameplay.Research.Reports, (target, call) => ForeignContact(actor, target, call),
            child => ForeignContactOperation.Restore(new(runtime.World, () => Gameplay.Lifecycle.Events),
                Gameplay.Diplomacy.Audience, scenarioRecipient, presentation.Intelligence, child), saved);
    private IContinuation ForeignCommand(ForeignMinisterOperationState? saved = null, int actor = 0) => new Scoped(this,
        context => PlayerAdmission(context.Actor), context => new PlayerActionTail(
            new ForeignMinisterOperation(Gameplay.Research.Reports, (target, call) => ForeignContact(context.Actor.Civilization.Value, target, call)), hall, Reports),
        true, saved is null ? null : new PlayerActionTail(RestoreForeignOperation(saved, actor), hall, Reports));
    private ForeignMinisterOperation? RetainedForeign(IContinuation value) => !disposed && current is null
        && value is Scoped scoped && scoped.RetainedChild(this, playerInput: true) is PlayerActionTail tail
        && tail.RetainedAction is ForeignMinisterOperation { CanCapture: true } foreign ? foreign : null;
    internal bool CanCaptureForeign(IContinuation value) => RetainedForeign(value) is not null;
    internal ForeignMinisterOperationState CaptureForeign(IContinuation value) => RetainedForeign(value)?.Capture()
        ?? throw new InvalidOperationException("Foreign report belongs to another owner or boundary");
    internal IContinuation RestoreForeign(ForeignMinisterOperationState saved, int actor) => ForeignCommand(saved, actor);
}

public sealed partial class SessionRuntime
{
    private CommandRecord? PendingForeignRecord()
    {
        var pending = state.Commands.Values.Where(c => c.Scenario is null && !c.Update.Status.Terminal()).ToArray();
        return pending.Length == 1 && pending[0].Request.Name == LocalGameplaySession.Foreign ? pending[0] : null;
    }
    private bool CanCaptureForeignCommand(CommandRecord record)
    {
        if (record.Continuation is not null && state.LocalGameplay?.CanCaptureForeign(record.Continuation) != true)
        { return false; }
        var ready = state.Ready.Where(w => w.Command == record.Update.Correlation.Command).ToArray();
        if (ready.Length > 1 || state.Ready.Any(w => w.Command != record.Update.Correlation.Command))
        { return false; }
        try
        {
            NativeScenarioOwnerStateCodec.ValidateForeignCommand(ForeignCommand(record, ready.SingleOrDefault()?.Input));
            return true;
        }
        catch (ArgumentException) { return false; }
        catch (InvalidDataException) { return false; }
    }
    private PendingForeignCommand ForeignCommand(CommandRecord record, OperationInput? input) => new(record.Actor, record.Request,
        record.Definition.Descriptor, Snapshot(record), input, record.Continuation is null ? null : state.LocalGameplay!.CaptureForeign(record.Continuation));
    private PendingForeignCommand? CaptureForeignCommand() => PendingForeignRecord() is { } record
        ? ForeignCommand(record, state.Ready.SingleOrDefault(w => w.Command == record.Update.Correlation.Command)?.Input) : null;
    private CommandRecord RestoreForeignCommand(PendingForeignCommand saved)
    {
        if (!state.Definitions.TryGetValue(saved.Request.Name, out var definition) || definition.Descriptor != saved.Descriptor)
        { throw new InvalidDataException("Foreign report descriptor changed"); }
        var record = new CommandRecord(saved.Actor, saved.Request, definition, saved.Update)
        { Continuation = saved.Foreign is { } foreign ? state.LocalGameplay!.RestoreForeign(foreign, saved.Actor.Civilization.Value) : null };
        // The pending update is decoded independently from its continuation.
        if (saved.Foreign is { } report && saved.Update.Interaction is { } pending)
        {
            ForeignDisplay.Pending(pending.Spec, report);
            if (report.Meeting?.Audience?.Audience.Conversation is { } conversation)
            {
                AudienceDisplay.Restore(pending.Spec, World, Process.Rules, conversation);
            }
        }
        record.Effects.AddRange(saved.Update.Committed);
        return record;
    }
}
