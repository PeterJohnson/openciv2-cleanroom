using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public sealed record ScenarioLocalPreparationServices(ScenarioBriefingServices Briefing,
    Func<Difficulty, int> ChooseDifficulty,
    Func<SetupMultiplayerChoices, bool, SetupMultiplayerResponse> ChooseOptions,
    ISetupTimerInteraction Timer, Func<bool> SimultaneousAvailable);

public sealed record ScenarioLocalCivilizationOption(int Civilization, string Plural, string Leader,
    short Cities, short Military, bool Enabled);
public sealed record ScenarioLocalLeaderResponse(bool Accepted, string? Name = null, bool Available = true);
public sealed record ScenarioLocalHumanServices(
    Func<int, OwnedList<ScenarioLocalCivilizationOption>, int?, int> ChooseCivilization,
    Func<int, string, ScenarioLocalLeaderResponse> ChooseLeader,
    Func<int, Gender, int> ChooseGender);

/// <summary>S01 §§5,7 local scenario preparation and human selection. These are
/// separate stages: N04 sets hotseat mode and chooses a count between them.
/// File loading, private load decisions and final session construction belong to the caller.</summary>
public static class ScenarioLocalSetup
{
    public static bool Prepare(SessionRuntime runtime, string selectedPath, string languageExtension,
        CalendarValues calendar, GameMode mode, ScenarioLocalPreparationServices services)
    {
        RequireCandidate(runtime);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.ChooseDifficulty);
        ArgumentNullException.ThrowIfNull(services.ChooseOptions);
        ArgumentNullException.ThrowIfNull(services.Timer);
        ArgumentNullException.ThrowIfNull(services.SimultaneousAvailable);
        if (mode is not (GameMode.Hotseat or GameMode.Email))
        { throw new ArgumentOutOfRangeException(nameof(mode)); }
        using var pin = runtime.PinWorld();
        if (!ScenarioBriefingSetup.Show(runtime, selectedPath, languageExtension, calendar, services.Briefing))
        { return false; }
        var world = runtime.World;
        while (true)
        {
            int difficulty = services.ChooseDifficulty(world.Globals.Difficulty);
            if (difficulty < 0)
            { return false; }
            if (difficulty >= RuleLimits.Difficulties)
            { throw new ArgumentOutOfRangeException(nameof(difficulty)); }
            world.Globals.Difficulty = (Difficulty)difficulty;
            world.Globals.GameOptions.Tutorial = difficulty == 0;
            while (true)
            {
                world.Multiplayer.Saved.ResumeEvent = 0;
                world.Multiplayer.ResumeEvent = 0;
                ref var preferences = ref runtime.Process.MultiplayerPreferences;
                ref var live = ref world.Multiplayer.Saved;
                bool simultaneous = services.SimultaneousAvailable();
                if (!simultaneous)
                { live.Simultaneous = false; }
                var response = services.ChooseOptions(new(preferences.OpenGame, preferences.KillOnRetirement,
                    preferences.ShowHumanStarts, preferences.ChatFromStart, preferences.DoubleProduction,
                    preferences.DoubleMovement, preferences.Simultaneous), simultaneous);
                if (response.ModalResult < 0)
                { break; }
                var values = response.Checks;
                live.OpenGame = preferences.OpenGame = values.OpenGame;
                live.KillOnRetirement = preferences.KillOnRetirement = values.KillOnRetirement;
                preferences.ShowHumanStarts = values.ShowHumanStarts;
                live.ShowHumanStarts = (short)(values.ShowHumanStarts ? 1 : 0);
                live.ChatFromStart = preferences.ChatFromStart = values.ChatFromStart;
                live.DoubleProduction = preferences.DoubleProduction = values.DoubleProduction;
                live.DoubleMovement = preferences.DoubleMovement = values.DoubleMovement;
                if (services.SimultaneousAvailable())
                { live.Simultaneous = preferences.Simultaneous = values.Simultaneous; }
                if (mode == GameMode.Email || SetupTurnTimer.Select(runtime, services.Timer))
                { return true; }
            }
        }
    }

    public static bool SelectHumans(SessionRuntime runtime, int count, ScenarioLocalHumanServices services)
    {
        RequireCandidate(runtime);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(services.ChooseCivilization);
        ArgumentNullException.ThrowIfNull(services.ChooseLeader);
        ArgumentNullException.ThrowIfNull(services.ChooseGender);
        using var pin = runtime.PinWorld();
        var world = runtime.World;
        var rules = runtime.Process.Rules;
        world.Globals.HumanPlayers = default;
        world.Multiplayer.ResumeCiv = 0;
        for (int player = 0; player < count;)
        {
            var choices = new OwnedList<ScenarioLocalCivilizationOption>(Enumerable.Range(1, EntityLimits.PlayerCivilizations)
                .Where(c => world.Globals.CivsAlive.Contains(c))
                .Select(c => new ScenarioLocalCivilizationOption(c, CivilizationText.Plural(world, rules, c),
                    CivilizationText.Leader(world, rules, c), world.Civilizations[c].CityCount,
                    world.Civilizations[c].MilitaryCount, !world.Globals.HumanPlayers.Contains(c))));
            int? first = choices.FirstOrDefault(c => c.Enabled)?.Civilization;
            int selected = services.ChooseCivilization(player, choices, first);
            if (selected < 0)
            { return false; }
            if (!choices.Any(c => c.Civilization == selected))
            { throw new ArgumentOutOfRangeException(nameof(selected), "Scenario civilization was not offered"); }
            // The offered Enabled state prevents duplicate selection in the UI.
            // S01 does not revalidate live membership after the accepted choice.
            if (player == 0)
            { world.Multiplayer.ResumeCiv = (byte)selected; }
            world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(selected);
            world.Globals.PlayerCiv = world.Globals.TurnCiv = (sbyte)selected;
            world.Multiplayer.LocalHuman = selected;
            world.Globals.GameOptions.Tutorial = false;
            var name = services.ChooseLeader(player, CivilizationText.Leader(world, rules, world.Multiplayer.LocalHuman));
            if (!name.Available)
            { continue; }
            if (!name.Accepted)
            {
                world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(selected, false);
                continue;
            }
            if (name.Name is null || name.Name.Contains('\0') || name.Name.EnumerateRunes().Count() > 23)
            { throw new ArgumentOutOfRangeException(nameof(name), "Scenario leader requires at most 23 characters without NUL"); }
            int current = world.Multiplayer.LocalHuman;
            world.Names[current].Leader = name.Name;
            rules.Leaders[world.Civilizations[current].Tribe].LeaderName = new(name.Name, Custom: true);
            int gender = services.ChooseGender(player,
                rules.Leaders[world.Civilizations[world.Multiplayer.LocalHuman].Tribe].Female ? Gender.Female : Gender.Male);
            if (gender < 0)
            {
                world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(selected, false);
                continue;
            }
            if (gender > 1)
            { throw new ArgumentOutOfRangeException(nameof(gender)); }
            current = world.Multiplayer.LocalHuman;
            var leader = rules.Leaders[world.Civilizations[current].Tribe];
            leader.Female = gender != 0;
            world.Civilizations[current].Flags.FemaleLeader = gender != 0;
            for (int government = 0; government < RuleLimits.Governments; ++government)
            {
                var defaults = rules.Definitions.Governments[government].Titles;
                leader.Titles[government][0] = new(RuleText.Display(defaults.Male));
                leader.Titles[government][1] = new(RuleText.Display(defaults.Female));
            }
            ++player;
        }
        world.Multiplayer.Saved.ResumeCiv = unchecked((byte)world.Multiplayer.ResumeCiv);
        world.Multiplayer.LocalHuman = world.Multiplayer.Saved.ResumeCiv;
        world.Globals.TurnCiv = unchecked((sbyte)world.Multiplayer.Saved.ResumeCiv);
        world.Multiplayer.Saved.ResumeEvent = 1;
        world.Multiplayer.ResumeEvent = 1;
        return true;
    }

    private static void RequireCandidate(SessionRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        if (runtime.Active)
        { throw new InvalidOperationException("Scenario local setup requires an inactive candidate"); }
    }
}
