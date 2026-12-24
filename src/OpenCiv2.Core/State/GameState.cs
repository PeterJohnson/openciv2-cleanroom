using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core.State;

/// <summary>F02 process ownership. Construction does not execute setup/default/load operations.</summary>
public sealed class ProcessContext
{
    public ProcessTokens Tokens { get; } = new();
    public RuleState Rules { get; } = new();
    public MultiplayerPreferences MultiplayerPreferences = new();
    public OrdinaryPreferences OrdinaryPreferences = new();
    public TextParameters TextParameters { get; private set; } = new();
    public TileCell Fallback { get; private set; } = new();
    public object PreferencesIdentity { get; private set; } = new();

    /// <summary>Install staged checkpoint contents without callbacks or allocation. Process, token and
    /// rule-provider identities remain stable. Old world/fallback/text references are invalidated.</summary>
    public void SwapContents(ProcessContext other)
    {
        ArgumentNullException.ThrowIfNull(other);
        (Tokens.NextUnit, other.Tokens.NextUnit) = (other.Tokens.NextUnit, Tokens.NextUnit);
        (Tokens.NextCity, other.Tokens.NextCity) = (other.Tokens.NextCity, Tokens.NextCity);
        Rules.SwapContents(other.Rules);
        (MultiplayerPreferences, other.MultiplayerPreferences) = (other.MultiplayerPreferences, MultiplayerPreferences);
        (OrdinaryPreferences, other.OrdinaryPreferences) = (other.OrdinaryPreferences, OrdinaryPreferences);
        (TextParameters, other.TextParameters) = (other.TextParameters, TextParameters);
        (Fallback, other.Fallback) = (other.Fallback, Fallback);
        (PreferencesIdentity, other.PreferencesIdentity) = (other.PreferencesIdentity, PreferencesIdentity);
    }
}
/// <summary>
/// An identity marker that distinguishes a world instance from replacements with otherwise equal values.
/// </summary>
public sealed class WorldLifetime;
/// <summary>Logical world and retained workspaces. Session owns replacement, authority and fresh-game reset.</summary>
public sealed class GameState
{
    public const int PowerHistorySamples = 150;
    /// <summary>
    /// Creates empty world storage bound to the process fallback tile; setup and loading remain explicit
    /// operations.
    /// </summary>
    public GameState(ProcessContext process)
    {
        ArgumentNullException.ThrowIfNull(process);
        Map = new(process.Fallback);
        // C01 clears only the first three partner bytes. Fresh world
        // storage starts with zero words (M6 §332), whereas a nullable
        // reference would serialize as -1. Never reset reused slots here.
        foreach (ref var city in Entities.Cities.Storage)
        {
            for (int i = 0; i < CityLimits.TradeRoutes; i++)
            { city.RoutePartners[i] = new(0); }
        }
    }

    public WorldLifetime Lifetime { get; } = new();
    public EntityPools Entities { get; } = new();
    public UnitStackState UnitStacks { get; } = new();
    public UnitDeletionState UnitDeletion { get; } = new();
    public bool CityDeletionActive;
    public CivilizationArray<int> UnitTotals;
    public bool TurnLoopActive;
    public bool PlayerPhaseActive;
    public bool UnitMovementActive;
    public EndReason PendingEndReason;
    public int SpaceshipWinner;
    public MovementMode MovementMode;
    public GlobalValues Globals = new();
    public WorldSetup WorldSetup;
    public Civilization[] Civilizations { get; } = new Civilization[EntityLimits.Civilizations];
    public CivilizationNames[] Names { get; } = Enumerable.Range(0, EntityLimits.Civilizations).Select(_ => new CivilizationNames()).ToArray();
    public sbyte[] PendingLeaderOverrides { get; } = Enumerable.Repeat((sbyte)-1, EntityLimits.Civilizations).ToArray();
    public MultiplayerState Multiplayer = new();
    /// <summary>Scoped N02 synchronization during W03 revelation. No callback is persisted.</summary>
    public Action? FlushTileBatch { get; set; }
    public INetworkEntities? RemoteEntities { get; set; }
    public INetworkDecisions? NetworkDecisions { get; set; }
    public Units.INetworkMovement? NetworkMovement { get; set; }
    public bool CanRunUpkeep(int owner) => Globals.Multiplayer is GameMode.SinglePlayer or GameMode.Hotseat ||
        (Globals.Multiplayer == GameMode.Tcp && NetworkMovement != null && Multiplayer.NetworkTurnCiv == owner &&
            (owner == Multiplayer.LocalHuman || Multiplayer.NetworkHost && !Globals.HumanPlayers.Contains(owner)));
    public bool CanInitializeWorld => Globals.Multiplayer is GameMode.SinglePlayer or GameMode.Hotseat ||
        (Globals.Multiplayer == GameMode.Tcp && Multiplayer.NetworkHost && FlushTileBatch != null);
    public EventState Events { get; } = new();
    public ScenarioVariables ScenarioVariables { get; } = new();
    public PowerHistoryArray<CivilizationArray<byte>> PowerHistory;
    public EliminationHistory Eliminations = new();
    public CasualtyHistory Casualties { get; } = new();
    public ScenarioParameters Scenario = new();
    public Layout Layout;
    public MapView[] Views { get; } = new MapView[EntityLimits.Civilizations];
    public CityMoodWorkspace Mood { get; } = new();
    public CityCalculationWorkspace Calculation { get; } = new();
    public HumanWonderRanges HumanWonders { get; } = new();
    public SpaceshipWorkspace Spaceship { get; } = new();
    public ScoreWorkspace Score { get; } = new();
    public DiplomacyWorkspace Diplomacy { get; } = new();
    public EspionageWorkspace Espionage { get; } = new();
    public ProductionWorkspace Production { get; } = new();
    public GenerationPathWorkspace Paths { get; } = new();
    public MapStorage Map { get; }
}
