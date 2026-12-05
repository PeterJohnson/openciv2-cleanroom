using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>P10 media identity for exactly one private, current V08 notice.
/// Reading or playing this presentation cannot complete the game operation.</summary>
public sealed record EndingPresentation(ClientIdentity Observer, CommandCorrelation Command,
    InteractionId Interaction, EndingKind Kind)
{
    public bool NativeContent { get; init; }
    public ResolvedResource? NativeVideo { get; init; }
    public string? Diagnostic { get; init; }
}

public sealed partial class SessionRuntime
{
    internal EndingPresentation? ReadEnding(IPlayerClient player, CommandId command, InteractionId interaction, ResolvedPack? pack)
    {
        var identity = player.Identity;
        if (ContentEditing || identity.Observer.Value != World.Multiplayer.LocalHuman
            || player.Result(command) is not { Status: CommandStatus.AwaitingInteraction, Interaction: { } visible } update
            || visible.Id != interaction || visible.Recipient != identity.Participant || visible.Observer != identity.Observer
            || visible.Spec.Ending is not { } kind || kind is not (EndingKind.Defeat or EndingKind.Arrival)
            || !state.Commands.TryGetValue(command.Value, out var record) || record.Update.Correlation != update.Correlation
            || record.Continuation is null)
        { return null; }
        string id = kind == EndingKind.Defeat ? "ending.defeat-video" : "ending.arrival-video";
        var resource = pack?.Resources.FirstOrDefault(r => r.Id == id);
        return new(identity, update.Correlation, interaction, kind)
        {
            NativeContent = pack is not null,
            NativeVideo = resource?.Kind == ResourceKind.Video ? resource : null,
            Diagnostic = resource is not null && resource.Kind != ResourceKind.Video ? "Ending resource is not a video." : null
        };
    }
}
public sealed partial class SinglePlayerGame
{
    public EndingPresentation? ReadEnding(CommandId command, InteractionId interaction)
    {
        CheckAlive();
        return !session.Initialized || session.Stopped ? null : runtime.ReadEnding(Player, command, interaction, nativeScenario?.Profile.Pack);
    }
}
public sealed partial class HotseatGame
{
    public EndingPresentation? ReadEnding(CommandId command, InteractionId interaction)
    {
        CheckAlive();
        return closed || !session.Initialized || session.Stopped || Player is null || temporaryAccess
            || PendingAccess is not null || PendingHandoff is not null || passwordChange is not null
            ? null : runtime.ReadEnding(Player, command, interaction, nativeScenario?.Profile.Pack);
    }
}
