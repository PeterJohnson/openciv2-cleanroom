using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

/// <summary>N04 §§2–3 local roster selection. Owns count/tribe retries and opponents;
/// the outer world owner saves preferences, loads definitions and creates the world.</summary>
public static class HotseatRosterSetup
{
    public static int ChoosePlayerCount(SessionRuntime runtime, int maximumPlayers,
        Func<OwnedList<SetupPlayerCountOption>, short, int> choose)
    {
        var world = runtime.World;
        if (world.Globals.Multiplayer > GameMode.Email)
        { return world.Globals.HumanPlayers.With(0, false).Count; }
        using var pin = runtime.PinWorld();
        int enemies = world.Globals.NumEnemies;
        var choices = new OwnedList<SetupPlayerCountOption>(Enumerable.Range(0, 6)
            .Where(c => c < 3 || maximumPlayers > c + 1)
            .Select(c => new SetupPlayerCountOption(c, c + 2, enemies is not (>= 1 and <= 5) || c < enemies)));
        int selected = choose(choices, runtime.Process.MultiplayerPreferences.HotseatPlayers);
        if (selected < 0)
        { return 0; }
        runtime.Process.MultiplayerPreferences.HotseatPlayers = unchecked((short)selected);
        return unchecked(selected + 2);
    }

    public static bool Select(SessionRuntime runtime, GameplayRandom random, string call, int maximumPlayers,
        bool pickOpponents, IHotseatRosterInteraction services)
    {
        RequireCandidate(runtime);
        ArgumentException.ThrowIfNullOrEmpty(call);
        ArgumentNullException.ThrowIfNull(services);
        using var pin = runtime.PinWorld();
        var world = runtime.World;
        var tribes = new int?[EntityLimits.Civilizations];
        world.Multiplayer.Saved.ClaimedHumans = 0;
        while (true)
        {
            world.Globals.CivsAlive = world.Globals.HumanPlayers = default;
            int count = ChoosePlayerCount(runtime, maximumPlayers, services.ChoosePlayerCount);
            if (count == 0)
            { return false; }
            if (count is < 2 or > EntityLimits.PlayerCivilizations)
            { throw new InvalidOperationException("Selected player count exceeds the roster's supported civilization slots"); }
            PlayerSetup.RestoreNames(runtime.Process.Rules);
            bool retry = false;
            for (int player = 0; player < count; ++player)
            {
                while (!HotseatTribeSetup.Select(runtime, player, tribes, services))
                {
                    if (--player < 0)
                    { retry = true; break; }
                }
                if (retry)
                { break; }
            }
            if (retry)
            { continue; }
            ChooseOpponents(runtime, random, call, count, pickOpponents, services.ChooseOpponentTribe);
            return true;
        }
    }

    public static void ChooseOpponents(SessionRuntime runtime, GameplayRandom random, string call, int humanCount,
        bool pickOpponents, Func<CivilizationSlot, int, OwnedList<SetupTribeOption>, int> choose)
    {
        RequireCandidate(runtime);
        SelectMultiplayerOpponents(runtime, random, call, humanCount, pickOpponents, choose);
    }

    internal static void SelectMultiplayerOpponents(SessionRuntime runtime, GameplayRandom random, string call, int humanCount,
        bool pickOpponents, Func<CivilizationSlot, int, OwnedList<SetupTribeOption>, int> choose)
    {
        ArgumentException.ThrowIfNullOrEmpty(call);
        using var pin = runtime.PinWorld();
        var world = runtime.World;
        var rules = runtime.Process.Rules;
        world.Globals.CivsAlive = world.Globals.HumanPlayers.With(0);
        for (int row = 1; row < EntityLimits.Civilizations; ++row)
        {
            if (!world.Globals.HumanPlayers.Contains(row))
            { HotseatTribeSetup.Restore(rules.Leaders[row]); }
        }
        ulong ordinal = 0;
        for (int added = 0; added < unchecked(world.Globals.NumEnemies + 1 - humanCount);)
        {
            int slot = random.PrimaryModulo(new ChoiceKey("N04.setup.opponent-slot", call + "/" + (ordinal++).ToString(CultureInfo.InvariantCulture)), 8);
            if (world.Globals.CivsAlive.Contains(slot))
            { continue; }
            world.Globals.CivsAlive = world.Globals.CivsAlive.With(slot);
            ++added;
        }
        if (!pickOpponents)
        { return; }
        int opponent = 0;
        for (int slot = 1; slot < EntityLimits.Civilizations; ++slot)
        {
            if (!world.Globals.CivsAlive.Contains(slot) || world.Globals.HumanPlayers.Contains(slot))
            { continue; }
            var choices = new OwnedList<SetupTribeOption>(rules.Leaders.Select((leader, i) => (leader, i))
                .Where(item => item.leader.Color == slot)
                .Select(item => new SetupTribeOption(item.i,
                    (item.leader.Plural.Custom ? world.Names[slot].Tribe : item.leader.Plural.Text) + " ("
                    + (item.leader.LeaderName.Custom ? world.Names[slot].Leader : item.leader.LeaderName.Text) + ")", item.leader.Color)));
            int selected = choose(new((byte)slot), ++opponent, choices);
            if (selected < 0)
            { return; }
            if (selected < RuleLimits.Tribes)
            { world.PendingLeaderOverrides[slot] = (sbyte)selected; }
        }
    }
    internal static void RequireCandidate(SessionRuntime runtime)
    {
        if (runtime.Active || runtime.World.Globals.Multiplayer != GameMode.Hotseat)
        { throw new InvalidOperationException("Hotseat setup requires an inactive hotseat candidate"); }
    }
}
