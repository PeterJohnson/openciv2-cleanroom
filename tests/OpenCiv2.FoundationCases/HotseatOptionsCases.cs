using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class HotseatOptionsFixture : IHotseatOptionsInteraction, IDisposable
    {
        public PlayerFixture Game { get; }
        private readonly bool ownsGame;
        public SessionRuntime Runtime => Game.Runtime;
        public Func<SetupMultiplayerChoices, bool, SetupMultiplayerResponse> Options = (_, _) => new(0, new());
        public Func<short, int> Timer = _ => 0;
        public Func<string, SetupTimerTextResponse> Custom = _ => throw new Exception("Unexpected custom timer");
        public HotseatOptionsFixture(PlayerFixture? game = null)
        {
            Game = game ?? new();
            ownsGame = game is null;
            Runtime.World.Globals.Multiplayer = GameMode.Hotseat;
            Runtime.Process.MultiplayerPreferences.SetDefaults();
        }
        public int ChooseDifficulty(Difficulty remembered) => Game.ChooseDifficulty(remembered);
        public SetupNumericChoice ChooseOpponents(short remembered) => Game.ChooseOpponents(remembered);
        public SetupNumericChoice ChooseBarbarians(short remembered) => Game.ChooseBarbarians(remembered);
        public int ChooseRules(RuleSelection remembered) => Game.ChooseRules(remembered);
        public SetupAdvancedResponse ChooseAdvanced(SetupAdvancedChoices defaults) => Game.ChooseAdvanced(defaults);
        public int ChooseAcceleration(AccelerationYears years, short remembered) => Game.ChooseAcceleration(years, remembered);
        public SetupMultiplayerResponse ChooseMultiplayer(SetupMultiplayerChoices defaults, bool simultaneousAvailable)
        { Game.Visits.Add("multiplayer"); return Options(defaults, simultaneousAvailable); }
        public int ChooseTimer(short remembered) { Game.Visits.Add("timer"); return Timer(remembered); }
        public SetupTimerTextResponse ChooseCustomTimer(string remembered)
        { Game.Visits.Add("custom-timer"); return Custom(remembered); }
        public PlayerSetupResult Run(GameplayRandom? random = null, WorldSource source = WorldSource.Generated, bool simultaneous = false)
        {
            random ??= PlayerChoices();
            var result = HotseatOptionsSetup.Select(Runtime, random, "hotseat", source, ClassicCalendar, this, simultaneous);
            random.RequireChoicesConsumed(); return result;
        }
        public void Dispose() { if (ownsGame) { Game.Dispose(); } }
    }

    // N03 §11 setup branch, without network voting or in-game scheduling.
    private static void SetupTimerOrdinary()
    {
        foreach (var (choice, limit) in new[] { (0, 0), (1, 30000), (2, 60000), (3, 120000), (4, 180000), (5, 300000), (7, 9876), (65542, 9876) })
        {
            using var f = new HotseatOptionsFixture();
            f.Runtime.World.Multiplayer.Saved.TurnTimeLimit = 9876;
            f.Timer = _ => choice;
            Equal(true, SetupTurnTimer.Select(f.Runtime, f));
            Equal(limit, f.Runtime.World.Multiplayer.Saved.TurnTimeLimit);
            Equal(unchecked((short)choice), f.Runtime.Process.MultiplayerPreferences.Timer);
            Equal("60", f.Runtime.Process.MultiplayerPreferences.CustomTimer);
        }
        using var cancelled = new HotseatOptionsFixture(); cancelled.Runtime.Process.MultiplayerPreferences.Timer = 3;
        cancelled.Runtime.World.Multiplayer.Saved.TurnTimeLimit = 4321; cancelled.Timer = _ => -1;
        Equal(false, SetupTurnTimer.Select(cancelled.Runtime, cancelled));
        Equal((short)3, cancelled.Runtime.Process.MultiplayerPreferences.Timer);
        Equal(4321, cancelled.Runtime.World.Multiplayer.Saved.TurnTimeLimit);
    }

    private static void SetupTimerCustomAndAutoplay()
    {
        using var f = new HotseatOptionsFixture(); int input = 0;
        f.Timer = _ => 6;
        string[] text = ["-32769", "-2", "9", "3601", "0xA"];
        f.Custom = remembered =>
        {
            Equal("60", remembered);
            if (input == 1) { Equal(true, f.Runtime.World.Multiplayer.Saved.AutoplayActive); Equal((short)-32767, f.Runtime.World.Multiplayer.Saved.AutoplayTurns); }
            if (input == 2) { Equal(false, f.Runtime.World.Multiplayer.Saved.AutoplayActive); Equal((short)2, f.Runtime.World.Multiplayer.Saved.AutoplayTurns); }
            return new(0, text[input++]);
        };
        Equal(true, SetupTurnTimer.Select(f.Runtime, f)); Equal(5, input);
        Equal(10000, f.Runtime.World.Multiplayer.Saved.TurnTimeLimit); Equal("60", f.Runtime.Process.MultiplayerPreferences.CustomTimer);
        f.Custom = _ => new(6, "3600"); Equal(true, SetupTurnTimer.Select(f.Runtime, f));
        Equal(3600000, f.Runtime.World.Multiplayer.Saved.TurnTimeLimit); Equal("3600", f.Runtime.Process.MultiplayerPreferences.CustomTimer);
    }

    private static void SetupTimerRetryAndMissingText()
    {
        using var f = new HotseatOptionsFixture(); f.Runtime.Process.MultiplayerPreferences.Timer = 4;
        int menus = 0, inputs = 0;
        f.Timer = remembered => { Equal((short)4, remembered); ++menus; return 6; };
        f.Custom = _ => ++inputs == 1 ? new(-1, "45") : new(0, null);
        Equal(true, SetupTurnTimer.Select(f.Runtime, f)); Equal(2, menus); Equal(45000, f.Runtime.World.Multiplayer.Saved.TurnTimeLimit);
        Equal("60", f.Runtime.Process.MultiplayerPreferences.CustomTimer);
        f.Timer = _ => 6; f.Custom = _ => new(0, null);
        Throws<InvalidOperationException>(() => SetupTurnTimer.Select(f.Runtime, f));
        Equal(true, SetupTurnTimer.Select(f.Runtime, f, "120")); Equal(120000, f.Runtime.World.Multiplayer.Saved.TurnTimeLimit);
        f.Custom = _ => new(0, null, Available: false);
        Equal(false, SetupTurnTimer.Select(f.Runtime, f)); Equal((short)6, f.Runtime.Process.MultiplayerPreferences.Timer);
        // Cancelling the outer menu retains autoplay effects from earlier custom input.
        menus = inputs = 0; f.Runtime.Process.MultiplayerPreferences.Timer = 2;
        f.Timer = remembered => { Equal((short)2, remembered); return ++menus == 1 ? 6 : -1; };
        f.Custom = _ => ++inputs == 1 ? new(0, "-7") : new(-1, null);
        Equal(false, SetupTurnTimer.Select(f.Runtime, f)); Equal(true, f.Runtime.World.Multiplayer.Saved.AutoplayActive);
        Equal((short)7, f.Runtime.World.Multiplayer.Saved.AutoplayTurns); Equal(120000, f.Runtime.World.Multiplayer.Saved.TurnTimeLimit);
    }

    private static void HotseatOptionsPublishedSettings()
    {
        foreach (bool simultaneous in new[] { false, true })
        {
            using var f = new HotseatOptionsFixture(); var w = f.Runtime.World;
            f.Runtime.Process.MultiplayerPreferences.Simultaneous = true;
            w.Multiplayer.Saved.Simultaneous = true;
            int options = 0, timers = 0;
            f.Options = (defaults, gate) =>
            {
                Equal(simultaneous, gate); Equal(simultaneous && options == 0, w.Multiplayer.Saved.Simultaneous);
                Equal(options == 0 ? new SetupMultiplayerChoices(Simultaneous: true) : new(true, true, true, true, true, true, !simultaneous), defaults);
                ++options; return new(0, new(true, true, true, true, true, true, false));
            };
            f.Timer = _ =>
            {
                Equal(false, w.Multiplayer.Saved.ChatFromStart); Equal(false, w.Multiplayer.Saved.Simultaneous);
                Equal(true, f.Runtime.Process.MultiplayerPreferences.ChatFromStart);
                Equal((short)1, w.Multiplayer.Saved.ShowHumanStarts);
                Equal(true, w.Multiplayer.Saved.DoubleProduction); Equal(true, w.Multiplayer.Saved.DoubleMovement);
                return ++timers == 1 ? -1 : 2;
            };
            Equal(new PlayerSetupResult(true), f.Run(simultaneous: simultaneous)); Equal(2, options);
            Equal(60000, w.Multiplayer.Saved.TurnTimeLimit);
            Sequence(new[] { "difficulty", "opponents", "barbarians", "rules", "multiplayer", "timer", "multiplayer", "timer" }, f.Game.Visits);
            Equal(0, w.Globals.HumanPlayers.Count); Equal(0, w.Globals.CivsAlive.Count);
            Equal(false, f.Runtime.Active);
        }
    }

    private static void HotseatOptionsNavigation()
    {
        foreach (string cancel in new[] { "opponents", "barbarians", "rules", "advanced", "multiplayer" })
        {
            using var f = new HotseatOptionsFixture(); int visits = 0, difficulties = 0;
            f.Game.Difficulty = _ => ++difficulties == 1 ? 2 : -1;
            if (cancel == "opponents") { f.Game.Opponents = _ => new SetupNumericChoice.Selected(-1); }
            if (cancel == "barbarians") { f.Game.Barbarians = _ => new SetupNumericChoice.Selected(-1); }
            if (cancel == "rules") { f.Game.Rules = _ => -1; }
            if (cancel == "advanced")
            {
                f.Game.Rules = _ => ++visits == 1 ? 1 : -1;
                f.Game.Advanced = _ => new(-1, null!); // Cancel must not read unavailable checks.
            }
            if (cancel == "multiplayer") { f.Options = (_, _) => new(-1, null!); f.Game.Rules = _ => ++visits == 1 ? 0 : -1; }
            Equal(new PlayerSetupResult(), f.Run()); Equal(2, difficulties);
            if (cancel is "rules" or "advanced" or "multiplayer") { Equal(GameRules.Normal, f.Runtime.World.Globals.Rules); }
            Equal(false, f.Game.Visits.Contains("gender")); Equal(false, f.Game.Visits.Contains("timer"));
        }
        using var names = new HotseatOptionsFixture(); var leader = names.Runtime.Process.Rules.Leaders[0];
        leader.LeaderName = leader.LeaderName with { Custom = true }; leader.Plural = leader.Plural with { Custom = true };
        leader.Titles[3][1] = leader.Titles[3][1] with { Custom = true };
        names.Game.Difficulty = _ =>
        {
            Equal(false, leader.LeaderName.Custom); Equal(false, leader.Plural.Custom); Equal(false, leader.Titles[3][1].Custom);
            Throws<InvalidOperationException>(() => names.Runtime.PrepareNewGame()); return -1;
        };
        Equal(false, names.Run().Accepted); names.Runtime.PrepareNewGame();
    }

    private static void HotseatOptionsAdvancedRetention()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new HotseatOptionsFixture(); int rules = 0, options = 0;
            f.Runtime.Process.OrdinaryPreferences.AcceleratedStart = 1;
            f.Game.Rules = _ => ++rules == 1 ? 1 : 0;
            f.Game.Advanced = _ => new(0, new(true, true, true, true, true, true));
            f.Game.Acceleration = (years, remembered) =>
            { Equal(new AccelerationYears(4000, 3000, 2000), years); Equal((short)1, remembered); return accepted ? 2 : -1; };
            f.Options = (_, _) => new(accepted && ++options == 1 ? -1 : 0, new());
            Equal(new PlayerSetupResult(true, true, accepted ? 2 : 0), f.Run()); Equal(2, rules);
            Equal(GameRules.Normal, f.Runtime.World.Globals.Rules);
            Equal((short)(accepted ? 2 : 1), f.Runtime.Process.OrdinaryPreferences.AcceleratedStart);
            Equal(true, f.Runtime.Process.OrdinaryPreferences.Rules.Bloodlust);
        }
        foreach (var source in new[] { WorldSource.Generated, WorldSource.PremadeFlat, WorldSource.PremadeCylindrical })
        {
            using var f = new HotseatOptionsFixture(); f.Game.Rules = _ => 1;
            f.Runtime.Process.OrdinaryPreferences.Rules.FlatWorld = false;
            f.Game.Advanced = defaults =>
            {
                Equal(source == WorldSource.PremadeFlat, defaults.FlatWorld);
                return new(0, new(FlatWorld: true));
            };
            Equal(true, f.Run(source: source).Accepted); Equal(true, f.Runtime.World.Globals.Rules.FlatWorld);
            Equal(source == WorldSource.Generated, f.Runtime.Process.OrdinaryPreferences.Rules.FlatWorld);
        }
    }

    private static void HotseatOptionsRandomChoices()
    {
        for (int level = 0; level < 6; ++level)
        {
            using var f = new HotseatOptionsFixture(); f.Game.Difficulty = _ => level;
            f.Game.Opponents = _ => new SetupNumericChoice.Random(); f.Game.Barbarians = _ => new SetupNumericChoice.Random();
            int modulus = level is >= 2 and <= 4 ? 3 : 2;
            var random = PlayerChoices(
                Choice.Create(new("N01.setup.opponent-count", "hotseat/0"), new SamplingLaw.PrimaryModulo(5), ChoiceCode.Primary(4)),
                Choice.Create(new("N01.setup.barbarians", "hotseat/0"), new SamplingLaw.PrimaryModulo(modulus), ChoiceCode.Primary(2)));
            Equal(true, f.Run(random).Accepted); Equal((byte)6, f.Runtime.World.Globals.NumEnemies);
            Equal((byte)(2 % modulus + (level < 2 ? level : level < 5 ? 1 : 2)), f.Runtime.World.Globals.BarbarianActivity);
            Equal((short)0, f.Runtime.Process.OrdinaryPreferences.Opponents); Equal((short)2, f.Runtime.Process.OrdinaryPreferences.Barbarians);
        }
    }
}
