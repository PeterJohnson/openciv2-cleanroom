using System.Numerics;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.Network;
using StateConversion = OpenCiv2.Formats.StateConversion;

namespace OpenCiv2.Session;

/// <summary>N01 §5. The browser has calendar state before a playable world exists.</summary>
public sealed class NetworkGameDetails
{
    private GlobalValues globals = new();
    private ScenarioParameters scenario = new();

    internal static GameAdvertisement Describe(GameAdvertisement basic, GameState world,
        int players, int width, int height)
    {
        var settings = world.Multiplayer.Saved;
        byte alive = StateConversion.EncodeCivilizations(world.Globals.CivsAlive);
        return basic with
        {
            Width = (short)width,
            Height = (short)height,
            Alive = alive != 0 ? alive : GameAdvertisement.Mask(world.Globals.NumEnemies + 2),
            Players = GameAdvertisement.Mask(players),
            Difficulty = (byte)world.Globals.Difficulty,
            Barbarians = world.Globals.BarbarianActivity,
            Timer = settings.TurnTimeLimit,
            Scenario = world.Scenario.Name,
            Flags = StateConversion.EncodeGameStatus(world.Globals.Status),
            FirstLaunch = world.Globals.FirstLaunchTurn,
            Increment = world.Scenario.YearIncrement,
            StartYear = world.Scenario.StartYear,
            Turn = world.Globals.Turn,
            Simultaneous = (short)(settings.Simultaneous ? 1 : 0),
            DoubleProduction = (short)(settings.DoubleProduction ? 1 : 0),
            DoubleMovement = (short)(settings.DoubleMovement ? 1 : 0)
        };
    }

    public string Display(GameAdvertisement game)
    {
        globals.Status = StateConversion.DecodeGameStatus(game.Flags);
        globals.FirstLaunchTurn = game.FirstLaunch;
        scenario.YearIncrement = game.Increment;
        scenario.StartYear = game.StartYear;
        globals.Difficulty = (Difficulty)game.Difficulty;
        int year = Calendar.Year(game.Turn, globals, scenario, GameplayContent.Builtin.Values.Calendar);
        string date = globals.Status.Scenario && scenario.YearIncrement < 0 ? $"Month {year}" :
            $"{Math.Abs((long)year)} {(year < 0 ? "BC" : "AD")}";
        string name = game.Scenario.Length == 0 ? "Standard game" : game.Scenario;
        if (name.Length > 25)
        { name = name[..21]; }
        int civilizations = BitOperations.PopCount((uint)(game.Alive & 0xfe));
        int count = BitOperations.PopCount((uint)game.Players);
        string players = game.Phase < 3 || count == 0 ? "Before start" : $"{count} players";
        string state = game.Open == 0 ? "Closed" : game.Selectable() ? "Open" : "Full";
        static string Component(int part) => part < 10 ? "0" + part : part.ToString();
        int seconds = game.Timer / 1000;
        string limit = game.Timer == 0 ? "Unlimited" : $"{Component(seconds / 60)}:{Component(seconds % 60)}";
        return $"{game.Game} · {state}\n" +
            $"Hosted by {game.Host} · {game.Address}\n" +
            $"{name} · {date}\n" +
            $"{globals.Difficulty} · {(game.Simultaneous != 0 ? "Simultaneous" : "Sequential")}\n" +
            $"Map {game.Width / 2} × {game.Height}\n" +
            $"Production ×{(game.DoubleProduction != 0 ? 2 : 1)} · Movement ×{(game.DoubleMovement != 0 ? 2 : 1)}\n" +
            $"Barbarian activity {game.Barbarians}\n" +
            $"Timer {limit}\n" +
            $"{civilizations} civilizations · {players}";
    }
}
