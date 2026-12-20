using OpenCiv2.App;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>N01 Internet game. The native service, game runtime and generators belong to this process.</summary>
internal sealed class DesktopNetworkSession : INetworkSetup
{
    private readonly DesktopLobby connection;
    private readonly SessionRuntime runtime;
    public NetworkStart Setup { get; }

    public DesktopNetworkSession(string address, string name, string game, string? remote, uint now)
    {
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var content = SinglePlayerRules.Bind(GameplayContent.Builtin, new(rules));
        connection = new(address, name, game, remote, now);
        runtime = new(new(), new(1));
        try
        {
            Setup = new(runtime, connection.Inbox, connection.Lobby, remote == null,
                new GameplayRandom(unchecked((ulong)DateTime.UtcNow.Ticks), "network"), content);
        }
        catch
        {
            runtime.Dispose();
            connection.Dispose();
            throw;
        }
    }

    public string? Pump(uint now)
    {
        string? status = connection.Pump(now);
        if (status == null || connection.Error != null)
        {
            return status;
        }
        Setup.Poll(now);
        if (Setup.Ready)
        {
            var world = runtime.World;
            return $"World received · Civilization {Setup.LocalCivilization} · {world.Map.Geometry.Width} × {world.Map.Geometry.Height} · {world.Entities.Units.End} units";
        }
        if (Setup.Choosing)
        {
            return "Select a civilization and confirm your choice.";
        }
        return Setup.Phase switch
        {
            1 => "Waiting for civilization choices…",
            2 => "Preparing the world…",
            _ => status
        };
    }

    public void Dispose()
    {
        Setup.Dispose();
        runtime.Dispose();
        connection.Dispose();
    }
}
