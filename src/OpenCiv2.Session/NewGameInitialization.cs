using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed record NewGameServices(Func<int, int> CreateCivilization, Action BalanceStarts)
{
    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(CreateCivilization);
        ArgumentNullException.ThrowIfNull(BalanceStarts);
    }
}
public static class NewGameInitialization
{
    /// <summary>F05 §5 inner initialization. This overload accepts owning children;
    /// GeneratedGameInitialization supplies the real local starting operations.</summary>
    public static void Initialize(SessionRuntime runtime, GameplayRandom random, string call, NewGameServices services)
    {
        ArgumentException.ThrowIfNullOrEmpty(call);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(services);
        services.Validate();
        using var pin = runtime.PinWorld();
        try
        {
            Reset(runtime, random, call);
            for (int slot = 0; slot < EntityLimits.Civilizations; ++slot)
            {
                Publish(runtime);
                _ = services.CreateCivilization(slot);
            }
            Finish(runtime, services.BalanceStarts);
        }
        catch
        {
            try
            { Publish(runtime); }
            catch { }
            throw;
        }
    }

    internal static void Publish(SessionRuntime runtime)
    {
        if (runtime.Active)
        {
            runtime.Publish();
        }
    }

    internal static void ApplyPlayerPreferences(SessionRuntime runtime)
    {
        var process = runtime.Process;
        ref var globals = ref runtime.World.Globals;
        globals.GameOptions = process.OrdinaryPreferences.GameOptions with { CheatMode = false };
        if (globals.Difficulty == Difficulty.Chieftain)
        {
            globals.GameOptions.Tutorial = globals.GameOptions.Advice = true;
        }
        else
        {
            globals.GameOptions.Tutorial = false;
        }
        globals.MessageOptions = process.OrdinaryPreferences.DisabledMessages;
    }

    internal static void Reset(SessionRuntime runtime, GameplayRandom random, string call)
    {
        var world = runtime.World;
        var process = runtime.Process;
        ref var globals = ref world.Globals;
        ClassicConfigurationMetadata.CopyOptions(process, world, initialize: true);
        world.Scenario.Reset();
        world.Eliminations.Count = 0;
        world.Eliminations.Turns = default;
        world.Eliminations.Killers = default;
        world.Eliminations.Names = new(Enumerable.Repeat(string.Empty, OpenCiv2.Core.State.EliminationHistory.Capacity));
        foreach (var leader in process.Rules.Leaders)
        {
            leader.TimesUsed = 0;
            leader.CityNameIndex = 0;
        }
        globals.Turn = 0;
        globals.Year = -4000;
        globals.FirstLaunchTurn = -1;
        ApplyPlayerPreferences(runtime);
        globals.TransientFlags = default;
        globals.ShownEventFlags = default;
        world.MovementMode = MovementMode.MoveUnits;
        world.Entities.Units.SetEnd(0);
        world.Entities.Cities.SetEnd(0);
        globals.UnitEnd = globals.CityEnd = 0;
        globals.ActiveUnit = new UnitSlot(0);
        globals.TurnCiv = 0;
        globals.ViewCiv = -1;
        globals.RevealMap = 0;
        globals.WarmingCounter = globals.GlobalWarmings = 0;
        globals.WarmingPollution = globals.PollutedTiles = 0;
        globals.FirstDiscoverer = default;
        globals.AdvanceKnownBy = default;
        for (int i = 0; i < RuleLimits.Wonders; ++i)
        {
            globals.WonderCity[i] = -1;
        }

        for (int slot = 0; slot < EntityLimits.Civilizations; ++slot)
        {
            ref var civ = ref world.Civilizations[slot];
            civ.SpaceshipFlags = default;
            civ.SpaceshipParts = default;
            civ.SpaceshipPopulation = 0;
            civ.SpaceshipLaunchYear = civ.SpaceshipArrivalYear = 0;
            civ.CityCount = 0;
            world.UnitTotals[slot] = 0;
            civ.MilitaryCount = 0;
            civ.MilitaryStrength = 0;
            civ.TotalAttack = 0;
            civ.TotalCitySize = 0;
            civ.ShipCount = 0;
            civ.PopulationMilestone = 0;
            civ.Researching = -1;
            civ.ContinentMilitary = default;
            civ.ContinentAttack = default;
            civ.ContinentCities = default;
            civ.ContinentCitySize = default;
        }
        globals.NextHistoryTurn = (short)random.PrimaryModulo(new ChoiceKey("F05.new-game.history", call), 50);
        world.PowerHistory = default;
    }

    internal static void Finish(SessionRuntime runtime, Action balanceStarts)
    {
        var world = runtime.World;
        var process = runtime.Process;
        ref var globals = ref world.Globals;
        globals.CivsAtStart = globals.CivsAlive;
        Publish(runtime);
        balanceStarts();
        ref var preferences = ref process.OrdinaryPreferences;
        if (preferences.Science + preferences.Tax > 10 || preferences.Science > 6 || preferences.Tax > 6)
        {
            preferences.Science = 6;
            preferences.Tax = 4;
        }
        if (globals.HumanPlayers.Count == 1)
        {
            if (globals.PlayerCiv is < 0 or >= EntityLimits.Civilizations)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(runtime),
                    "New-game player has no civilization backing");
            }

            ref var civ = ref world.Civilizations[globals.PlayerCiv];
            civ.ScienceRate = unchecked((byte)preferences.Science);
            civ.TaxRate = unchecked((byte)preferences.Tax);
        }
        else
        {
            for (int slot = 1; slot < EntityLimits.Civilizations; ++slot)
            {
                if (globals.HumanPlayers.Contains(slot))
                {
                    world.Civilizations[slot].ScienceRate = 6;
                    world.Civilizations[slot].TaxRate = 4;
                }
            }
        }

        if (globals.Difficulty == Difficulty.Chieftain)
        {
            for (int slot = 1; slot < EntityLimits.Civilizations; ++slot)
            {
                if (globals.HumanPlayers.Contains(slot))
                {
                    world.Civilizations[slot].Gold = 50;
                }
            }
        }

        Publish(runtime);
    }
}
