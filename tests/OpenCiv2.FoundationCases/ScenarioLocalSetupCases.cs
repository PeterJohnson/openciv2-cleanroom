using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ScenarioLocalPreparationServices LocalPreparation(ScenarioSetupFixture fixture, HotseatOptionsFixture options) =>
        new(new(fixture.Services.FormatCalendar, fixture.Services.LoadBriefing, fixture.Services.ShowBriefing),
            fixture.Services.ChooseDifficulty, options.ChooseMultiplayer, options, () => false);

    // S01 §§3,5: the local preparation does not assign mode or humans; N04 does that later.
    private static void ScenarioLocalPreparation()
    {
        foreach (var mode in new[] { GameMode.Hotseat, GameMode.Email })
        {
            using var f = new ScenarioSetupFixture(); using var options = new HotseatOptionsFixture(f.Player);
            var w = f.World; w.Globals.Multiplayer = GameMode.SinglePlayer;
            w.Multiplayer.ResumeEvent = w.Multiplayer.Saved.ResumeEvent = 9;
            f.Runtime.Process.OrdinaryPreferences.GameOptions.CheatMode = true;
            var preferences = f.Runtime.Process.OrdinaryPreferences;
            options.Options = (defaults, simultaneous) =>
            {
                Equal(false, simultaneous); Equal(0, w.Multiplayer.ResumeEvent); Equal((short)0, w.Multiplayer.Saved.ResumeEvent);
                return new(0, new(true, true, true, true, true, true, true));
            };
            int timers = 0;
            options.Timer = _ => { ++timers; return 2; };
            Equal(true, ScenarioLocalSetup.Prepare(f.Runtime, "C:\\scenario.ALT", "TXT", ClassicCalendar, mode, LocalPreparation(f, options)));
            Equal(new ScenarioBriefingArguments("Authored scenario", 17, "date:149", "date:2000"), f.Briefing!.Arguments);
            Equal("C:\\scenario.TXT", f.Briefing.Resource); Equal(false, w.Globals.GameOptions.CheatMode);
            Equal(GameMode.SinglePlayer, w.Globals.Multiplayer); Equal(CivilizationSet.Only(3), w.Globals.HumanPlayers);
            Equal(3, w.Multiplayer.LocalHuman); Equal(Difficulty.Prince, w.Globals.Difficulty);
            Equal(preferences, f.Runtime.Process.OrdinaryPreferences);
            Equal(true, w.Multiplayer.Saved.OpenGame); Equal(true, w.Multiplayer.Saved.KillOnRetirement);
            Equal((short)1, w.Multiplayer.Saved.ShowHumanStarts); Equal(true, w.Multiplayer.Saved.ChatFromStart);
            Equal(true, w.Multiplayer.Saved.DoubleProduction); Equal(true, w.Multiplayer.Saved.DoubleMovement);
            Equal(false, w.Multiplayer.Saved.Simultaneous); Equal(0, w.Multiplayer.ResumeEvent);
            Equal(mode == GameMode.Hotseat ? 1 : 0, timers);
            Equal(mode == GameMode.Hotseat ? 60000 : 0, w.Multiplayer.Saved.TurnTimeLimit);
        }
    }

    private static void ScenarioLocalPreparationRetries()
    {
        using var f = new ScenarioSetupFixture(); using var options = new HotseatOptionsFixture(f.Player);
        int difficulties = 0, menus = 0, timers = 0;
        var services = LocalPreparation(f, options) with
        {
            ChooseDifficulty = current => { Equal(difficulties == 0 ? Difficulty.King : Difficulty.Chieftain, current); return difficulties++ == 0 ? 0 : 5; }
        };
        options.Options = (defaults, _) =>
        {
            ++menus;
            Equal(0, f.World.Multiplayer.ResumeEvent); Equal((short)0, f.World.Multiplayer.Saved.ResumeEvent);
            Equal(menus == 1, f.World.Globals.GameOptions.Tutorial);
            Equal(menus == 3, defaults.DoubleMovement);
            return new(menus == 1 ? -1 : 0, new(DoubleMovement: true));
        };
        options.Timer = _ => { ++timers; return timers == 1 ? -1 : 3; };
        Equal(true, ScenarioLocalSetup.Prepare(f.Runtime, "world.SCN", "TXT", ClassicCalendar, GameMode.Hotseat, services));
        Equal(2, difficulties); Equal(3, menus); Equal(2, timers); Equal(120000, f.World.Multiplayer.Saved.TurnTimeLimit);
        Equal(1, f.Calls.Count(c => c == "briefing")); Equal(0, f.World.Multiplayer.ResumeEvent);
        Equal(true, f.Runtime.Process.MultiplayerPreferences.DoubleMovement);
    }

    private static void ScenarioLocalPreparationCancellation()
    {
        foreach (string stage in new[] { "briefing", "difficulty", "options" })
        {
            using var f = new ScenarioSetupFixture(); using var options = new HotseatOptionsFixture(f.Player);
            f.World.Multiplayer.ResumeEvent = f.World.Multiplayer.Saved.ResumeEvent = 7;
            f.World.Multiplayer.Saved.Simultaneous = true;
            int menus = 0, levels = 0;
            options.Options = (_, _) => { ++menus; return new(-1, new(DoubleProduction: true)); };
            options.Timer = _ => throw new Exception("Cancelled options cannot start timer");
            var services = LocalPreparation(f, options) with
            {
                Briefing = new(f.Services.FormatCalendar, (_, _) => false, _ => stage == "briefing" ? -1 : 0),
                ChooseDifficulty = _ => stage == "difficulty" || levels++ > 0 ? -1 : 0
            };
            Equal(false, ScenarioLocalSetup.Prepare(f.Runtime, "world.SCN", "TXT", ClassicCalendar, GameMode.Hotseat, services));
            Equal(stage == "options" ? 1 : 0, menus); Equal(stage == "options" ? 0 : 7, f.World.Multiplayer.ResumeEvent);
            Equal(stage != "options", f.World.Multiplayer.Saved.Simultaneous);
            Equal(false, f.World.Multiplayer.Saved.DoubleProduction);
        }
        // The real options decision can change the session's configuration gate.
        foreach (bool before in new[] { false, true })
        {
            using var f = new ScenarioSetupFixture(); using var options = new HotseatOptionsFixture(f.Player);
            bool gate = before; f.World.Multiplayer.Saved.Simultaneous = true;
            options.Options = (_, offered) => { Equal(before, offered); gate = !before; return new(0, new(Simultaneous: !before)); };
            var services = LocalPreparation(f, options) with { SimultaneousAvailable = () => gate };
            Equal(true, ScenarioLocalSetup.Prepare(f.Runtime, "world.SCN", "TXT", ClassicCalendar, GameMode.Hotseat, services));
            Equal(true, f.World.Multiplayer.Saved.Simultaneous);
            Equal(!before, f.Runtime.Process.MultiplayerPreferences.Simultaneous);
        }
    }

    private static void ScenarioLocalHumans()
    {
        using var f = new ScenarioSetupFixture(); var w = f.World;
        w.Civilizations[3].CityCount = -2; w.Civilizations[3].MilitaryCount = 7;
        var participants = w.Multiplayer.HotseatParticipants;
        var services = new ScenarioLocalHumanServices((player, choices, first) =>
        {
            Sequence(new[] { 1, 3, 6 }, choices.Select(c => c.Civilization)); Equal((int?)1, first);
            Equal((short)-2, choices[1].Cities); Equal((short)7, choices[1].Military);
            Equal(player == 0, choices[1].Enabled); return player == 0 ? 3 : 6;
        }, (player, name) => { Equal(player == 0 ? "Male3" : "Male6", name); return new(true, "Selected " + player); },
            (player, current) => { Equal(Gender.Male, current); return player; });
        Equal(true, ScenarioLocalSetup.SelectHumans(f.Runtime, 2, services));
        Equal(CivilizationSet.Only(3).With(6), w.Globals.HumanPlayers);
        Equal(3, w.Multiplayer.ResumeCiv); Equal((byte)3, w.Multiplayer.Saved.ResumeCiv);
        Equal(3, w.Multiplayer.LocalHuman); Equal((sbyte)3, w.Globals.TurnCiv); Equal((sbyte)6, w.Globals.PlayerCiv);
        Equal(1, w.Multiplayer.ResumeEvent); Equal((short)1, w.Multiplayer.Saved.ResumeEvent);
        Equal(participants, w.Multiplayer.HotseatParticipants); Equal(false, w.Globals.GameOptions.Tutorial);
        Equal("Selected 0", CivilizationText.Leader(w, f.Runtime.Process.Rules, 3));
        Equal("Selected 1", CivilizationText.Leader(w, f.Runtime.Process.Rules, 6));
        Equal(false, w.Civilizations[3].Flags.FemaleLeader); Equal(true, w.Civilizations[6].Flags.FemaleLeader);
        for (int government = 0; government < RuleLimits.Governments; ++government)
        {
            Equal(new LeaderText("Default male " + government), f.Runtime.Process.Rules.Leaders[3].Titles[government][0]);
            Equal(new LeaderText("Default female " + government), f.Runtime.Process.Rules.Leaders[6].Titles[government][1]);
        }
    }

    private static void ScenarioLocalHumanRetries()
    {
        using var f = new ScenarioSetupFixture(); var w = f.World;
        int selections = 0, genders = 0;
        int[] selected = [1, 3, 3, 6, 3];
        var services = new ScenarioLocalHumanServices((player, choices, first) =>
        {
            Equal(selections == 4 ? 1 : 0, player);
            Equal(selections == 0, choices[0].Enabled); Equal((int?)(selections == 0 ? 1 : 3), first);
            if (selections == 3)
            { Equal("Retained 3", w.Names[3].Leader); Equal(false, w.Civilizations[3].Flags.FemaleLeader); }
            return selected[selections++];
        }, (_, _) => selections switch
        {
            1 => new(false, Available: false),
            2 => new(false),
            _ => new(true, "Retained " + selections)
        }, (_, _) => ++genders == 1 ? -1 : 1);
        Equal(true, ScenarioLocalSetup.SelectHumans(f.Runtime, 2, services));
        Equal(5, selections); Equal(3, genders);
        Equal(CivilizationSet.Only(1).With(3).With(6), w.Globals.HumanPlayers);
        Equal(6, w.Multiplayer.LocalHuman); Equal((sbyte)3, w.Globals.PlayerCiv);
        Equal("Retained 4", w.Names[6].Leader); Equal("Retained 5", w.Names[3].Leader);
        Equal(false, w.Civilizations[1].Flags.FemaleLeader);
    }

    private static void ScenarioLocalHumanCancellation()
    {
        using var f = new ScenarioSetupFixture(); var w = f.World;
        int calls = 0;
        var services = new ScenarioLocalHumanServices((_, _, _) => ++calls == 1 ? 6 : -1,
            (_, _) => new(true, "Kept after cancel"), (_, _) => -1);
        Equal(false, ScenarioLocalSetup.SelectHumans(f.Runtime, 2, services));
        Equal(0, w.Globals.HumanPlayers.Count); Equal(6, w.Multiplayer.ResumeCiv);
        Equal("Kept after cancel", w.Names[6].Leader); Equal(0, w.Multiplayer.ResumeEvent);
        Equal((byte)0, w.Multiplayer.Saved.ResumeCiv);
        foreach (int count in new[] { 0, -1 })
        {
            calls = 0;
            Equal(true, ScenarioLocalSetup.SelectHumans(f.Runtime, count, services)); Equal(0, calls);
            Equal(0, w.Multiplayer.LocalHuman); Equal((sbyte)0, w.Globals.TurnCiv); Equal((sbyte)6, w.Globals.PlayerCiv);
            Equal((byte)0, w.Multiplayer.Saved.ResumeCiv); Equal(1, w.Multiplayer.ResumeEvent);
        }
        services = services with { ChooseCivilization = (_, _, _) => 0 };
        Throws<ArgumentOutOfRangeException>(() => ScenarioLocalSetup.SelectHumans(f.Runtime, 1, services));
        Equal(0, w.Globals.HumanPlayers.Count);
        services = services with { ChooseCivilization = (_, _, _) => 3, ChooseLeader = (_, _) => new(true) };
        Throws<ArgumentOutOfRangeException>(() => ScenarioLocalSetup.SelectHumans(f.Runtime, 1, services));
        Equal(CivilizationSet.Only(3), w.Globals.HumanPlayers);
        services = services with { ChooseLeader = (_, _) => new(true, new string('a', 24)) };
        Throws<ArgumentOutOfRangeException>(() => ScenarioLocalSetup.SelectHumans(f.Runtime, 1, services));
        services = services with { ChooseLeader = (_, _) => new(true, "Before bad gender"), ChooseGender = (_, _) => 2 };
        Throws<ArgumentOutOfRangeException>(() => ScenarioLocalSetup.SelectHumans(f.Runtime, 1, services));
        Equal("Before bad gender", w.Names[3].Leader);
        // A cancelled second player leaves the accepted first player's effects.
        w.Multiplayer.ResumeEvent = w.Multiplayer.Saved.ResumeEvent = 0;
        services = services with
        {
            ChooseCivilization = (player, _, _) => player == 0 ? 3 : -1,
            ChooseLeader = (_, _) => new(true, "Accepted first"),
            ChooseGender = (_, _) => 0
        };
        Equal(false, ScenarioLocalSetup.SelectHumans(f.Runtime, 2, services));
        Equal(CivilizationSet.Only(3), w.Globals.HumanPlayers); Equal(0, w.Multiplayer.ResumeEvent);
        Equal("Accepted first", w.Names[3].Leader); Equal((byte)0, w.Multiplayer.Saved.ResumeCiv);
        // S01 relies on the disabled UI option; the owner adds no post-reply duplicate test.
        services = services with
        {
            ChooseCivilization = (player, choices, _) =>
        { Equal(player == 0, choices.Single(c => c.Civilization == 3).Enabled); return 3; }
        };
        Equal(true, ScenarioLocalSetup.SelectHumans(f.Runtime, 2, services));
        Equal(CivilizationSet.Only(3), w.Globals.HumanPlayers);
        f.Runtime.BeginClientSession(new());
        Throws<InvalidOperationException>(() => ScenarioLocalSetup.SelectHumans(f.Runtime, 1, services));
    }

    private static void ScenarioLocalAfterRetainedLoad()
    {
        using var f = new RetainedLoadFixture();
        using (var load = f.Begin())
        {
            Equal(true, load.Resume() is ScenarioText);
            Equal(null, load.Resume(new(0))); Equal(true, load.Completed);
        }
        var runtime = f.Load.File.Runtime; runtime.EndClientSession();
        using var timer = new HotseatOptionsFixture();
        var services = new ScenarioLocalPreparationServices(new(year => year.ToString(), (_, _) => false,
            briefing => { Equal(17, f.World.Civilizations[1].Gold); Equal(false, briefing.Authored); return 0; }),
            _ => 0, (_, _) => new(0, new(DoubleProduction: true)), timer, () => false);
        Equal(true, ScenarioLocalSetup.Prepare(runtime, f.Load.Dialog.ChosenPath, "TXT", ClassicCalendar, GameMode.Hotseat, services));
        f.World.Globals.Multiplayer = GameMode.Hotseat;
        Equal(true, ScenarioLocalSetup.SelectHumans(runtime, 1, new((_, choices, first) =>
        { Equal(1, choices.Count); Equal((int?)1, first); return 1; }, (_, _) => new(true, "Loaded human"), (_, _) => 0)));
        Equal(17, f.World.Civilizations[1].Gold); Equal(true, f.World.Events.Collection.At(0).Values.Actions.Consumed);
        Equal(false, f.World.Entities.Units.Storage[0].Token.Occupied);
        Equal(true, f.World.Multiplayer.Saved.DoubleProduction);
        Equal("Loaded human", CivilizationText.Leader(f.World, runtime.Process.Rules, 1));
        Equal(false, f.World.Globals.GameOptions.Tutorial);
    }
}
