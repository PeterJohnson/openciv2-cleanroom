using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class HotseatGame
{
    public string? Profile() => CanSave && Player?.ObserveSinglePlayer() is { } play
        ? MultiplayerProfile.Format(runtime.World, play, ((ILocalOptions)this).ReadSaveDetails(Player)?.Date,
            runtime.Process.MultiplayerPreferences.GameName, runtime.World.Multiplayer.HotseatParticipants.Count)
        : null;
}

public sealed partial class NetworkTurns
{
    public string? Profile()
    {
        if (Stopped || Player?.ObserveSinglePlayer() is not { } play)
        { return null; }
        var name = lobby.Answer?.Game ?? lobby.Information?.Invoke().Game ?? "";
        int humans = MultiplayerProfile.Humans(World.Multiplayer.PlayerCount);
        return MultiplayerProfile.Format(World, play, ((ILocalOptions)this).ReadSaveDetails(Player)?.Date, name, humans);
    }
}

/// <summary>N01 §5. The joining prompt runs before the map is allocated.</summary>
internal static class MultiplayerProfile
{
    internal static int Humans(int count) => System.Numerics.BitOperations.PopCount((uint)GameAdvertisement.Mask(count));

    internal static string Format(GameState world, SinglePlayerObservation? play, string? date, string gameName, int humans, GameAdvertisement? joining = null)
    {
        int width = joining?.Width ?? world.Map.Geometry.Width;
        int height = joining?.Height ?? world.Map.Geometry.Height;
        var saved = world.Multiplayer.Saved;
        int alive = Enumerable.Range(1, EntityLimits.PlayerCivilizations).Count(c => world.Globals.CivsAlive.Contains(c));
        string limit = saved.TurnTimeLimit == 0 ? "Unlimited" : $"{saved.TurnTimeLimit / 1000} seconds";
        var rules = world.Globals.Rules;
        var scenario = world.Globals.Status.HasScenario ? world.Scenario.Name : "Standard game";
        string prefix = string.IsNullOrWhiteSpace(gameName) ? "" : gameName + " · ";
        string title = play == null ? $"{prefix}Hosted by {joining!.Host}" : $"{prefix}{play.Ruler} of the {play.Civilization}";
        return $"{title}\n" +
            $"Turn {world.Globals.Turn} · {date} · {world.Globals.Difficulty} · {scenario}\n" +
            $"Map {width / 2} × {height} · {(rules.FlatWorld ? "Flat" : "Round")} · Barbarian activity {world.Globals.BarbarianActivity}\n" +
            $"{alive} civilizations · {humans} {(humans == 1 ? "human" : "humans")} · {(saved.OpenGame ? "Joining allowed" : "Closed game")}\n" +
            $"{(saved.Simultaneous ? "Simultaneous" : "Sequential")} · Timer {limit} · Production ×{(saved.DoubleProduction ? 2 : 1)} · Movement ×{(saved.DoubleMovement ? 2 : 1)}\n" +
            $"{(rules.Bloodlust ? "Conquest only" : "Conquest or spaceflight")} · {(rules.NoRestart ? "No restarts" : "Restarts allowed")}";
    }
}
