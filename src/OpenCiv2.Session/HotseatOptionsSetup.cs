using System.Globalization;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

/// <summary>N01 §7 shared game-option wizard's hotseat branch. This selects rules,
/// multiplayer options and the actual N03 timer; N04 owns participants and generation.</summary>
public static class HotseatOptionsSetup
{
    private enum Step { Difficulty, Opponents, Barbarians, Rules, Multiplayer }
    public static PlayerSetupResult Select(SessionRuntime runtime, GameplayRandom random, string call,
        WorldSource source, CalendarValues calendar, IHotseatOptionsInteraction services, bool simultaneousAvailable)
    {
        ArgumentException.ThrowIfNullOrEmpty(call);
        ArgumentNullException.ThrowIfNull(services);
        if (runtime.Active || runtime.World.Globals.Multiplayer != GameMode.Hotseat)
        { throw new InvalidOperationException("Hotseat options require an inactive hotseat candidate"); }
        using var pin = runtime.PinWorld();
        var world = runtime.World;
        ref var globals = ref world.Globals;
        ref var preferences = ref runtime.Process.OrdinaryPreferences;
        ref var multiplayer = ref runtime.Process.MultiplayerPreferences;
        ref var live = ref world.Multiplayer.Saved;
        PlayerSetup.RestoreNames(runtime.Process.Rules);
        bool pickOpponents = false;
        int acceleration = 0;
        ulong opponents = 0, barbarians = 0;
        int Sample(string site, ulong ordinal, int modulus) => random.PrimaryModulo(
            new ChoiceKey("N01.setup." + site, call + "/" + ordinal.ToString(CultureInfo.InvariantCulture)), modulus);
        static void Row(int row, int maximum)
        {
            if (row > maximum)
            { throw new ArgumentOutOfRangeException(nameof(row), "Setup response is outside the specified choices"); }
        }
        var step = Step.Difficulty;
        while (true)
        {
            switch (step)
            {
                case Step.Difficulty:
                    int difficulty = services.ChooseDifficulty(preferences.Difficulty);
                    Row(difficulty, RuleLimits.Difficulties - 1);
                    if (difficulty < 0)
                    { return new(false, pickOpponents, acceleration); }
                    globals.Difficulty = preferences.Difficulty = (Difficulty)difficulty;
                    step = Step.Opponents;
                    break;
                case Step.Opponents:
                    switch (services.ChooseOpponents(preferences.Opponents))
                    {
                        case SetupNumericChoice.Selected selected:
                            Row(selected.Row, 4);
                            if (selected.Row < 0)
                            { step = Step.Difficulty; continue; }
                            globals.NumEnemies = (byte)(6 - selected.Row);
                            preferences.Opponents = (short)selected.Row;
                            break;
                        case SetupNumericChoice.Random:
                            globals.NumEnemies = (byte)(Sample("opponent-count", opponents++, 5) + 2);
                            break;
                        default:
                            throw new ArgumentException("Missing opponent choice");
                    }
                    step = Step.Barbarians;
                    break;
                case Step.Barbarians:
                    switch (services.ChooseBarbarians(preferences.Barbarians))
                    {
                        case SetupNumericChoice.Selected selected:
                            Row(selected.Row, 3);
                            if (selected.Row < 0)
                            { step = Step.Difficulty; continue; }
                            globals.BarbarianActivity = (byte)selected.Row;
                            preferences.Barbarians = (short)selected.Row;
                            break;
                        case SetupNumericChoice.Random:
                            int level = (int)globals.Difficulty;
                            Row(level, RuleLimits.Difficulties - 1);
                            globals.BarbarianActivity = (byte)(level < 2 ? Sample("barbarians", barbarians++, 2) + level
                                : level < 5 ? Sample("barbarians", barbarians++, 3) + 1 : Sample("barbarians", barbarians++, 2) + 2);
                            break;
                        default:
                            throw new ArgumentException("Missing barbarian choice");
                    }
                    step = Step.Rules;
                    break;
                case Step.Rules:
                    ClassicConfigurationMetadata.ResetRules(runtime.Process, world, preferences: false);
                    globals.Rules = GameRules.Normal;
                    int rules = services.ChooseRules(preferences.RulesChoice);
                    Row(rules, 1);
                    if (rules < 0)
                    { step = Step.Difficulty; break; }
                    preferences.RulesChoice = (RuleSelection)rules;
                    if (rules != 0)
                    {
                        var remembered = preferences.Rules;
                        var defaults = new SetupAdvancedChoices(!remembered.NormalCombat,
                            source == WorldSource.Generated ? remembered.FlatWorld : source == WorldSource.PremadeFlat,
                            false, preferences.AcceleratedStart != 0, remembered.Bloodlust, remembered.NoRestart);
                        var advanced = services.ChooseAdvanced(defaults);
                        if (advanced.ModalResult < 0)
                        { break; }
                        var checks = advanced.Checks;
                        ClassicConfigurationMetadata.ResetRules(runtime.Process, world, preferences: true);
                        globals.Rules = new()
                        {
                            ExpandedBarbarianTypes = true,
                            NormalCombat = !checks.SimplifiedCombat,
                            FlatWorld = checks.FlatWorld,
                            Bloodlust = checks.Bloodlust,
                            NoRestart = checks.NoRestart
                        };
                        pickOpponents = checks.PickOpponents;
                        acceleration = checks.AcceleratedStartup ? 1 : 0;
                        preferences.Rules = source == WorldSource.Generated ? globals.Rules
                            : globals.Rules with { FlatWorld = remembered.FlatWorld };
                        if (acceleration != 0)
                        {
                            acceleration = services.ChooseAcceleration(SetupCalendar.PrepareAccelerationYears(runtime, calendar), preferences.AcceleratedStart);
                            Row(acceleration, 2);
                            if (acceleration < 0)
                            { acceleration = 0; break; }
                        }
                        preferences.AcceleratedStart = (short)acceleration;
                    }
                    step = Step.Multiplayer;
                    break;
                case Step.Multiplayer:
                    if (!simultaneousAvailable)
                    { live.Simultaneous = false; }
                    var options = services.ChooseMultiplayer(new(multiplayer.OpenGame, multiplayer.KillOnRetirement,
                        multiplayer.ShowHumanStarts, multiplayer.ChatFromStart, multiplayer.DoubleProduction,
                        multiplayer.DoubleMovement, multiplayer.Simultaneous), simultaneousAvailable);
                    if (options.ModalResult < 0)
                    { step = Step.Rules; break; }
                    var values = options.Checks;
                    live.OpenGame = multiplayer.OpenGame = values.OpenGame;
                    live.KillOnRetirement = multiplayer.KillOnRetirement = values.KillOnRetirement;
                    multiplayer.ShowHumanStarts = values.ShowHumanStarts;
                    live.ShowHumanStarts = (short)(values.ShowHumanStarts ? 1 : 0);
                    live.ChatFromStart = multiplayer.ChatFromStart = values.ChatFromStart;
                    live.DoubleProduction = multiplayer.DoubleProduction = values.DoubleProduction;
                    live.DoubleMovement = multiplayer.DoubleMovement = values.DoubleMovement;
                    if (simultaneousAvailable)
                    { live.Simultaneous = multiplayer.Simultaneous = values.Simultaneous; }
                    live.ChatFromStart = live.Simultaneous = false;
                    if (SetupTurnTimer.Select(runtime, services))
                    { return new(true, pickOpponents, acceleration); }
                    break;
            }
        }
    }
}
