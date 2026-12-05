using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>P10 media identity for one accepted, private spaceship launch.
/// Reading or playing this presentation cannot complete the game operation.</summary>
public sealed record LaunchPresentation(ClientIdentity Observer, CommandCorrelation Command,
    InteractionId Interaction, CivilizationSlot Civilization)
{
    public bool NativeContent { get; init; }
    public ResolvedResource? NativeVideo { get; init; }
    public string? Diagnostic { get; init; }
}

public sealed partial class SessionRuntime
{
    internal LaunchPresentation? ReadLaunch(IPlayerClient player, CommandId command, InteractionId interaction, ResolvedPack? pack)
    {
        var identity = player.Identity;
        if (ContentEditing || identity.Observer.Value != World.Multiplayer.LocalHuman
            || player.Result(command) is not { Status: CommandStatus.AwaitingInteraction, Interaction: { } visible } update
            || visible.Id != interaction || visible.Recipient != identity.Participant || visible.Observer != identity.Observer
            || visible.Spec.SpaceshipLaunch is not { } civilization
            || !state.Commands.TryGetValue(command.Value, out var record) || record.Update.Correlation != update.Correlation
            || record.Continuation is null)
        { return null; }
        const string id = "spaceship.launch-video";
        var resource = pack?.Resources.FirstOrDefault(r => r.Id == id);
        return new(identity, update.Correlation, interaction, civilization)
        {
            NativeContent = pack is not null,
            NativeVideo = resource?.Kind == ResourceKind.Video ? resource : null,
            Diagnostic = resource is not null && resource.Kind != ResourceKind.Video ? "Launch resource is not a video." : null
        };
    }
}
public sealed partial class SinglePlayerGame
{
    public LaunchPresentation? ReadLaunch(CommandId command, InteractionId interaction)
    {
        CheckAlive();
        return !session.Initialized || session.Stopped ? null : runtime.ReadLaunch(Player, command, interaction, nativeScenario?.Profile.Pack);
    }
}
public sealed partial class HotseatGame
{
    public LaunchPresentation? ReadLaunch(CommandId command, InteractionId interaction)
    {
        CheckAlive();
        return closed || !session.Initialized || session.Stopped || Player is null || temporaryAccess
            || PendingAccess is not null || PendingHandoff is not null || passwordChange is not null
            ? null : runtime.ReadLaunch(Player, command, interaction, nativeScenario?.Profile.Pack);
    }
}
