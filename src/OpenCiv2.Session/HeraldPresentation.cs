using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>P07/P10 private audience context. This read-only view of V05's retained
/// meeting never evaluates diplomacy, publishes science caches or answers a choice.</summary>
public sealed record HeraldPresentation(ClientIdentity Observer, CommandCorrelation Command, InteractionId Interaction,
    CivilizationSlot Counterpart, int Tribe, string Caption);

public sealed partial class SessionRuntime
{
    internal HeraldPresentation? ReadHerald(IPlayerClient player, CommandId command, InteractionId interaction, bool alwaysAnimate = false)
    {
        var identity = player.Identity;
        var meeting = World.Diplomacy;
        if (ContentEditing || identity.Observer.Value != World.Multiplayer.LocalHuman
            || !World.Globals.GameOptions.Diplomacy || !alwaysAnimate && !World.Globals.GameOptions.Heralds
            || !meeting.AiMeetingActive || !meeting.MeetingActive || meeting.SelectedPair is not { } pair
            || pair.To != identity.Observer.Value || pair.From is < 0 or >= EntityLimits.Civilizations
            || pair.From == pair.To || !World.Globals.CivsAlive.Contains(pair.From)
            || player.Result(command) is not { Status: CommandStatus.AwaitingInteraction, Interaction: { } visible } update
            || visible.Id != interaction || visible.Recipient != identity.Participant || visible.Observer != identity.Observer
            || !state.Commands.TryGetValue(command.Value, out var record) || record.Update.Correlation != update.Correlation
            || record.Continuation is null)
        { return null; }
        int tribe = World.Civilizations[pair.From].Tribe;
        if (tribe is < 0 or >= 21)
        {
            return null;
        }

        string caption = CivilizationText.Title(World, Process.Rules, pair.From) + " "
            + CivilizationText.Leader(World, Process.Rules, pair.From) + " of the "
            + CivilizationText.Plural(World, Process.Rules, pair.From);
        return new(identity, update.Correlation, interaction, new((byte)pair.From), tribe, caption);
    }
}
public sealed partial class SinglePlayerGame
{
    public HeraldPresentation? ReadHerald(CommandId command, InteractionId interaction, bool alwaysAnimate = false)
    {
        CheckAlive();
        return !session.Initialized || session.Stopped ? null : runtime.ReadHerald(Player, command, interaction, alwaysAnimate);
    }
}
public sealed partial class HotseatGame
{
    public HeraldPresentation? ReadHerald(CommandId command, InteractionId interaction, bool alwaysAnimate = false)
    {
        CheckAlive();
        return closed || !session.Initialized || session.Stopped || Player is null || temporaryAccess
            || PendingAccess is not null || PendingHandoff is not null || passwordChange is not null
            ? null : runtime.ReadHerald(Player, command, interaction, alwaysAnimate);
    }
}
