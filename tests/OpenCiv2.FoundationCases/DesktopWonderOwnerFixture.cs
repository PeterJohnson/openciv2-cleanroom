using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>C06/P10 authored end-turn fixture with the real production parent and desktop presentation binding.</summary>
    public static void WithDesktopWonderOwner(
        Func<SessionRuntime, Func<OperationContext>, Func<int, ParticipantId>, Func<SinglePlayerGameplay>, SinglePlayerSessionPresentation> present,
        Action<SinglePlayerGame, SessionRuntime> run)
    {
        using var f = new GeneratedOwnerFixture(4);
        f.Services = f.Services with { Present = present };
        using var game = f.Start()!;
        OwnedCommand(game, SinglePlayerSession.Advance);
        var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        var founded = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
        Equal(CommandStatus.Completed, founded.Status);
        var runtime = f.Loaded!;
        var city = game.Player.OwnCities().Records.First();
        ref var record = ref runtime.World.Entities.Cities.Storage[city.Slot.Value];
        record.Production = -39; record.ShieldBox = 30000;
        runtime.World.Globals.GameOptions.WonderMovies = true;
        runtime.World.Globals.WonderCity[0] = -1;
        run(game, runtime);
    }
}
