using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class RosterFixture : IHotseatRosterInteraction, IDisposable
    {
        public PlayerFixture Game { get; }
        private readonly bool ownsGame;
        public SessionRuntime Runtime => Game.Runtime;
        public Func<OwnedList<SetupPlayerCountOption>, short, int> Count = (_, _) => 0;
        public Func<int, OwnedList<SetupAvailableTribe>, int, int?> Tribe = (player, _, _) => player == 0 ? 3 : 0;
        public Func<CivilizationSlot, string, bool, SetupPasswordResponse> Password = (_, _, _) => throw new Exception("Unexpected password");
        public Func<CivilizationSlot, int, OwnedList<SetupTribeOption>, int> Opponent = (_, _, _) => 21;
        public bool CustomNamesRequested { get; set; }
        public bool SessionLost { get; set; }
        public List<int> Players = [];
        public RosterFixture(PlayerFixture? game = null)
        {
            Game = game ?? new(); ownsGame = game is null;
            Runtime.World.Globals.Multiplayer = GameMode.Hotseat; Runtime.World.Globals.NumEnemies = 2;
        }
        public int ChoosePlayerCount(OwnedList<SetupPlayerCountOption> options, short remembered)
        { Game.Visits.Add("count"); return Count(options, remembered); }
        public int ChooseGender(Gender remembered) => Game.ChooseGender(remembered);
        public int? ChooseTribe(int player, OwnedList<SetupAvailableTribe> options, int selected)
        { Players.Add(player); Game.Visits.Add("tribe"); return Tribe(player, options, selected); }
        public SetupPasswordResponse CheckPassword(CivilizationSlot civilization, string leader, bool incorrect) => Password(civilization, leader, incorrect);
        public SetupNameResponse ChooseNames(bool custom, SetupNames current) => Game.ChooseNames(custom, current);
        public SetupTitleResponse ChooseTitles(GovernmentTitles current) => Game.ChooseTitles(current);
        public int ChooseCityStyle(short tribeStyle, short currentOverride) => Game.ChooseCityStyle(tribeStyle, currentOverride);
        public int ChooseOpponentTribe(CivilizationSlot civilization, int opponent, OwnedList<SetupTribeOption> options) => Opponent(civilization, opponent, options);
        public bool Run(bool pick = false, params int[] samples)
        {
            var random = RosterRandom(samples);
            bool result = HotseatRosterSetup.Select(Runtime, random, "roster", 7, pick, this);
            random.RequireChoicesConsumed(); return result;
        }
        public void Dispose() { if (ownsGame) { Game.Dispose(); } }
    }
    private static GameplayRandom RosterRandom(params int[] samples) => PlayerChoices(samples.Select((value, i) =>
        Choice.Create(new("N04.setup.opponent-slot", "roster/" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new SamplingLaw.PrimaryModulo(8), ChoiceCode.Primary(value))).ToArray());

    private static void HotseatPlayerCountChoices()
    {
        for (int maximum = 3; maximum <= 7; ++maximum)
            for (int enemies = 0; enemies <= 7; ++enemies)
            {
                using var f = new RosterFixture(); f.Runtime.World.Globals.NumEnemies = (byte)enemies;
                f.Runtime.Process.MultiplayerPreferences.HotseatPlayers = 5;
                Equal(0, HotseatRosterSetup.ChoosePlayerCount(f.Runtime, maximum, (options, remembered) =>
                {
                    Equal((short)5, remembered); Equal(Math.Max(3, maximum - 1), options.Count);
                    foreach (var option in options)
                    { Equal(option.Choice + 2, option.Players); Equal(enemies is not (>= 1 and <= 5) || option.Choice < enemies, option.Enabled); }
                    return -1;
                }));
                Equal((short)5, f.Runtime.Process.MultiplayerPreferences.HotseatPlayers);
            }
        using var wide = new RosterFixture();
        Equal(65539, HotseatRosterSetup.ChoosePlayerCount(wide.Runtime, 7, (_, _) => 65537));
        Equal((short)1, wide.Runtime.Process.MultiplayerPreferences.HotseatPlayers);
        Equal(unchecked(int.MaxValue + 2), HotseatRosterSetup.ChoosePlayerCount(wide.Runtime, 7, (_, _) => int.MaxValue));
        wide.Runtime.World.Globals.Multiplayer = GameMode.Tcp;
        wide.Runtime.World.Globals.HumanPlayers = CivilizationSet.Only(0).With(1).With(7);
        Equal(2, HotseatRosterSetup.ChoosePlayerCount(wide.Runtime, 7, (_, _) => throw new Exception("Network count asked a local question")));
    }

    private static void HotseatRosterOrdinary()
    {
        using var f = new RosterFixture(); var w = f.Runtime.World;
        f.Runtime.Process.MultiplayerPreferences.HotseatPlayers = 5;
        f.Tribe = (player, choices, selected) =>
        {
            Equal(21, choices.Count); Equal(0, selected);
            if (player == 1)
            {
                Equal(CivilizationSet.Only(4), w.Globals.HumanPlayers);
                Sequence(new[] { 3, 10, 17 }, choices.Where(c => !c.Enabled).Select(c => c.Tribe));
            }
            return player == 0 ? 3 : 0;
        };
        Equal(true, f.Run(false, 0, 4, 1, 2));
        Equal(CivilizationSet.Only(1).With(4), w.Globals.HumanPlayers);
        Equal(CivilizationSet.Only(0).With(1).With(2).With(4), w.Globals.CivsAlive);
        Equal(1, w.Multiplayer.LocalHuman); Equal((sbyte)1, w.Globals.PlayerCiv);
        Equal((short)3, w.Civilizations[4].Tribe); Equal((byte)24, w.Civilizations[4].LeaderPortrait);
        Equal("Female3", w.Names[4].Leader); Equal((short)2, w.Names[4].CityStyle);
        Equal("Female0", w.Names[1].Leader); Equal(true, w.TurnLoopActive); Equal(false, f.Runtime.Active);
        Sequence(new[] { 0, 1 }, f.Players); Equal((short)0, f.Runtime.Process.MultiplayerPreferences.HotseatPlayers);
    }

    private static void HotseatRosterBacktracking()
    {
        using var f = new RosterFixture(); var w = f.Runtime.World;
        int genders = 0, tribes = 0, counts = 0;
        f.Count = (_, _) => { ++counts; return 0; };
        f.Game.Gender = _ => ++genders == 2 ? -1 : 1;
        f.Tribe = (player, _, _) => ++tribes == 1 ? 3 : player == 0 ? 5 : 0;
        Equal(true, f.Run(false, 2)); Equal(1, counts);
        Sequence(new[] { 0, 0, 1 }, f.Players);
        Equal(CivilizationSet.Only(1).With(6), w.Globals.HumanPlayers);
        Equal("Female3", w.Names[4].Leader); Equal(false, f.Runtime.Process.Rules.Leaders[3].LeaderName.Custom);

        using var restart = new RosterFixture(); var r = restart.Runtime.World; counts = genders = 0;
        r.Multiplayer.Saved.ClaimedHumans = -1;
        restart.Count = (_, _) =>
        {
            Equal(0, r.Globals.HumanPlayers.Count); Equal(0, r.Globals.CivsAlive.Count);
            Equal((short)(counts == 0 ? 0 : 4), r.Multiplayer.Saved.ClaimedHumans);
            r.Multiplayer.Saved.ClaimedHumans = 4; ++counts; return 0;
        };
        restart.Game.Gender = _ => ++genders == 1 ? -1 : 0;
        restart.Tribe = (player, choices, _) =>
        { Equal(false, choices[1].Enabled); return player == 0 ? 0 : 2; };
        Equal(true, restart.Run(false, 4)); Equal(2, counts);
        Equal(CivilizationSet.Only(1).With(3), r.Globals.HumanPlayers); Equal((short)4, r.Multiplayer.Saved.ClaimedHumans);
    }

    private static void HotseatRosterPasswords()
    {
        foreach (bool cancel in new[] { false, true })
        {
            using var f = new RosterFixture(); var w = f.Runtime.World; int prompts = 0, tribes = 0;
            w.Multiplayer.LocalHuman = 0x1200; w.Multiplayer.Passwords.Pending[4] = true;
            var passwords = w.Multiplayer.Saved.Passwords.ToArray(); passwords[4] = "Exact"; w.Multiplayer.Saved.Passwords = new(passwords);
            f.Tribe = (player, _, _) => ++tribes == 1 ? 3 : player == 0 ? 1 : 0;
            f.Password = (civ, name, incorrect) =>
            {
                Equal(new CivilizationSlot(4), civ); Equal("Female3", name); Equal(prompts > 0, incorrect);
                Equal(true, w.TurnLoopActive); Equal(true, w.Globals.HumanPlayers.Contains(4)); Equal(0x1204, w.Multiplayer.LocalHuman);
                if (++prompts == 1) { return new(true, "exact"); }
                if (!cancel) { f.CustomNamesRequested = true; }
                return new(!cancel, cancel ? null : "Exact");
            };
            f.Game.Names = (custom, names) => new(SetupNameAction.Accept, names with { Leader = custom ? "Custom ruler" : names.Leader });
            Equal(true, f.Run(false, cancel ? 3 : 2)); Equal(2, prompts);
            Equal(cancel, w.Multiplayer.Passwords.Pending[4]); Equal("Exact", w.Multiplayer.Saved.Passwords[4]);
            Equal(cancel ? CivilizationSet.Only(1).With(2) : CivilizationSet.Only(1).With(4), w.Globals.HumanPlayers);
            Equal(0x1201, w.Multiplayer.LocalHuman);
            // N04 normalizes tribe row 3 because human bit 3 is absent, even
            // though this row was chosen by human 4. The copied names remain.
            if (!cancel) { Equal("Custom ruler", w.Names[4].Leader); Equal(false, f.Runtime.Process.Rules.Leaders[3].Plural.Custom); }
        }
    }

    private static void HotseatRosterNamesAndStyles()
    {
        using var f = new RosterFixture { CustomNamesRequested = true }; var w = f.Runtime.World; int names = 0;
        f.Tribe = (player, _, _) => player == 0 ? 10 : 0;
        f.Game.Names = (_, current) =>
        {
            if (++names == 1) { return new(SetupNameAction.Titles, new("First", "People", "Adjective")); }
            if (names == 2) { Equal(new SetupNames("First", "People", "Adjective"), current); }
            return new(SetupNameAction.Accept, current);
        };
        f.Game.Titles = _ => new(SetupTitleStatus.Accept, new(Enumerable.Range(0, 7).Select(g => "Title" + g)));
        Equal(true, f.Run(false, 2)); Equal("People", w.Names[4].Tribe); Equal("Title6", w.Names[4].Titles[6]);
        Equal(true, f.Runtime.Process.Rules.Leaders[10].Titles[6][1].Custom);
        Equal(false, f.Runtime.Process.Rules.Leaders[10].Titles[6][0].Custom);

        using var empty = new RosterFixture(); int replies = 0, styles = 0;
        empty.Game.Names = (_, current) => ++replies == 1 ? new(SetupNameAction.Cancel, new("", "", "")) : new(SetupNameAction.Accept, current);
        empty.Game.Style = (_, _) => ++styles == 1 ? -1 : 3;
        Equal(true, empty.Run(false, 2)); Equal(4, replies); Equal(3, styles);
        Equal((short)3, empty.Runtime.World.Names[4].CityStyle);
        using var invalid = new RosterFixture(); invalid.Game.Style = (_, _) => 4;
        Throws<ArgumentOutOfRangeException>(() => invalid.Run());
        Equal(CivilizationSet.Only(4), invalid.Runtime.World.Globals.HumanPlayers); Equal("Female3", invalid.Runtime.World.Names[4].Leader);
    }

    private static void HotseatRosterOpponentCancellation()
    {
        using var f = new RosterFixture(); var w = f.Runtime.World; w.Globals.NumEnemies = 4;
        w.PendingLeaderOverrides[3] = 9; w.PendingLeaderOverrides[5] = 12;
        int opponents = 0;
        f.Opponent = (civ, number, choices) =>
        {
            Equal(++opponents, number); Equal(3, choices.Count);
            Equal(true, choices.All(c => c.PreferredColor == civ.Value));
            return number == 1 ? 1 : number == 2 ? 21 : -1;
        };
        Equal(true, f.Run(true, 2, 3, 5)); Equal(3, opponents);
        Equal((sbyte)1, w.PendingLeaderOverrides[2]); Equal((sbyte)9, w.PendingLeaderOverrides[3]); Equal((sbyte)12, w.PendingLeaderOverrides[5]);
        Equal(CivilizationSet.Only(0).With(1).With(2).With(3).With(4).With(5), w.Globals.CivsAlive);
    }

    private static void HotseatOpponentCapturedCountAndNames()
    {
        using var f = new RosterFixture(); var w = f.Runtime.World; var rules = f.Runtime.Process.Rules;
        w.Globals.HumanPlayers = CivilizationSet.Only(1).With(3); w.Globals.NumEnemies = 3;
        foreach (var leader in rules.Leaders)
        {
            leader.LeaderName = leader.LeaderName with { Custom = true }; leader.Plural = leader.Plural with { Custom = true };
            leader.Adjective = leader.Adjective with { Custom = true }; leader.Titles[2][1] = leader.Titles[2][1] with { Custom = true };
        }
        w.Names[4].Tribe = "Retained people"; w.Names[4].Leader = "Retained leader";
        var random = RosterRandom(0, 1, 3, 4, 4, 5, 6); int shown = 0;
        HotseatRosterSetup.ChooseOpponents(f.Runtime, random, "roster", 1, true, (slot, _, options) =>
        {
            ++shown; Equal(new CivilizationSlot(4), slot);
            Equal("Retained people (Retained leader)", options[0].Plural);
            Equal("Retained people (Retained leader)", options[1].Plural);
            w.Globals.HumanPlayers = w.Globals.HumanPlayers.With(5); w.Globals.CivsAlive = w.Globals.CivsAlive.With(6, false);
            return 21;
        });
        random.RequireChoicesConsumed(); Equal(1, shown);
        for (int row = 0; row < 21; ++row)
        {
            bool retained = row is 0 or 1 or 3 or >= 8;
            Equal(retained, rules.Leaders[row].LeaderName.Custom); Equal(retained, rules.Leaders[row].Titles[2][1].Custom);
        }
        // A nonpositive captured-count bound adds no slots and consumes no samples.
        random = RosterRandom(); HotseatRosterSetup.ChooseOpponents(f.Runtime, random, "roster", 8, false, null!);
        random.RequireChoicesConsumed(); Equal(w.Globals.HumanPlayers.With(0), w.Globals.CivsAlive);
    }

    private static void HotseatRosterFailurePrefixes()
    {
        foreach (string failure in new[] { "tribe", "names", "titles", "lost", "titles-lost" })
        {
            using var f = new RosterFixture(); var w = f.Runtime.World; int count = 0, tribes = 0;
            f.Count = (_, _) => ++count == 1 ? 0 : -1;
            f.Tribe = (_, _, _) => ++tribes == 1 && failure == "tribe" ? null : 3;
            f.Game.Gender = _ => tribes == 0 ? 1 : -1;
            f.CustomNamesRequested = failure is "titles" or "titles-lost";
            f.Game.Names = (_, current) =>
            {
                if (failure == "lost") { f.SessionLost = true; }
                return new(failure == "names" ? SetupNameAction.Unavailable : failure is "titles" or "titles-lost" ? SetupNameAction.Titles : SetupNameAction.Accept,
                    current with { Leader = "Uncommitted input" });
            };
            f.Game.Titles = current =>
            {
                if (failure == "titles-lost") { f.SessionLost = true; return new(SetupTitleStatus.Accept, current); }
                return new(SetupTitleStatus.Unavailable, null!);
            };
            Equal(false, f.Run()); Equal(2, count);
            Equal(0, w.Globals.HumanPlayers.Count); Equal(0, w.Globals.CivsAlive.Count);
            Equal(false, f.Runtime.Process.Rules.Leaders[3].LeaderName.Custom);
            if (failure is "titles" or "titles-lost") { Equal("Uncommitted input", w.Names[4].Leader); }
            else if (failure != "tribe") { Equal("Female3", w.Names[4].Leader); }
        }
        using var oversized = new RosterFixture(); oversized.Count = (_, _) => 7;
        Throws<InvalidOperationException>(() => oversized.Run());
        Equal((short)7, oversized.Runtime.Process.MultiplayerPreferences.HotseatPlayers);
        Equal(0, oversized.Players.Count);
    }
}
