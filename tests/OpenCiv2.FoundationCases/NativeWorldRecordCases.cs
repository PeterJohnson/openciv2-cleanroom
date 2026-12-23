using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static GameState NativeRecordWorld()
    {
        var world = new GameState(new());
        world.Globals = new()
        {
            Rules = new() { ExpandedBarbarianTypes = true, NormalCombat = true, Bloodlust = true, NoRestart = true, FlatWorld = true },
            GameOptions = new() { Music = true, Sound = true, Grid = true, EnterClosesCity = true, MouseGoTo = true, Tutorial = true, Advice = true, FastSlide = true, SkipEnemyPauses = true, EnemyMoves = true, Autosave = true, Wait = true, CheatMode = true, WonderMovies = true, Throne = true, Diplomacy = true, AdvanceCivilopedia = true, Council = true, Heralds = true },
            TransientFlags = new() { EndOfTurn = true, CityWindowOpened = true, AttitudeDirty = true },
            MessageOptions = new() { GrowthHalted = true, ImprovementBuilt = true, UnitBuilt = true, InvalidBuild = true, Disorder = true, OrderRestored = true, Celebration = true, FoodLow = true, Pollution = true, ProductionPenalty = true, ZoomToCity = true },
            ShownEventFlags = new() { Aircraft = true, Ships = true, Caravan = true, Government = true, Damage = true, SecondaryDamage = true },
            Status = new() { AiCoordination = true, Won = true, LargeMap = true, SmallMap = true, Cheated = true, Scored = true, ScenarioExport = true, Scenario = true },
            Turn = 71,
            Year = -189,
            FirstLaunchTurn = -1,
            ActiveUnit = new(65535),
            MovingUnit = null,
            Multiplayer = GameMode.Hotseat,
            PlayerCiv = 3,
            SavedCurrentCiv = -1,
            TurnCiv = 4,
            ViewCiv = 2,
            RevealMap = 255,
            BarbarianActivity = 211,
            Difficulty = (Difficulty)(-52),
            CivsAlive = CivilizationSet.Only(0).With(4),
            HumanPlayers = CivilizationSet.Only(3).With(4),
            CivsAtStart = CivilizationSet.Only(7),
            NumEnemies = 77,
            WarmingCounter = -39,
            GlobalWarmings = 127,
            WarmingPollution = -214,
            PollutedTiles = 213,
            PeaceTurns = -313,
            UnitEnd = 2001,
            CityEnd = 237,
            NumAdvances = -72,
            NextHistoryTurn = 32767,
            BestHumanRank = 255,
            WorstHumanRank = 73
        };
        for (int i = 0; i < 100; ++i) { world.Globals.FirstDiscoverer[i] = (byte)(i + 155); world.Globals.AdvanceKnownBy[i] = CivilizationSet.Only(i % 8); }
        for (int i = 0; i < 28; ++i) { world.Globals.WonderCity[i] = (short)(i - 2); }
        world.WorldSetup = new() { Width = -7, Height = 32767 };
        for (int i = 0; i < 5; ++i) { world.WorldSetup.Parameters[i] = int.MinValue + i; }
        world.Scenario = new()
        {
            Flags = new() { RevolutionRestriction = true, ObjectiveVictory = true, WonderObjectives = true, WholeMapReveal = true, GovernmentLock = true, NoConquestTechnology = true, NoPollution = true, HistoricalAi = true },
            Name = "native-record-scenario",
            TechnologyParadigm = -111,
            YearIncrement = -5,
            StartYear = 1000,
            MaximumTurns = 321,
            ObjectiveCiv = -3
        };
        for (int i = 0; i < 4; ++i) { world.Scenario.VictoryThresholds[i] = (short)(i - 333); }
        world.Multiplayer = new()
        {
            LocalHuman = 70000,
            ResumeCiv = -70000,
            ResumeEvent = int.MinValue,
            HotseatParticipants = CivilizationSet.Only(1).With(7),
            NetworkTurnCiv = int.MaxValue,
            NetworkHost = true,
            PlayerCount = -7,
            Handoff = true,
            Vote = new(-13, 70000, uint.MaxValue),
            Saved = new()
            {
                TurnTimeLimit = -99,
                Passwords = new(["secret", "", null!, "密碼"]),
                OpenGame = true,
                KillOnRetirement = true,
                ChatFromStart = true,
                Simultaneous = true,
                ShowHumanStarts = short.MinValue,
                CheatTurnTime = int.MaxValue,
                Emails = new([]),
                ResumeCiv = 255,
                ResumeEvent = -8,
                AutoplayTurns = -9,
                AutoplayActive = true,
                ClaimedHumans = -3,
                DoubleProduction = true,
                DoubleMovement = true
            }
        };
        world.Eliminations.Count = 1;
        world.Eliminations.Names = new(Enumerable.Range(0, 12).Select(i => $"old\0{i}𐐀"));
        for (int i = 0; i < 12; ++i) { world.Eliminations.Turns[i] = (short)(i - 1000); world.Eliminations.Killers[i] = (byte)(i + 12); world.Eliminations.Portraits[i] = (byte)(255 - i); }
        world.Layout.Valid = true;
        for (int i = 0; i < 13; ++i) { world.Layout.Rectangles[i] = new(int.MinValue + i, -70000, 70000, int.MaxValue - i); }
        for (int c = 0; c < 8; ++c)
        {
            world.Globals.PowerRank[c] = (byte)(c + 80); world.Globals.CivByRank[c] = (byte)(c + 90);
            world.PendingLeaderOverrides[c] = (sbyte)(c - 7);
            world.Names[c] = new() { CityStyle = (short)(c - 12), Leader = $"領袖{c}\0\ud800", Tribe = $"Tribe{c}", Adjective = $"adj{c}", Titles = new(["", null!, "title\udfff"]) };
            world.Views[c] = new(c % 2 == 0, c % 3 == 0, new(70000 + c, -70000), (short)(c - 20));
            world.Multiplayer.Saved.Centers[c] = new(-70000, c + 70000); world.Multiplayer.Saved.Introduced[c] = (short)(c % 2 == 0 ? 1 : 0);
            world.Multiplayer.Passwords.Pending[c] = c % 2 != 0; world.Multiplayer.Passwords.Present[c] = c % 3 == 0;
            world.Civilizations[c] = new()
            {
                Flags = new() { Revolution = true, AtWar = true, SenateActive = true, GovernmentChanged = true, EiffelApplied = true, PendingFreeAdvance = true, TradedTechnology = true, HasAllied = true, FemaleLeader = true },
                Gold = int.MinValue + c,
                Tribe = -123,
                ResearchProgress = -324,
                Researching = -5,
                CapitalX = 32767,
                LastCityTurn = -92,
                NumAdvances = 231,
                FutureTechs = 232,
                ResearchCostAdvances = 233,
                ScienceRate = 234,
                TaxRate = 235,
                DiploRandom = 236,
                Government = (Government)(-77),
                SubversionCount = -316,
                Reputation = 247,
                DiploRequestCount = -81,
                MilitaryCount = -111,
                CityCount = 311,
                ShipCount = 355,
                TotalCitySize = -413,
                MilitaryStrength = 65535,
                TotalAttack = -513,
                PopulationMilestone = 619,
                BestShieldSurplus = -727,
                LeaderPortrait = 251,
                ThroneRoomUpgrades = -833,
                SpaceshipFlags = new() { Exists = true, Launched = true, Arrived = true, FusionAtLaunch = true, FirstArrivalVictory = true },
                SpaceshipArrivalYear = -999,
                SpaceshipLaunchYear = 2999,
                SpaceshipPopulation = -1001
            };
            ref var civ = ref world.Civilizations[c];
            for (int i = 0; i < 4; ++i) { civ.WondersByGroup[i] = (byte)(i + 140); }
            for (int i = 0; i < 8; ++i)
            {
                civ.Treaties[i] = new() { Contact = true, Ceasefire = true, Peace = true, Alliance = true, Vendetta = true, HostileIntent = true, BrokenTreaty = true, Embassy = true, NuclearThreat = true, Fighting = true, RecentContact = true, Aggressor = true, SneakAttack = true, War = true, ChangedThisTurn = true, Incident = true, Nuked = true, Tribute = true, ExtendedAggressor = true, Mercenary = true, WarThisTurn = true, CityCaptured = true, MetThisTurn = true, SpyChat = i % 2 == 0, RetainedHighFlags = (byte)(255 - i) };
                civ.Attitude[i] = (byte)(i + 200); civ.AggressionCounter[i] = (byte)(i + 210); civ.ReputationCredit[i] = (sbyte)(i - 60); civ.LastContactTurn[i] = (short)(i - 700);
            }
            for (int i = 0; i < 100; ++i) { civ.AdvanceSource[i] = (byte)(i + 100); civ.Advances = civ.Advances.With(i, (i + c) % 3 == 0); }
            for (int i = 0; i < 62; ++i) { civ.UnitsActive[i] = (byte)(255 - i); civ.UnitsLost[i] = (byte)(i + 22); civ.UnitsInProduction[i] = (byte)(i + 77); }
            for (int i = 0; i < 64; ++i)
            {
                civ.ContinentMilitary[i] = (ushort)(65535 - i); civ.ContinentAttack[i] = (ushort)(i + 30000);
                civ.ContinentCities[i] = (byte)(i + 5); civ.ContinentCitySize[i] = (byte)(i + 15); civ.ContinentTradeUnits[i] = (byte)(i + 25); civ.ContinentPolicy[i] = (byte)(i + 35);
                civ.ContinentFlags[i] = new() { CitiesWithoutPeace = true, CitiesWithPeace = true, MilitaryWithoutPeace = true, MilitaryWithPeace = true, StrongerEnemy = true, SettlementRestrictions = (byte)(255 - i), TransportRequested = true };
            }
            for (int i = 0; i < 7; ++i) { civ.GovernmentScore[i] = (short)(i - 10000); }
            for (int i = 0; i < 10; ++i) { civ.ThroneRoom[i] = (byte)(i + 55); }
            for (int i = 0; i < 6; ++i) { civ.SpaceshipParts[i] = (short)(i - 1333); }
            for (int i = 0; i < 48; ++i) { civ.Goals[i] = new(new(70000 + i, -70000), (sbyte)(i - 50), (sbyte)(i - 100)); }
            for (int i = 0; i < 16; ++i) { civ.StandingGoals[i] = new(new(-70000, 70000 + i), (sbyte)(i - 40), (sbyte)(i - 90)); }
            for (int i = 0; i < 150; ++i) { world.PowerHistory[i][c] = (byte)(i + c * 11); }
            var log = world.Casualties[c]; log.First = 299; log.Next = 1; log.Count = 2; log.Reported = 1;
            for (int i = 0; i < 300; ++i) { log.At(i) = new() { Type = (short)(i - 99), Year = (short)(i + 1900), OpponentColor = (short)(c - 3), Position = new(70000 + i, -70000), OpponentName = $"enemy{c}:{i}\0\ud800" }; }
        }
        world.Names[7] = default; // Null/default list and strings are distinct from empty values.
        return world;
    }

    private static void AssertWorldRecords(GameState source, GameState target)
    {
        Equal(source.Globals, target.Globals); Equal(source.WorldSetup, target.WorldSetup); Equal(source.Multiplayer, target.Multiplayer);
        Equal(source.Eliminations, target.Eliminations); Equal(source.Scenario, target.Scenario); Equal(source.Layout, target.Layout);
        Sequence(source.Civilizations, target.Civilizations); Sequence(source.Names, target.Names);
        Sequence(source.PendingLeaderOverrides, target.PendingLeaderOverrides); Sequence(source.Views, target.Views); Equal(source.PowerHistory, target.PowerHistory);
        for (int c = 0; c < 8; ++c)
        {
            var a = source.Casualties[c]; var b = target.Casualties[c];
            Equal((a.First, a.Next, a.Count, a.Reported), (b.First, b.Next, b.Count, b.Reported));
            for (int i = 0; i < 300; ++i) { Equal(a.At(i), b.At(i)); }
        }
    }

    private static void NativeWorldRecordsOwned()
    {
        var source = NativeRecordWorld(); byte[] bytes = NativeWorldRecordCodec.Encode(source);
        var decoded = NativeWorldRecordCodec.Decode(bytes); var first = new GameState(new()); var second = new GameState(new());
        first.Map.Allocate(new(10, 8)); first.Map.Tiles[0].Region = 57; first.Entities.Units.SetEnd(1); first.Entities.Units.Storage[0].Token = new(975);
        first.Production.SavedStock = 773;
        var lifetime = first.Lifetime; var mapIdentity = first.Map.StorageIdentity; var events = first.Events;
        decoded.Apply(first); decoded.Apply(second); AssertWorldRecords(source, first); AssertWorldRecords(source, second);
        Equal(true, ReferenceEquals(lifetime, first.Lifetime)); Equal(true, ReferenceEquals(mapIdentity, first.Map.StorageIdentity)); Equal(true, ReferenceEquals(events, first.Events));
        Equal((byte)57, first.Map.Tiles[0].Region); Equal(new UnitToken(975), first.Entities.Units.Storage[0].Token); Equal(773, first.Production.SavedStock);
        first.Civilizations[2].AdvanceSource[99] = 0; first.Names[0].Titles = new([]); first.Casualties[7].At(299).OpponentName = "mutated";
        first.Globals.AdvanceKnownBy[99] = default; first.Multiplayer.Saved.Passwords = new([]); first.PowerHistory[149][7] = 0;
        source.Civilizations[0].Gold = 77; source.Scenario.Name = "mutated source"; Array.Clear(bytes);
        decoded.Apply(first); AssertWorldRecords(second, first);
        var cold = new GameState(new()); decoded = NativeWorldRecordCodec.Decode(NativeWorldRecordCodec.Encode(cold)); decoded.Apply(first); AssertWorldRecords(cold, first);
    }

    private static void NativeWorldRecordsAdmission()
    {
        var source = NativeRecordWorld(); byte[] valid = NativeWorldRecordCodec.Encode(source);
        var words = NativeRecordWorld();
        words.Multiplayer.Saved.SimultaneousWord = 256;
        words.Multiplayer.Saved.DoubleMovementWord = -1;
        words.Multiplayer.PlayerHasQuit = true;
        var extended = NativeWorldRecordCodec.Encode(words);
        var restored = new GameState(new());
        NativeWorldRecordCodec.Decode(extended).Apply(restored);
        Equal(words.Multiplayer, restored.Multiplayer);
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(extended[..^33])));
        var inconsistent = extended[..^32];
        inconsistent[^6] = 1; // Low byte now conflicts with the inactive simultaneous flag.
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(inconsistent)));
        words.Multiplayer.Saved.OpenGameWord = -5088;
        var opened = NativeWorldRecordCodec.Encode(words);
        Equal(true, opened.AsSpan().StartsWith("OC2REC05"u8));
        NativeWorldRecordCodec.Decode(opened).Apply(restored);
        Equal(words.Multiplayer, restored.Multiplayer);
        var closed = opened[..^32];
        closed[^2] = closed[^1] = 0;
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(closed)));
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(opened[..^33])));
        var corrupt = valid.ToArray(); corrupt[20] ^= 1; Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(corrupt));
        var body = valid[..^32]; body[8] = 2; Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(body)));
        body = valid[..^32]; body[66] = 2; // ActiveUnit presence after the logical flags and turn fields.
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(body)));
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(valid[..^33])));
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal([.. valid[..^32], 0])));
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(new byte[NativeWorldRecordCodec.MaximumBytes + 1]));
        byte[] marker = System.Text.Encoding.Unicode.GetBytes(source.Scenario.Name);
        int password = valid.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes("secret"));
        Equal(true, password > 8);
        body = valid[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(password - 8), 65537);
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(body)));
        int name = valid.AsSpan().IndexOf(marker); Equal(true, name > 4);
        body = valid[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(name - 4), 65537);
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(body)));
        body = valid[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(name - 4), -2);
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(body)));
        source.Scenario.Name = new string('\ud800', NativeWorldRecordCodec.MaximumTextUnits);
        var target = new GameState(new()); NativeWorldRecordCodec.Decode(NativeWorldRecordCodec.Encode(source)).Apply(target);
        Equal(source.Scenario.Name, target.Scenario.Name); source.Scenario.Name += "x";
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Encode(source)); Equal(NativeWorldRecordCodec.MaximumTextUnits, target.Scenario.Name.Length);
        source.Scenario.Name = ""; source.Names[0].Titles = new(Enumerable.Repeat("", NativeWorldRecordCodec.MaximumListItems + 1));
        Throws<InvalidDataException>(() => NativeWorldRecordCodec.Encode(source));
    }

    private static void NativeWorldRecordsRetainedConsumers()
    {
        var source = NativeRecordWorld(); var target = new GameState(new());
        NativeWorldRecordCodec.Decode(NativeWorldRecordCodec.Encode(source)).Apply(target);
        // F04 uses the independent scenario calendar inputs, not the stale stored Year.
        Equal(1354, Calendar.Year(target.Globals.Turn, target.Globals, target.Scenario, ClassicCalendar)); Equal((short)-189, target.Globals.Year);
        for (int c = 1; c < 8; ++c)
        { for (int a = -2; a < 102; ++a) { Equal(CivilizationKnowledge.KnowsAdvance(source.Civilizations, c, a), CivilizationKnowledge.KnowsAdvance(target.Civilizations, c, a)); } }
        // F06 census and password refresh are explicit transformations, never part of native Apply.
        Equal((byte)255, target.Civilizations[3].UnitsActive[0]);
        CivilizationCensus.RebuildLoadedUnits(target.Civilizations, target.Entities); Equal((byte)0, target.Civilizations[3].UnitsActive[0]);
        Equal((byte)255, source.Civilizations[3].UnitsActive[0]);
        Equal(false, target.Multiplayer.Passwords.Present[1]); Equal(true, target.Multiplayer.Passwords.Pending[1]);
        Equal((short)-8, target.Multiplayer.Saved.ResumeEvent); Equal(int.MinValue, target.Multiplayer.ResumeEvent);
        Equal(false, target.Civilizations[3].Treaties[1].SpyChat); Equal((byte)254, target.Civilizations[3].Treaties[1].RetainedHighFlags);
        Equal((byte)255, target.Civilizations[3].ContinentFlags[0].SettlementRestrictions);
    }
}
