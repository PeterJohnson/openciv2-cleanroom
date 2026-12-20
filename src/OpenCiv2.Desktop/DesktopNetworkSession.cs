using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;
using OpenCiv2.Network;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

/// <summary>N01 Internet game. The native service, game runtime and generators belong to this process.</summary>
internal sealed class DesktopNetworkSession : INetworkSetup, IDesktopGame
{
    private readonly GameplayRandom random = new(unchecked((ulong)DateTime.UtcNow.Ticks), "network");
    private NetworkTurns? turns;
    private DesktopClassicGameplayContent? resources;
    private readonly DesktopLobby connection;
    private readonly SessionRuntime runtime;
    public IEnumerable<LobbyPlayer> Guests => connection.Lobby.Players.Skip(1).Where(p => p.Active == 1);
    public bool Rejecting => connection.Rejecting;
    public void Reject(ushort id) => connection.Reject(id, unchecked((uint)Environment.TickCount));
    public void Leave() => connection.Leave();
    public NetworkStart Setup { get; }

    public DesktopNetworkSession(string address, string name, string game, string? remote, uint now, bool lan)
    {
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var content = SinglePlayerRules.Bind(GameplayContent.Builtin, new(rules));
        connection = new(address, name, game, remote, now,
            captureDirectory: Environment.GetEnvironmentVariable("OPENCIV2_NETWORK_CAPTURE"), lan: lan);
        runtime = new(new(), new(1));
        try
        {
            Setup = new(runtime, connection.Inbox, connection.Lobby, remote == null,
                random, content);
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
        connection.Phase = (short)Setup.Phase;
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

    public bool CanTransfer => turns?.CanTransfer == true;
    public bool ScheduleTransfer() => turns?.ScheduleTransfer() == true;
    public NetworkChat? Chat => turns?.Chat;
    public string TimerText => turns?.TimerText ?? "";
    public string? NetworkStatus => connection.Error ?? turns?.TransferMessage ?? (turns?.WaitingFor is { } name ? $"Waiting for {name}…" :
        turns?.LostPlayer is { } player ? $"{player} disconnected." : null);
    public ILocalOptions? Options => turns;
    public IPlayerClient? Player => turns?.Player;
    public bool Ready => turns != null;
    public bool Busy => runtime.HasPendingCommands;
    public bool Stopped => turns?.Stopped == true;
    public bool CanSave => false;
    public string SavePath => "";
    public string ModeName => "TCP/IP Multiplayer";
    public int ScenarioScriptCount => 0;
    public bool ScenarioScriptsEnabled => false;
    private GameRuleIdentity? identity;
    public GameRuleIdentity RuleIdentity => identity ??= GameRuleIdentityContent.Create(GameplayContent.Builtin, runtime.Process.Rules.Definitions);
    public CoreSaveStatus Save() => CoreSaveStatus.Output;
    public bool RetireCommand(CommandId command) => runtime.RetireCommand(command);
    public void MarkInstalled() { }
    public IDesktopAutomation? AttachAutomation(SessionPanel panel, Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback) => null;

    public IDesktopGame Play(SinglePlayerDesktopPresentation presentation)
    {
        Setup.Dispose();
        var pack = ClassicContent.Builtin.Load();
        string home = Environment.CurrentDirectory;
        resources = new(ClassicGameplayResources.WithoutClassicFiles(home, new(home, home, home), "GAME", home, home));
        var basic = resources.Load(runtime, new(), GameplayContent.Builtin, new(runtime.World.Map), false, nativeEvents: true);
        var definitions = NativeRules.Load(pack).Input.Definitions;
        basic.CityPreferences.Apply(NativeCityContent.LoadPreferences(pack, definitions, TextComparison.AsciiNameEqual).Update);
        var gameplay = NativeGameplayText.Apply(basic, pack) with
        {
            Names = NativeCityContent.LoadNames(pack, definitions, TextComparison.AsciiNameEqual).Catalog,
            Ransom = new NativeRansomText(pack)
        };
        ParticipantId? seat = null;
        ParticipantId Recipient(int civilization) => civilization == Setup.LocalCivilization && seat.HasValue
            ? seat.Value : throw new InvalidOperationException("No local player for this decision.");
        turns = new(runtime, random, new(unchecked((ulong)DateTime.UtcNow.Ticks), "network/view"), gameplay,
            new(new(false), 0, 0, "", "Diplomat", ""), gameplay.Ransom,
            current => presentation.Create(runtime, current, Recipient, () => turns!.Gameplay), Recipient,
            new(new BufferedHallStorage()), connection.Inbox, connection.Lobby, Setup.Image);
        seat = runtime.AddParticipant(new((byte)Setup.LocalCivilization));
        turns.BindFrontend(seat.Value);
        foreach (ref var unit in runtime.World.Entities.Units.Scanned)
        {
            if (unit.Token.Occupied && unit.Owner.Value == Setup.LocalCivilization)
            {
                presentation.Cursor = unit.Position;
                break;
            }
        }
        return this;
    }

    public bool AdvanceOne()
    {
        bool changed = runtime.AdvanceOne();
        if (changed && !Busy && !Stopped)
        {
            turns!.Synchronize();
        }
        return changed;
    }

    public void NotifyExecutionBoundary()
    {
        connection.Pump(unchecked((uint)Environment.TickCount));
        turns!.PumpClock();
        if (connection.Error != null && !Stopped)
        {
            turns!.RequestStop();
            runtime.Publish();
        }
    }

    public void Dispose()
    {
        turns?.Dispose();
        resources?.Dispose();
        Setup.Dispose();
        runtime.Dispose();
        connection.Dispose();
    }
}
