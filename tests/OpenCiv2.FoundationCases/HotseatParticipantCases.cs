using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void HotseatOwnerParticipantLifetime()
    {
        foreach (bool kill in new[] { false, true })
        {
            using var f = new HotseatOwnerFixture(); var game = f.Start()!;
            PumpHotseatOwner(game, () => game.CanSave);
            var first = game.Player!.Identity.Participant;
            Equal(true, game.HasHumanParticipant(first)); Equal(false, game.HasHumanParticipant(new(999)));
            _ = game.Player.Submit(new(LocalGameplaySession.EndTurn, new([])));
            PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 2);
            var second = game.Player!.Identity.Participant;
            Equal(CivilizationSet.Only(2), f.Runtime.World.Globals.HumanPlayers);
            Equal(true, game.HasHumanParticipant(first)); Equal(true, game.HasHumanParticipant(second));
            f.Runtime.World.Multiplayer.Saved.KillOnRetirement = kill;
            _ = game.Player.Submit(new(LocalGameplaySession.Quit, new([])));
            PumpHotseatOwner(game, () => game.Decision?.Interaction is not null);
            Equal(true, game.Player.Reply(game.Decision!.Interaction!.Id, 1).Accepted);
            PumpHotseatOwner(game, () => game.CanSave && game.Player!.Identity.Observer.Value == 1);
            Equal(false, game.HasHumanParticipant(second));
            Equal(!kill, f.Runtime.World.Globals.CivsAlive.Contains(2));
            Equal(true, game.HasHumanParticipant(first));
            game.RequestStop(); Equal(false, game.HasHumanParticipant(first));
        }
    }
}
