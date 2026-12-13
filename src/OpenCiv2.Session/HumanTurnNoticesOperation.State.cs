using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed record HumanTurnNoticesOperationState(HumanTurnNoticeState Notice, InteractionSpec Prompt,
    CouncilOperationState? Council, string CouncilFailure);

public sealed partial class HumanTurnNoticesOperation
{
    public bool CanCapture => !disposed && !advancing && !faulted && completed is null && pending is not null && operation.Pending == pending && operation.CanCapture
        && (councilOperation is CouncilOperation { CanCapture: true } || councilOperation is null && window is not null);
    public HumanTurnNoticesOperationState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Turn notices have no pending checkpoint boundary"); }
        var child = (councilOperation as CouncilOperation)?.Capture();
        var saved = new HumanTurnNoticesOperationState(operation.Capture(), child?.Prompt ?? window!, child, councilFailure);
        ValidateState(saved);
        return saved;
    }
    public static HumanTurnNoticesOperation Restore(HumanTurnNotices notices, Func<int, ParticipantId> recipient,
        Func<int, IContinuation>? council, Func<CouncilOperationState, CouncilOperation> restoreCouncil,
        HumanTurnNoticesOperationState saved)
    {
        ValidateState(saved);
        if (recipient(saved.Notice.Owner) != saved.Prompt.Recipient)
        { throw new InvalidDataException("Turn notice recipient changed"); }
        var child = saved.Council is { } retained ? restoreCouncil(retained) : null;
        return new(notices.Restore(saved.Notice), recipient, council)
        {
            pending = saved.Notice.Pending,
            window = child is null ? saved.Prompt : null,
            councilOperation = child,
            councilEntered = saved.Notice.Pending is HumanTurnNotice.Council,
            councilFailure = saved.CouncilFailure
        };
    }
    public static void ValidateState(HumanTurnNoticesOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        HumanTurnNotices.ValidateState(saved.Notice);
        if (saved.CouncilFailure is null || saved.CouncilFailure.Length != 0 && saved.Notice.Pending is not HumanTurnNotice.Tutorial
            || saved.Prompt is not
            {
                Deadline: null, DefaultChoice: null, Cancellable: true,
                PowerHistory: null, CityReport: null, TextInput: null
            } prompt || prompt.Recipient is not { Value: > 0 }
            || prompt.Prompt is null || prompt.Choices is null || prompt.Options is null)
        { throw new InvalidDataException("Invalid turn notice checkpoint prompt"); }
        if (prompt.Target is not null)
        {
            // Older checkpoints have neither the article link nor the illustrated option.
            if (saved.Council is not null || saved.Notice.Pending is not HumanTurnNotice.Tutorial hint)
            { throw new InvalidDataException("Unexpected turn notice subject"); }
            var (subject, option) = Guide(hint.Kind);
            if (prompt.Target != subject.Target() || prompt.Choices is not [0] || prompt.Options is not [var choice] || choice != option)
            { throw new InvalidDataException("Invalid turn guide subject or response"); }
            return;
        }
        if (saved.Council is { } child)
        {
            CouncilOperation.ValidateState(child);
            if (saved.Notice.Pending is not HumanTurnNotice.Council || child.Actor != saved.Notice.Owner
                || child.Prompt != prompt || saved.CouncilFailure.Length != 0)
            { throw new InvalidDataException("Invalid retained turn council"); }
            return;
        }
        var choices = saved.Notice.Pending is HumanTurnNotice.CouncilInvitation ? new[] { 0, 1 } : new[] { 0 };
        var options = choices.Length == 2 ? new[] { new InteractionOption(0, "Consult council"), new InteractionOption(1, "Continue turn") }
            : new[] { new InteractionOption(0, "Continue") };
        if (!prompt.Choices.SequenceEqual(choices) || !prompt.Options.SequenceEqual(options))
        { throw new InvalidDataException("Invalid turn notice checkpoint choices"); }
    }
}
