using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class HotseatWorldFixture : IDisposable
    {
        public EntryFixture Game { get; } = new();
        public SessionRuntime Runtime => Game.Runtime;
        public HotseatOptionsFixture Options { get; }
        public RosterFixture Roster { get; }
        public HotseatWorldEntryServices Services;
        public EntryPreferences Preferences { get; } = new();
        public HotseatWorldFixture(bool flat = false)
        {
            ConfigureGeneratedPlay(Game, flat);
            Game.Players.Advanced = _ => new(0, new(FlatWorld: flat, NoRestart: true));
            Options = new(Game.Players); Roster = new(Game.Players);
            Roster.Tribe = (player, _, _) => player;
            var common = Game.Services;
            Services = new(common.ResetSource, common.LoadContent, common.Size, common.ChooseMap, common.Premade,
                common.Parameters with { Preferences = Preferences }, Options, Roster, common.StopMenuSound,
                common.Generation!, common.Acceleration);
        }
        public ClassicHotseatWorldEntry Open(GameplayRandom random) => new(Runtime, Game.Files, random,
            "hotseat-world", ClassicCalendar, Services);
        public void Dispose() => Game.Dispose();
    }

    // N04 §2 composes real W02/F05/V01 children; the fixture supplies only rules, choices and I/O.
    private static void HotseatWorldGenerated()
    {
        foreach (bool flat in new[] { false, true })
            foreach (bool custom in new[] { false, true })
            {
                using var f = new HotseatWorldFixture(flat);
                f.Runtime.Process.OrdinaryPreferences.Science = f.Runtime.Process.OrdinaryPreferences.Tax = 8;
                f.Options.Timer = _ => 2;
                using var entry = f.Open(new(99, "hotseat-world"));
                Equal(true, entry.TryEnter(custom ? NewWorldChoice.Customize : NewWorldChoice.Random));
                var w = f.Runtime.World;
                Equal(true, entry.Completed); Equal(false, entry.Cancelled); Equal(false, f.Runtime.Active);
                Equal(GameMode.Hotseat, w.Globals.Multiplayer); Equal(flat, w.Globals.Rules.FlatWorld);
                Equal(CivilizationSet.Only(1).With(2), w.Globals.HumanPlayers);
                Equal(4, w.Globals.CivsAlive.Count); Equal(w.Globals.CivsAlive, w.Globals.CivsAtStart);
                Equal((short)0, w.Globals.Turn); Equal(60000, w.Multiplayer.Saved.TurnTimeLimit);
                Equal(custom ? 2 : 1, f.Preferences.Snapshots.Count);
                Equal((short)(custom ? 2 : 0), f.Runtime.Process.MultiplayerPreferences.HotseatMenu);
                Equal((short)6, f.Runtime.Process.OrdinaryPreferences.Science);
                Equal((short)4, f.Runtime.Process.OrdinaryPreferences.Tax);
                foreach (int civ in new[] { 1, 2 })
                {
                    Equal(true, w.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Owner.Value == civ));
                    Equal((byte)6, w.Civilizations[civ].ScienceRate); Equal((byte)4, w.Civilizations[civ].TaxRate);
                }
                Equal(0, w.Entities.Cities.End); Equal(0, entry.Notices.Count);
                Equal("stop-sound", f.Game.Trace[^1]);
                Throws<InvalidOperationException>(() => entry.TryEnter(NewWorldChoice.Random));
                f.Runtime.PrepareNewGame(); // Success released every setup/creation pin.
            }
    }

    private static void HotseatWorldRetryRetention()
    {
        using var f = new HotseatWorldFixture();
        var choices = new List<Choice>();
        for (int attempt = 0; attempt < 2; ++attempt)
            for (int i = 0; i < 5; ++i)
                choices.Add(Choice.Create(new(WorldChoiceSites[i], $"hotseat-world/attempt/{attempt}/parameters"),
                    new SamplingLaw.PrimaryModulo(3), ChoiceCode.Primary(attempt + i)));
        var random = new GameplayRandom(new ControlledChoices(new(choices)), "retry");
        f.Roster.Count = (_, _) => -1;
        using var entry = f.Open(random);
        var world = f.Runtime.World;
        world.Events.Loaded = true;
        Equal(false, entry.TryEnter(NewWorldChoice.Random));
        Equal(false, world.Events.Loaded); Equal(0, f.Preferences.Snapshots.Count);
        Equal((byte)2, world.Globals.NumEnemies); Equal((short)4, f.Runtime.Process.OrdinaryPreferences.Opponents);
        world.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("retained", 8));
        f.Game.Files.LoadedFilename = "accepted scratch";
        f.Game.Files.Text.Working = f.Game.Files.Text.Search = "scenario";
        f.Game.Players.Difficulty = _ => -1;
        Equal(false, entry.TryEnter(NewWorldChoice.Random)); random.RequireChoicesConsumed();
        Equal(true, ReferenceEquals(world, f.Runtime.World));
        Equal("retained", world.Multiplayer.Saved.Passwords[3]);
        Equal("accepted scratch", f.Game.Files.LoadedFilename);
        Equal("home", f.Game.Files.Text.Search); Equal("home", f.Game.Files.Text.Working);
        Equal(2, f.Game.Trace.Count(t => t == "rules"));
        Equal(false, entry.Completed); Equal(false, entry.Cancelled);
        Throws<InvalidOperationException>(() => f.Runtime.PrepareNewGame());
        entry.Dispose(); Equal(true, entry.Cancelled); f.Runtime.PrepareNewGame();
        using var continued = new HotseatWorldFixture();
        var resumedRandom = new GameplayRandom(99, "hotseat-world");
        using var resumed = continued.Open(resumedRandom);
        continued.Game.Players.Difficulty = _ => -1;
        Equal(false, resumed.TryEnter(NewWorldChoice.Random));
        var candidate = continued.Runtime.World;
        ulong previousDraws = resumedRandom.Draws;
        continued.Game.Players.Difficulty = _ => 2;
        Equal(true, resumed.TryEnter(NewWorldChoice.Customize));
        Equal(true, ReferenceEquals(candidate, continued.Runtime.World));
        Equal(true, resumedRandom.Draws > previousDraws);
        Equal(2, continued.Preferences.Snapshots.Count);

    }

    private static void HotseatWorldCancellationPrefixes()
    {
        foreach (string stage in new[] { "size", "map", "map-read", "parameter" })
        {
            using var f = new HotseatWorldFixture();
            var choice = stage.StartsWith("map", StringComparison.Ordinal) ? NewWorldChoice.Premade
                : stage == "parameter" ? NewWorldChoice.Customize : NewWorldChoice.Random;
            if (stage == "size") { f.Game.Size.Preset = _ => new WorldSizeChoice.Preset(-1); }
            if (stage == "map") { f.Game.SelectedMap = null; }
            if (stage == "map-read") { f.Game.MapBytes = [1, 2]; }
            if (stage == "parameter")
            {
                f.Services = f.Services with
                {
                    Parameters = f.Services.Parameters with
                    { Choose = (p, _) => new WorldParameterChoice.Selected(p == WorldParameter.Climate ? -1 : 2) }
                };
            }
            var random = PlayerChoices(); using var entry = f.Open(random);
            Equal(false, entry.TryEnter(choice)); random.RequireChoicesConsumed();
            Equal(0, f.Preferences.Snapshots.Count); Equal(false, f.Game.Trace.Contains("stop-sound"));
            Equal(false, f.Game.Players.Visits.Contains("difficulty"));
            if (stage == "parameter") { SetupParametersEqual([1, 1, 0, -2, 0], f.Runtime); }
            if (stage == "map-read") { Equal("map-failure", f.Game.Trace[^1]); }
        }
    }

    private static void HotseatWorldPremade()
    {
        using var source = new HotseatWorldFixture(true);
        using (var generated = source.Open(new(99, "hotseat-world")))
        { Equal(true, generated.TryEnter(NewWorldChoice.Random)); }
        var map = source.Runtime.World.Map;
        var tiles = map.Tiles.ToArray().Select(StateConversion.ToStored).ToArray();
        var absent = new OwnedList<short>(Enumerable.Repeat((short)-1, RuleLimits.Tribes));
        var bytes = ClassicFiles.EncodeRawMap(new(new MapHeader
        { Width = (short)map.Geometry.Width, Height = (short)map.Geometry.Height, Topology = 1, Seed = 29 },
            absent, absent, new(tiles), OwnedList<byte>.Empty));
        using var f = new HotseatWorldFixture();
        f.Game.MapBytes = bytes;
        f.Game.Players.Advanced = defaults => { Equal(true, defaults.FlatWorld); return new(0, defaults with { NoRestart = true }); };
        using var entry = f.Open(new(120, "hotseat-premade"));
        Equal(true, entry.TryEnter(NewWorldChoice.Premade));
        var imported = f.Runtime.World.Map;
        Equal(map.Geometry.Width, imported.Geometry.Width); Equal(map.Geometry.Height, imported.Geometry.Height);
        Equal((ushort)29, imported.PatternSeed);
        Sequence(map.Tiles.ToArray().Select(t => t.Terrain), imported.Tiles.ToArray().Select(t => t.Terrain));
        Equal(true, f.Runtime.World.Globals.Rules.FlatWorld);
        Equal(false, f.Game.Trace.Contains("size")); Equal(true, f.Game.Trace.Contains("close-map"));
        Equal(true, f.Game.Files.RecordBytes!.Map!.BelongsTo(imported));
        Equal(1, f.Preferences.Snapshots.Count); Equal((short)1, f.Runtime.Process.MultiplayerPreferences.HotseatMenu);
        Equal(2, f.Runtime.World.Globals.HumanPlayers.Count);
    }

    private static void HotseatWorldAccelerationAndIsolation()
    {
        using var f = new HotseatWorldFixture();
        var definitions = f.Game.Input.Definitions;
        var units = definitions.Units.ToArray();
        foreach (int type in new[] { 0, 2, 3, 4, 5, 6, 15, 16, 17 })
        {
            units[type] = units[type] with
            {
                Role = type == 0 ? RuleRole.Settle : type == 3 ? RuleRole.Defend : RuleRole.Attack,
                Prerequisite = AdvanceReference.None,
                CostRows = 2,
                HitPoints = 10,
                Movement = 3,
                Attack = 1,
                Defense = 2
            };
        }
        f.Game.Input = f.Game.Input with
        {
            Definitions = definitions with { Units = new(units) },
            MovementPoints = new(units.Select(u => (int)u.Movement / 3))
        };
        f.Game.Players.Advanced = _ => new(0, new(AcceleratedStartup: true, NoRestart: true));
        f.Game.Players.Acceleration = (_, _) => 1;
        string? expected = null; ulong draws = 0;
        for (int run = 0; run < 2; ++run)
        {
            var random = new GameplayRandom(99, "hotseat-world");
            using var entry = f.Open(random);
            Equal("", f.Game.Files.LoadedFilename); Equal(0, f.Runtime.World.Multiplayer.Saved.TurnTimeLimit);
            Equal("", f.Runtime.World.Multiplayer.Saved.Passwords[2]);
            Equal(true, entry.TryEnter(NewWorldChoice.Customize));
            var w = f.Runtime.World;
            Equal((short)21, w.Globals.Turn); Equal(true, w.Entities.Cities.End >= 3);
            foreach (int civ in new[] { 1, 2 })
            { Equal(true, w.Entities.Cities.Scanned.ToArray().Any(c => c.Token.Occupied && c.Owner.Value == civ)); }
            var snapshot = AccelerationSnapshot(w);
            if (run == 0) { expected = snapshot; draws = random.Draws; }
            else { Equal(expected!, snapshot); Equal(draws, random.Draws); }
            w.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("old password", 8));
            w.Multiplayer.Saved.Introduced[2] = 1; w.Multiplayer.Saved.TurnTimeLimit = 999;
            w.Globals.Turn = 500; w.Civilizations[2].Gold = 1000; f.Game.Files.LoadedFilename = "old game";
        }
    }

    private static void HotseatWorldFailures()
    {
        foreach (bool cancel in new[] { false, true })
        {
            using var f = new HotseatWorldFixture(); using var cancellation = new CancellationTokenSource();
            f.Services = f.Services with
            {
                Cancellation = cancellation.Token,
                StopMenuSound = () =>
            {
                Equal(1, f.Preferences.Snapshots.Count); Equal(2, f.Runtime.World.Globals.HumanPlayers.Count);
                if (cancel) { cancellation.Cancel(); } else { throw new IOException("menu sound failed"); }
            }
            };
            using var entry = f.Open(new(99, "hotseat-world"));
            if (cancel) { Throws<OperationCanceledException>(() => entry.TryEnter(NewWorldChoice.Random)); }
            else { Throws<IOException>(() => entry.TryEnter(NewWorldChoice.Random)); }
            Equal(true, entry.Cancelled); Equal(false, entry.Completed);
            Equal(false, f.Runtime.World.Map.Allocated); Equal(2, f.Runtime.World.Globals.HumanPlayers.Count);
            Throws<InvalidOperationException>(() => entry.TryEnter(NewWorldChoice.Random));
            f.Runtime.PrepareNewGame();
        }
        using var rejected = new HotseatWorldFixture();
        rejected.Runtime.World.Map.Allocate(new(80, 50));
        foreach (var mode in new[] { GameMode.Email, GameMode.Tcp })
        {
            rejected.Runtime.World.Globals.Multiplayer = mode;
            Throws<InvalidOperationException>(() => new GeneratedGameInitialization(rejected.Runtime, new(), new(1, "rejected"), "rejected"));
            Throws<InvalidOperationException>(() => new GeneratedGameAcceleration(rejected.Runtime, new(1, "rejected"), "rejected", 0, rejected.Services.Acceleration!));
        }
    }
}
