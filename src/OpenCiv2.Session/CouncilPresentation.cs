using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Private retained P09 chapters for exactly one current interaction.
/// Reading this snapshot never prepares advice or selects another response.</summary>
public sealed record CouncilPresentation(ClientIdentity Observer, CommandCorrelation Command, InteractionId Interaction,
    OwnedList<CouncilChapter> Chapters);

public sealed partial class CouncilOperation
{
    internal OwnedList<CouncilChapter>? ReadChapters(InteractionSpec expected) => CanCapture && window == expected ? Chapters : null;
}
public sealed partial class HumanTurnNoticesOperation
{
    internal OwnedList<CouncilChapter>? ReadChapters(InteractionSpec expected) => CanCapture
        ? (councilOperation as CouncilOperation)?.ReadChapters(expected) : null;
}
public sealed partial class SinglePlayerRoundHost
{
    internal OwnedList<CouncilChapter>? ReadCouncil(IContinuation value, InteractionSpec expected) => OwnsEventSegment(value)
        ? (child as HumanTurnNoticesOperation)?.ReadChapters(expected) : null;
}
public sealed partial class HotseatRoundHost
{
    internal OwnedList<CouncilChapter>? ReadCouncil(IContinuation value, InteractionSpec expected) => OwnsEventSegment(value)
        ? (child as HumanTurnNoticesOperation)?.ReadChapters(expected) : null;
}
public abstract partial class LocalGameplaySession
{
    internal OwnedList<CouncilChapter>? ReadCouncil(IContinuation value, InteractionSpec expected) => disposed || current is not null ? null
        : RetainedCouncil(value)?.ReadChapters(expected) ?? ReadRoundCouncil(value, expected);
    internal virtual OwnedList<CouncilChapter>? ReadRoundCouncil(IContinuation value, InteractionSpec expected) => null;
}
public sealed partial class SinglePlayerSession
{
    internal override OwnedList<CouncilChapter>? ReadRoundCouncil(IContinuation value, InteractionSpec expected) =>
        value is Scoped scoped && scoped.RetainedChild(this) is { } child ? rounds.ReadCouncil(child, expected) : null;
}
public sealed partial class HotseatSession
{
    internal override OwnedList<CouncilChapter>? ReadRoundCouncil(IContinuation value, InteractionSpec expected) =>
        value is Scoped scoped && scoped.RetainedChild(this) is RoundStep step && step.RetainedChild(this) is { } child
            ? rounds.ReadCouncil(child, expected) : null;
}
public sealed partial class SessionRuntime
{
    internal CouncilPresentation? ReadCouncil(IPlayerClient player, CommandId command, InteractionId interaction)
    {
        var identity = player.Identity; // Check the live lease before exposing private content.
        if (ContentEditing || identity.Observer.Value != World.Multiplayer.LocalHuman
            || player.Result(command) is not { Status: CommandStatus.AwaitingInteraction, Interaction: { } visible } update
            || visible.Id != interaction || visible.Recipient != identity.Participant || visible.Observer != identity.Observer
            || !state.Commands.TryGetValue(command.Value, out var record) || record.Update.Correlation != update.Correlation
            || record.Continuation is not { } continuation)
        { return null; }
        return state.LocalGameplay?.ReadCouncil(continuation, visible.Spec) is { } chapters
            ? new(identity, update.Correlation, interaction, chapters) : null;
    }
}
public sealed partial class SinglePlayerGame
{
    public CouncilPresentation? ReadCouncil(CommandId command, InteractionId interaction)
    {
        CheckAlive();
        return !session.Initialized || session.Stopped ? null : runtime.ReadCouncil(Player, command, interaction);
    }
}
public sealed partial class HotseatGame
{
    public CouncilPresentation? ReadCouncil(CommandId command, InteractionId interaction)
    {
        CheckAlive();
        return closed || !session.Initialized || session.Stopped || Player is null || temporaryAccess
            || PendingAccess is not null || PendingHandoff is not null || passwordChange is not null
            ? null : runtime.ReadCouncil(Player, command, interaction);
    }
}
