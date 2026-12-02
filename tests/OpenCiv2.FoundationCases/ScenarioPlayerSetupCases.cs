using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S01 §§3–4: authored candidate worlds, semantic choices and actual F06 continuation.
    private sealed class ScenarioSetupFixture : IDisposable
    {
        public PlayerFixture Player { get; } = new();
        public SessionRuntime Runtime => Player.Runtime;
        public GameState World => Runtime.World;
        public List<string> Calls { get; } = [];
        public List<int> Calendar { get; } = [];
        public ScenarioBriefing? Briefing;
        public ScenarioPlayerSetupServices Services;
        public ScenarioSetupFixture()
        {
            var world = World;
            world.Globals.Status.Scenario = true;
            world.Globals.CivsAlive = CivilizationSet.Only(1).With(3).With(6);
            world.Globals.HumanPlayers = CivilizationSet.Only(3);
            world.Multiplayer.LocalHuman = 3; world.Globals.PlayerCiv = world.Globals.TurnCiv = 3;
            world.Globals.Turn = 10; world.Globals.FirstLaunchTurn = -1;
            world.Globals.Difficulty = Difficulty.King;
            world.Scenario = new() { Name = "Authored scenario", TechnologyParadigm = 17, StartYear = 100, YearIncrement = 5, ObjectiveCiv = 1 };
            for (int c = 1; c < 8; ++c) { world.Civilizations[c].Tribe = (short)c; world.Names[c].Leader = "Stored " + c; }
            for (int g = 0; g < 7; ++g)
            {
                var rules = Runtime.Process.Rules.Definitions;
                rules.Governments[g] = rules.Governments[g] with { Titles = new("Default male " + g, "Default female " + g) };
            }
            Services = new(year => { Calendar.Add(year); return "date:" + year.ToString(CultureInfo.InvariantCulture); },
                (path, args) => { Calls.Add("resource:" + path); return true; },
                briefing => { Calls.Add("briefing"); Briefing = briefing; return 0; },
                options =>
                {
                    Calls.Add("civilization"); Sequence(new[] { 1, 3, 6 }, options.Select(o => o.Civilization));
                    Equal(new ScenarioCivilizationOption(1, "Tribe1", "Male1"), options[0]); return 6;
                },
                _ => { Calls.Add("difficulty"); return 2; },
                _ => { Calls.Add("gender"); return 1; },
                _ => { Calls.Add("leader"); return new(true, "Selected leader"); });
        }
        public bool Run(string path = "C:\\scenario.folder\\variant.ALT") =>
            ScenarioPlayerSetup.Select(Runtime, path, "GER", ClassicCalendar, Services);
        public void Dispose() => Player.Dispose();
    }

    private static void ScenarioSetupSelection()
    {
        using var f = new ScenarioSetupFixture(); var w = f.World; var p = f.Runtime.Process;
        p.OrdinaryPreferences.GameOptions.CheatMode = true; p.OrdinaryPreferences.GameOptions.Tutorial = true;
        p.OrdinaryPreferences.GameOptions.Sound = false; w.Globals.GameOptions.Sound = true;
        p.OrdinaryPreferences.DisabledMessages = OpenCiv2.Formats.StateConversion.DecodeMessageSuppression(0x5555);
        w.Globals.MessageOptions = OpenCiv2.Formats.StateConversion.DecodeMessageSuppression(0xaaaa);
        var remembered = p.OrdinaryPreferences;
        w.Civilizations[1].Gold = 123; var scenario = w.Scenario;
        var entry = w.Events.Collection.Append(); entry.Values.Actions.Consumed = true;
        Equal(true, f.Run());
        Equal("C:\\scenario.folder\\variant.GER", f.Briefing!.Resource);
        Equal(new ScenarioBriefingArguments("Authored scenario", 17, "date:149", "date:2000"), f.Briefing.Arguments);
        Sequence(new[] { 149, 2000 }, f.Calendar);
        Sequence(new[] { "resource:C:\\scenario.folder\\variant.GER", "briefing", "civilization", "difficulty", "gender", "leader" }, f.Calls);
        Equal(CivilizationSet.Only(6), w.Globals.HumanPlayers); Equal((sbyte)6, w.Globals.PlayerCiv); Equal(6, w.Multiplayer.LocalHuman);
        Equal((sbyte)6, w.Globals.TurnCiv); Equal((byte)3, w.Multiplayer.Saved.ResumeCiv); Equal(3, w.Multiplayer.ResumeCiv);
        Equal(Difficulty.Prince, w.Globals.Difficulty); Equal(false, w.Globals.GameOptions.Tutorial); Equal(false, w.Globals.GameOptions.CheatMode);
        Equal(false, w.Globals.GameOptions.Sound); Equal(remembered.DisabledMessages, w.Globals.MessageOptions); Equal(remembered, p.OrdinaryPreferences);
        Equal(true, w.Civilizations[6].Flags.FemaleLeader); Equal(true, p.Rules.Leaders[6].Female);
        Equal("Selected leader", CivilizationText.Leader(w, p.Rules, 6)); Equal("Selected leader", w.Names[6].Leader);
        for (int g = 0; g < 7; ++g)
        {
            Equal(new LeaderText("Default male " + g), p.Rules.Leaders[6].Titles[g][0]);
            Equal(new LeaderText("Default female " + g), p.Rules.Leaders[6].Titles[g][1]);
        }
        Equal((short)1, w.Multiplayer.Saved.ResumeEvent); Equal(1, w.Multiplayer.ResumeEvent);
        Equal(scenario, w.Scenario); Equal(123, w.Civilizations[1].Gold); Equal(entry, w.Events.Collection.At(0)); Equal(true, entry.Values.Actions.Consumed);
    }

    private static void ScenarioSetupBriefing()
    {
        foreach (int branch in Enumerable.Range(0, 5))
        {
            using var f = new ScenarioSetupFixture(); var w = f.World;
            w.Scenario.MaximumTurns = 30; w.Scenario.YearIncrement = -12; w.Scenario.StartYear = -100;
            w.Entities.Units.SetEnd(1); w.Entities.Units.Storage[0] = new() { Token = new(15), Owner = new(1), Type = new(23) };
            w.Globals.ActiveUnit = branch == 4 ? new UnitSlot(1) : new UnitSlot(0);
            if (branch == 2) w.Entities.Units.Storage[0].Token = default;
            if (branch == 3) w.Entities.Units.Storage[0].Owner = new(3);
            ScenarioBriefingArguments? prepared = null;
            f.Services = f.Services with
            {
                LoadBriefing = (_, arguments) => { prepared = arguments; return branch != 1; },
                ShowBriefing = b => { f.Briefing = b; return -1; }
            };
            Equal(false, f.Run("C:\\scenario.folder\\without-extension"));
            Equal("C:\\scenario.folder\\without-extension.GER", f.Briefing!.Resource);
            Equal(branch != 1, f.Briefing.Authored); Equal(branch == 0 ? (int?)23 : null, f.Briefing.UnitType);
            Equal(new ScenarioBriefingArguments("Authored scenario", 17, "date:19", "date:259"), prepared);
            Equal(true, ReferenceEquals(prepared, f.Briefing.Arguments)); // S01 §3: fallback reuses all prepared arguments.
            Sequence(new[] { 19, 259 }, f.Calendar); Equal(3, w.Multiplayer.LocalHuman); Equal(0, f.Calls.Count);
        }
    }

    private static void ScenarioSetupRetries()
    {
        using var f = new ScenarioSetupFixture(); int levels = 0, genders = 0, names = 0;
        f.Services = f.Services with
        {
            ChooseDifficulty = current => { ++levels; Equal(levels == 1 ? Difficulty.King : levels == 2 ? Difficulty.Chieftain : Difficulty.Deity, current); return levels == 1 ? 0 : 5; },
            ChooseGender = current => { ++genders; Equal(genders == 3 ? Gender.Female : Gender.Male, current); return genders == 1 ? -1 : genders == 2 ? 1 : 0; },
            ChooseLeader = current =>
            {
                ++names; Equal("Male6", current); Equal(names == 1, f.World.Civilizations[6].Flags.FemaleLeader);
                return new(names != 1, string.Concat(Enumerable.Repeat("𐐀", 23)));
            }
        };
        Equal(true, f.Run()); Equal(3, levels); Equal(3, genders); Equal(2, names);
        Equal(false, f.World.Globals.GameOptions.Tutorial); Equal(false, f.World.Civilizations[6].Flags.FemaleLeader);
        Equal(23, f.World.Names[6].Leader.EnumerateRunes().Count()); Equal(2, f.Calendar.Count);
        Equal(1, f.Calls.Count(s => s == "briefing")); Equal(1, f.Calls.Count(s => s == "civilization"));
        foreach (string cancel in new[] { "civilization", "difficulty", "after-name" })
        {
            using var other = new ScenarioSetupFixture(); int asks = 0;
            other.Services = other.Services with
            {
                ChooseCivilization = _ => cancel == "civilization" ? -1 : 6,
                ChooseDifficulty = _ => cancel == "difficulty" || ++asks > 1 ? -1 : 0,
                ChooseLeader = _ => new(false, "ignored")
            };
            Equal(false, other.Run()); Equal(cancel == "civilization" ? 3 : 6, other.World.Multiplayer.LocalHuman);
            Equal(cancel == "after-name", other.World.Civilizations[6].Flags.FemaleLeader);
            Equal((short)0, other.World.Multiplayer.Saved.ResumeEvent); Equal(0, other.World.Multiplayer.ResumeEvent);
        }
    }

    private static void ScenarioSetupAdmission()
    {
        using (var f = new ScenarioSetupFixture())
        {
            f.Services = f.Services with { ChooseCivilization = _ => 2 };
            Throws<ArgumentOutOfRangeException>(() => f.Run()); Equal(3, f.World.Multiplayer.LocalHuman);
            Equal(CivilizationSet.Only(3), f.World.Globals.HumanPlayers); Equal((byte)0, f.World.Multiplayer.Saved.ResumeCiv);
        }
        foreach (string fault in new[] { "difficulty", "gender", "long-name", "nul-name" })
        {
            using var f = new ScenarioSetupFixture();
            f.Services = f.Services with
            {
                ChooseDifficulty = _ => fault == "difficulty" ? 6 : 0,
                ChooseGender = _ => fault == "gender" ? 2 : 1,
                ChooseLeader = _ => new(true, fault == "long-name" ? new string('a', 24) : "bad\0name")
            };
            Throws<ArgumentOutOfRangeException>(() => f.Run()); Equal(6, f.World.Multiplayer.LocalHuman);
            Equal("Stored 6", f.World.Names[6].Leader); Equal((short)0, f.World.Multiplayer.Saved.ResumeEvent);
            Equal(fault is "long-name" or "nul-name", f.World.Civilizations[6].Flags.FemaleLeader);
        }
        using var active = new ScenarioSetupFixture(); active.Runtime.BeginClientSession(new());
        Throws<InvalidOperationException>(() => active.Run()); Equal(0, active.Calendar.Count);
    }

    private static void ScenarioSetupAfterRetainedLoad()
    {
        using var f = new RetainedLoadFixture();
        using (var load = f.Begin())
        {
            Equal(true, load.Resume() is ScenarioText); Equal(17, f.World.Civilizations[1].Gold);
            Equal(null, load.Resume(new(0))); Equal(true, load.Completed);
        }
        var entry = f.World.Events.Collection.At(0); Equal(true, entry.Values.Actions.Consumed);
        Equal(false, f.World.Entities.Units.Storage[0].Token.Occupied); Equal(true, f.Load.File.Trace.Contains("title"));
        f.Load.File.Runtime.EndClientSession();
        var options = f.Load.File.Runtime.Process.OrdinaryPreferences;
        var services = new ScenarioPlayerSetupServices(
            year => year.ToString(CultureInfo.InvariantCulture), (_, _) => false,
            briefing => { Equal(17, f.World.Civilizations[1].Gold); Equal(false, briefing.Authored); return 0; },
            choices => { Sequence(new[] { 1 }, choices.Select(c => c.Civilization)); return 1; },
            _ => 0, _ => 0, _ => new(true, "Scenario ruler"));
        Equal(true, ScenarioPlayerSetup.Select(f.Load.File.Runtime, f.Load.Dialog.ChosenPath, "TXT", ClassicCalendar, services));
        Equal(17, f.World.Civilizations[1].Gold); Equal(entry, f.World.Events.Collection.At(0)); Equal(true, entry.Values.Actions.Consumed);
        Equal(options, f.Load.File.Runtime.Process.OrdinaryPreferences); Equal(true, f.World.Globals.GameOptions.Tutorial);
        Equal("Scenario ruler", CivilizationText.Leader(f.World, f.Load.File.Runtime.Process.Rules, 1));
    }
}
