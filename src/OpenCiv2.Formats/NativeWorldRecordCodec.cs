using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.IO;
using CoreEliminations = OpenCiv2.Core.State.EliminationHistory;
using CoreScenario = OpenCiv2.Core.State.ScenarioParameters;

namespace OpenCiv2.Formats;

/// <summary>Owned native world records. Apply never executes census, setup or mode adaptation;
/// complete process/event/continuation ownership remains the enclosing save's responsibility.</summary>
public sealed class NativeWorldRecords
{
    private readonly GameState retained;
    internal NativeWorldRecords(GameState retained) => this.retained = retained;
    public void Apply(GameState target) => NativeWorldRecordCodec.Apply(retained, target);
}

/// <summary>Explicit native globals, civilizations, names, setup, multiplayer, views and histories.
/// Keeps independent logical values instead of round-tripping through classic record transforms.</summary>
public static class NativeWorldRecordCodec
{
    public const int MaximumBytes = 64 * 1024 * 1024, MaximumTextUnits = 65536, MaximumListItems = 65536;
    private static ReadOnlySpan<byte> Magic => "OC2REC01"u8;
    public static byte[] Encode(GameState world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var output = new ByteWriter();
        ref var settings = ref world.Multiplayer.Saved;
        bool openWord = settings.OpenGameWord is not (0 or 1);
        bool words = openWord || settings.DoubleMovementWord is not (0 or 1) || settings.DoubleProductionWord is not (0 or 1)
            || settings.SimultaneousWord is not (0 or 1);
        bool departure = words || world.Multiplayer.PlayerHasQuit;
        bool extended = departure;
        for (int c = 0; c < EntityLimits.Civilizations; ++c)
        { extended |= world.Multiplayer.Saved.Introduced[c] is not (0 or 1); }
        output.Append(openWord ? "OC2REC05"u8 : words ? "OC2REC04"u8 : departure ? "OC2REC03"u8 : extended ? "OC2REC02"u8 : Magic);
        WriteWorld(output, world, extended);
        if (departure)
        { Flag(output, world.Multiplayer.PlayerHasQuit); }
        if (words)
        {
            output.I16(settings.SimultaneousWord);
            output.I16(settings.DoubleProductionWord);
            output.I16(settings.DoubleMovementWord);
            if (openWord)
            { output.I16(settings.OpenGameWord); }
        }
        Budget(output, 32);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    public static NativeWorldRecords Decode(ReadOnlySpan<byte> bytes)
    {
        bool openWord = bytes.StartsWith("OC2REC05"u8);
        bool words = openWord || bytes.StartsWith("OC2REC04"u8);
        bool departure = words || bytes.StartsWith("OC2REC03"u8);
        bool extended = departure || bytes.StartsWith("OC2REC02"u8);
        if (bytes.Length is < 40 or > MaximumBytes || !(bytes.StartsWith(Magic) || extended))
        { throw new InvalidDataException("Unsupported native world records"); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Native world record integrity failure"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            var world = new GameState(new());
            ReadWorld(ref input, world, extended);
            if (departure)
            { world.Multiplayer.PlayerHasQuit = Flag(ref input); }
            if (words)
            {
                ref var settings = ref world.Multiplayer.Saved;
                var flags = (settings.Simultaneous, settings.DoubleProduction, settings.DoubleMovement);
                settings.SimultaneousWord = input.I16();
                settings.DoubleProductionWord = input.I16();
                settings.DoubleMovementWord = input.I16();
                if (flags != (settings.Simultaneous, settings.DoubleProduction, settings.DoubleMovement))
                { throw new InvalidDataException("Inconsistent multiplayer option words"); }
                if (openWord)
                {
                    bool open = settings.OpenGame;
                    settings.OpenGameWord = input.I16();
                    if (open != settings.OpenGame)
                    { throw new InvalidDataException("Inconsistent open game word"); }
                }
            }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native world record bytes"); }
            return new(world);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native world records", error); }
    }
    private static void WriteWorld(ByteWriter output, GameState world, bool extended)
    {
        Write(output, world.Globals);
        Write(output, world.WorldSetup);
        Write(output, world.Multiplayer, extended);
        Write(output, world.Eliminations);
        Write(output, world.Scenario);
        Write(output, world.Layout);
        for (int c = 0; c < 8; ++c)
        {
            Write(output, world.Civilizations[c]);
            Write(output, world.Names[c]);
            output.I8(world.PendingLeaderOverrides[c]);
            Write(output, world.Views[c]);
            for (int i = 0; i < 150; ++i)
            { output.U8(world.PowerHistory[i][c]); }
            var log = world.Casualties[c];
            output.I32(log.First);
            output.I32(log.Next);
            output.I32(log.Count);
            output.I32(log.Reported);
            for (int i = 0; i < 300; ++i)
            { Write(output, log.At(i)); }
        }
    }

    private static void ReadWorld(ref ByteReader input, GameState world, bool extended)
    {
        world.Globals = ReadGlobalValues(ref input);
        world.WorldSetup = ReadWorldSetup(ref input);
        world.Multiplayer = ReadMultiplayerState(ref input, extended);
        world.Eliminations = ReadEliminationHistory(ref input);
        world.Scenario = ReadScenarioParameters(ref input);
        world.Layout = ReadLayout(ref input);
        for (int c = 0; c < 8; ++c)
        {
            world.Civilizations[c] = ReadCivilization(ref input);
            world.Names[c] = ReadCivilizationNames(ref input);
            world.PendingLeaderOverrides[c] = input.I8();
            world.Views[c] = ReadMapView(ref input);
            for (int i = 0; i < 150; ++i)
            { world.PowerHistory[i][c] = input.U8(); }
            var log = world.Casualties[c];
            log.First = input.I32();
            log.Next = input.I32();
            log.Count = input.I32();
            log.Reported = input.I32();
            for (int i = 0; i < 300; ++i)
            { log.At(i) = ReadCasualtyRecord(ref input); }
        }
    }

    internal static void Apply(GameState source, GameState target)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.Globals = source.Globals;
        target.WorldSetup = source.WorldSetup;
        target.Multiplayer = source.Multiplayer;
        target.Eliminations = source.Eliminations;
        target.Scenario = source.Scenario;
        target.Layout = source.Layout;
        for (int c = 0; c < 8; ++c)
        {
            target.Civilizations[c] = source.Civilizations[c];
            target.Names[c] = source.Names[c];
            target.PendingLeaderOverrides[c] = source.PendingLeaderOverrides[c];
            target.Views[c] = source.Views[c];
            for (int i = 0; i < 150; ++i)
            { target.PowerHistory[i][c] = source.PowerHistory[i][c]; }
            var from = source.Casualties[c];
            var to = target.Casualties[c];
            to.First = from.First;
            to.Next = from.Next;
            to.Count = from.Count;
            to.Reported = from.Reported;
            for (int i = 0; i < 300; ++i)
            { to.At(i) = from.At(i); }
        }
    }

    private static void Write(ByteWriter output, in GlobalValues value)
    {
        Write(output, value.Rules);
        Write(output, value.GameOptions);
        Write(output, value.TransientFlags);
        Write(output, value.MessageOptions);
        Write(output, value.ShownEventFlags);
        Write(output, value.Status);
        output.I16(value.Turn);
        output.I16(value.Year);
        output.I16(value.FirstLaunchTurn);
        Slot(output, value.ActiveUnit);
        Slot(output, value.MovingUnit);
        output.I32((int)value.Multiplayer);
        output.I8(value.PlayerCiv);
        output.I8(value.SavedCurrentCiv);
        output.I8(value.TurnCiv);
        output.I8(value.ViewCiv);
        output.U8(value.RevealMap);
        output.U8(value.BarbarianActivity);
        output.I32((int)value.Difficulty);
        output.U8(StateConversion.EncodeCivilizations(value.CivsAlive));
        output.U8(StateConversion.EncodeCivilizations(value.HumanPlayers));
        output.U8(StateConversion.EncodeCivilizations(value.CivsAtStart));
        output.U8(value.NumEnemies);
        output.I8(value.WarmingCounter);
        output.I8(value.GlobalWarmings);
        output.I16(value.WarmingPollution);
        output.I16(value.PollutedTiles);
        output.I16(value.PeaceTurns);
        output.I16(value.UnitEnd);
        output.I16(value.CityEnd);
        output.I16(value.NumAdvances);
        for (int i = 0; i < 100; ++i)
        { output.U8(value.FirstDiscoverer[i]); }
        for (int i = 0; i < 100; ++i)
        { output.U8(StateConversion.EncodeCivilizations(value.AdvanceKnownBy[i])); }
        for (int i = 0; i < 28; ++i)
        { output.I16(value.WonderCity[i]); }
        output.I16(value.NextHistoryTurn);
        output.U8(value.BestHumanRank);
        output.U8(value.WorstHumanRank);
        for (int i = 0; i < 8; ++i)
        { output.U8(value.PowerRank[i]); }
        for (int i = 0; i < 8; ++i)
        { output.U8(value.CivByRank[i]); }
    }

    private static GlobalValues ReadGlobalValues(ref ByteReader input)
    {
        var value = new GlobalValues();
        value.Rules = ReadGameRules(ref input);
        value.GameOptions = ReadGameOptions(ref input);
        value.TransientFlags = ReadTurnStatus(ref input);
        value.MessageOptions = ReadMessageSuppression(ref input);
        value.ShownEventFlags = ReadTutorialProgress(ref input);
        value.Status = ReadGameStatus(ref input);
        value.Turn = input.I16();
        value.Year = input.I16();
        value.FirstLaunchTurn = input.I16();
        value.ActiveUnit = Slot(ref input);
        value.MovingUnit = Slot(ref input);
        value.Multiplayer = (GameMode)input.I32();
        value.PlayerCiv = input.I8();
        value.SavedCurrentCiv = input.I8();
        value.TurnCiv = input.I8();
        value.ViewCiv = input.I8();
        value.RevealMap = input.U8();
        value.BarbarianActivity = input.U8();
        value.Difficulty = (Difficulty)input.I32();
        value.CivsAlive = StateConversion.DecodeCivilizations(input.U8());
        value.HumanPlayers = StateConversion.DecodeCivilizations(input.U8());
        value.CivsAtStart = StateConversion.DecodeCivilizations(input.U8());
        value.NumEnemies = input.U8();
        value.WarmingCounter = input.I8();
        value.GlobalWarmings = input.I8();
        value.WarmingPollution = input.I16();
        value.PollutedTiles = input.I16();
        value.PeaceTurns = input.I16();
        value.UnitEnd = input.I16();
        value.CityEnd = input.I16();
        value.NumAdvances = input.I16();
        for (int i = 0; i < 100; ++i)
        { value.FirstDiscoverer[i] = input.U8(); }
        for (int i = 0; i < 100; ++i)
        { value.AdvanceKnownBy[i] = StateConversion.DecodeCivilizations(input.U8()); }
        for (int i = 0; i < 28; ++i)
        { value.WonderCity[i] = input.I16(); }
        value.NextHistoryTurn = input.I16();
        value.BestHumanRank = input.U8();
        value.WorstHumanRank = input.U8();
        for (int i = 0; i < 8; ++i)
        { value.PowerRank[i] = input.U8(); }
        for (int i = 0; i < 8; ++i)
        { value.CivByRank[i] = input.U8(); }
        return value;
    }

    private static void Write(ByteWriter output, in GameRules value)
    {
        Flag(output, value.ExpandedBarbarianTypes);
        Flag(output, value.NormalCombat);
        Flag(output, value.Bloodlust);
        Flag(output, value.NoRestart);
        Flag(output, value.FlatWorld);
    }

    private static GameRules ReadGameRules(ref ByteReader input)
    {
        var value = new GameRules();
        value.ExpandedBarbarianTypes = Flag(ref input);
        value.NormalCombat = Flag(ref input);
        value.Bloodlust = Flag(ref input);
        value.NoRestart = Flag(ref input);
        value.FlatWorld = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in GameOptions value)
    {
        Flag(output, value.Music);
        Flag(output, value.Sound);
        Flag(output, value.Grid);
        Flag(output, value.EnterClosesCity);
        Flag(output, value.MouseGoTo);
        Flag(output, value.Tutorial);
        Flag(output, value.Advice);
        Flag(output, value.FastSlide);
        Flag(output, value.SkipEnemyPauses);
        Flag(output, value.EnemyMoves);
        Flag(output, value.Autosave);
        Flag(output, value.Wait);
        Flag(output, value.CheatMode);
        Flag(output, value.WonderMovies);
        Flag(output, value.Throne);
        Flag(output, value.Diplomacy);
        Flag(output, value.AdvanceCivilopedia);
        Flag(output, value.Council);
        Flag(output, value.Heralds);
    }

    private static GameOptions ReadGameOptions(ref ByteReader input)
    {
        var value = new GameOptions();
        value.Music = Flag(ref input);
        value.Sound = Flag(ref input);
        value.Grid = Flag(ref input);
        value.EnterClosesCity = Flag(ref input);
        value.MouseGoTo = Flag(ref input);
        value.Tutorial = Flag(ref input);
        value.Advice = Flag(ref input);
        value.FastSlide = Flag(ref input);
        value.SkipEnemyPauses = Flag(ref input);
        value.EnemyMoves = Flag(ref input);
        value.Autosave = Flag(ref input);
        value.Wait = Flag(ref input);
        value.CheatMode = Flag(ref input);
        value.WonderMovies = Flag(ref input);
        value.Throne = Flag(ref input);
        value.Diplomacy = Flag(ref input);
        value.AdvanceCivilopedia = Flag(ref input);
        value.Council = Flag(ref input);
        value.Heralds = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in TurnStatus value)
    {
        Flag(output, value.EndOfTurn);
        Flag(output, value.CityWindowOpened);
        Flag(output, value.AttitudeDirty);
    }

    private static TurnStatus ReadTurnStatus(ref ByteReader input)
    {
        var value = new TurnStatus();
        value.EndOfTurn = Flag(ref input);
        value.CityWindowOpened = Flag(ref input);
        value.AttitudeDirty = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in MessageSuppression value)
    {
        Flag(output, value.GrowthHalted);
        Flag(output, value.ImprovementBuilt);
        Flag(output, value.UnitBuilt);
        Flag(output, value.InvalidBuild);
        Flag(output, value.Disorder);
        Flag(output, value.OrderRestored);
        Flag(output, value.Celebration);
        Flag(output, value.FoodLow);
        Flag(output, value.Pollution);
        Flag(output, value.ProductionPenalty);
        Flag(output, value.ZoomToCity);
    }

    private static MessageSuppression ReadMessageSuppression(ref ByteReader input)
    {
        var value = new MessageSuppression();
        value.GrowthHalted = Flag(ref input);
        value.ImprovementBuilt = Flag(ref input);
        value.UnitBuilt = Flag(ref input);
        value.InvalidBuild = Flag(ref input);
        value.Disorder = Flag(ref input);
        value.OrderRestored = Flag(ref input);
        value.Celebration = Flag(ref input);
        value.FoodLow = Flag(ref input);
        value.Pollution = Flag(ref input);
        value.ProductionPenalty = Flag(ref input);
        value.ZoomToCity = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in TutorialProgress value)
    {
        Flag(output, value.Aircraft);
        Flag(output, value.Ships);
        Flag(output, value.Caravan);
        Flag(output, value.Government);
        Flag(output, value.Damage);
        Flag(output, value.SecondaryDamage);
    }

    private static TutorialProgress ReadTutorialProgress(ref ByteReader input)
    {
        var value = new TutorialProgress();
        value.Aircraft = Flag(ref input);
        value.Ships = Flag(ref input);
        value.Caravan = Flag(ref input);
        value.Government = Flag(ref input);
        value.Damage = Flag(ref input);
        value.SecondaryDamage = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in GameStatus value)
    {
        Flag(output, value.AiCoordination);
        Flag(output, value.Won);
        Flag(output, value.LargeMap);
        Flag(output, value.SmallMap);
        Flag(output, value.Cheated);
        Flag(output, value.Scored);
        Flag(output, value.ScenarioExport);
        Flag(output, value.Scenario);
    }

    private static GameStatus ReadGameStatus(ref ByteReader input)
    {
        var value = new GameStatus();
        value.AiCoordination = Flag(ref input);
        value.Won = Flag(ref input);
        value.LargeMap = Flag(ref input);
        value.SmallMap = Flag(ref input);
        value.Cheated = Flag(ref input);
        value.Scored = Flag(ref input);
        value.ScenarioExport = Flag(ref input);
        value.Scenario = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in WorldSetup value)
    {
        output.I16(value.Width);
        output.I16(value.Height);
        for (int i = 0; i < 5; ++i)
        { output.I32(value.Parameters[i]); }
    }

    private static WorldSetup ReadWorldSetup(ref ByteReader input)
    {
        var value = new WorldSetup();
        value.Width = input.I16();
        value.Height = input.I16();
        for (int i = 0; i < 5; ++i)
        { value.Parameters[i] = input.I32(); }
        return value;
    }

    private static void Write(ByteWriter output, in Civilization value)
    {
        Write(output, value.Flags);
        output.I32(value.Gold);
        output.I16(value.Tribe);
        output.I16(value.ResearchProgress);
        output.I16(value.Researching);
        output.I16(value.CapitalX);
        output.I16(value.LastCityTurn);
        output.U8(value.NumAdvances);
        output.U8(value.FutureTechs);
        output.U8(value.ResearchCostAdvances);
        output.U8(value.ScienceRate);
        output.U8(value.TaxRate);
        output.U8(value.DiploRandom);
        output.I32((int)value.Government);
        for (int i = 0; i < 4; ++i)
        { output.U8(value.WondersByGroup[i]); }
        output.I16(value.SubversionCount);
        output.U8(value.Reputation);
        output.I8(value.DiploRequestCount);
        for (int i = 0; i < 8; ++i)
        { Write(output, value.Treaties[i]); }
        for (int i = 0; i < 8; ++i)
        { output.U8(value.Attitude[i]); }
        for (int i = 0; i < 8; ++i)
        { output.U8(value.AggressionCounter[i]); }
        for (int i = 0; i < 8; ++i)
        { output.I8(value.ReputationCredit[i]); }
        Advances(output, value.Advances);
        output.I16(value.MilitaryCount);
        output.I16(value.CityCount);
        output.I16(value.ShipCount);
        output.I16(value.TotalCitySize);
        output.U16(value.MilitaryStrength);
        output.I16(value.TotalAttack);
        output.I16(value.PopulationMilestone);
        for (int i = 0; i < 100; ++i)
        { output.U8(value.AdvanceSource[i]); }
        for (int i = 0; i < 62; ++i)
        { output.U8(value.UnitsActive[i]); }
        for (int i = 0; i < 62; ++i)
        { output.U8(value.UnitsLost[i]); }
        for (int i = 0; i < 62; ++i)
        { output.U8(value.UnitsInProduction[i]); }
        for (int i = 0; i < 64; ++i)
        { output.U16(value.ContinentMilitary[i]); }
        for (int i = 0; i < 64; ++i)
        { output.U16(value.ContinentAttack[i]); }
        for (int i = 0; i < 64; ++i)
        { output.U8(value.ContinentCities[i]); }
        for (int i = 0; i < 64; ++i)
        { output.U8(value.ContinentCitySize[i]); }
        for (int i = 0; i < 64; ++i)
        { output.U8(value.ContinentTradeUnits[i]); }
        for (int i = 0; i < 64; ++i)
        { output.U8(value.ContinentPolicy[i]); }
        for (int i = 0; i < 64; ++i)
        { Write(output, value.ContinentFlags[i]); }
        output.I16(value.BestShieldSurplus);
        for (int i = 0; i < 7; ++i)
        { output.I16(value.GovernmentScore[i]); }
        for (int i = 0; i < 8; ++i)
        { output.I16(value.LastContactTurn[i]); }
        output.U8(value.LeaderPortrait);
        for (int i = 0; i < 10; ++i)
        { output.U8(value.ThroneRoom[i]); }
        output.I16(value.ThroneRoomUpgrades);
        Write(output, value.SpaceshipFlags);
        output.I16(value.SpaceshipArrivalYear);
        output.I16(value.SpaceshipLaunchYear);
        output.I16(value.SpaceshipPopulation);
        for (int i = 0; i < 6; ++i)
        { output.I16(value.SpaceshipParts[i]); }
        for (int i = 0; i < 48; ++i)
        { Write(output, value.Goals[i]); }
        for (int i = 0; i < 16; ++i)
        { Write(output, value.StandingGoals[i]); }
    }

    private static Civilization ReadCivilization(ref ByteReader input)
    {
        var value = new Civilization();
        value.Flags = ReadCivilizationStatus(ref input);
        value.Gold = input.I32();
        value.Tribe = input.I16();
        value.ResearchProgress = input.I16();
        value.Researching = input.I16();
        value.CapitalX = input.I16();
        value.LastCityTurn = input.I16();
        value.NumAdvances = input.U8();
        value.FutureTechs = input.U8();
        value.ResearchCostAdvances = input.U8();
        value.ScienceRate = input.U8();
        value.TaxRate = input.U8();
        value.DiploRandom = input.U8();
        value.Government = (Government)input.I32();
        for (int i = 0; i < 4; ++i)
        { value.WondersByGroup[i] = input.U8(); }
        value.SubversionCount = input.I16();
        value.Reputation = input.U8();
        value.DiploRequestCount = input.I8();
        for (int i = 0; i < 8; ++i)
        { value.Treaties[i] = ReadRelationship(ref input); }
        for (int i = 0; i < 8; ++i)
        { value.Attitude[i] = input.U8(); }
        for (int i = 0; i < 8; ++i)
        { value.AggressionCounter[i] = input.U8(); }
        for (int i = 0; i < 8; ++i)
        { value.ReputationCredit[i] = input.I8(); }
        value.Advances = Advances(ref input);
        value.MilitaryCount = input.I16();
        value.CityCount = input.I16();
        value.ShipCount = input.I16();
        value.TotalCitySize = input.I16();
        value.MilitaryStrength = input.U16();
        value.TotalAttack = input.I16();
        value.PopulationMilestone = input.I16();
        for (int i = 0; i < 100; ++i)
        { value.AdvanceSource[i] = input.U8(); }
        for (int i = 0; i < 62; ++i)
        { value.UnitsActive[i] = input.U8(); }
        for (int i = 0; i < 62; ++i)
        { value.UnitsLost[i] = input.U8(); }
        for (int i = 0; i < 62; ++i)
        { value.UnitsInProduction[i] = input.U8(); }
        for (int i = 0; i < 64; ++i)
        { value.ContinentMilitary[i] = input.U16(); }
        for (int i = 0; i < 64; ++i)
        { value.ContinentAttack[i] = input.U16(); }
        for (int i = 0; i < 64; ++i)
        { value.ContinentCities[i] = input.U8(); }
        for (int i = 0; i < 64; ++i)
        { value.ContinentCitySize[i] = input.U8(); }
        for (int i = 0; i < 64; ++i)
        { value.ContinentTradeUnits[i] = input.U8(); }
        for (int i = 0; i < 64; ++i)
        { value.ContinentPolicy[i] = input.U8(); }
        for (int i = 0; i < 64; ++i)
        { value.ContinentFlags[i] = ReadRegionalPresence(ref input); }
        value.BestShieldSurplus = input.I16();
        for (int i = 0; i < 7; ++i)
        { value.GovernmentScore[i] = input.I16(); }
        for (int i = 0; i < 8; ++i)
        { value.LastContactTurn[i] = input.I16(); }
        value.LeaderPortrait = input.U8();
        for (int i = 0; i < 10; ++i)
        { value.ThroneRoom[i] = input.U8(); }
        value.ThroneRoomUpgrades = input.I16();
        value.SpaceshipFlags = ReadSpaceshipStatus(ref input);
        value.SpaceshipArrivalYear = input.I16();
        value.SpaceshipLaunchYear = input.I16();
        value.SpaceshipPopulation = input.I16();
        for (int i = 0; i < 6; ++i)
        { value.SpaceshipParts[i] = input.I16(); }
        for (int i = 0; i < 48; ++i)
        { value.Goals[i] = ReadCivilizationGoal(ref input); }
        for (int i = 0; i < 16; ++i)
        { value.StandingGoals[i] = ReadCivilizationGoal(ref input); }
        return value;
    }

    private static void Write(ByteWriter output, in CivilizationStatus value)
    {
        Flag(output, value.Revolution);
        Flag(output, value.AtWar);
        Flag(output, value.SenateActive);
        Flag(output, value.GovernmentChanged);
        Flag(output, value.EiffelApplied);
        Flag(output, value.PendingFreeAdvance);
        Flag(output, value.TradedTechnology);
        Flag(output, value.HasAllied);
        Flag(output, value.FemaleLeader);
    }

    private static CivilizationStatus ReadCivilizationStatus(ref ByteReader input)
    {
        var value = new CivilizationStatus();
        value.Revolution = Flag(ref input);
        value.AtWar = Flag(ref input);
        value.SenateActive = Flag(ref input);
        value.GovernmentChanged = Flag(ref input);
        value.EiffelApplied = Flag(ref input);
        value.PendingFreeAdvance = Flag(ref input);
        value.TradedTechnology = Flag(ref input);
        value.HasAllied = Flag(ref input);
        value.FemaleLeader = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in Relationship value)
    {
        Flag(output, value.Contact);
        Flag(output, value.Ceasefire);
        Flag(output, value.Peace);
        Flag(output, value.Alliance);
        Flag(output, value.Vendetta);
        Flag(output, value.HostileIntent);
        Flag(output, value.BrokenTreaty);
        Flag(output, value.Embassy);
        Flag(output, value.NuclearThreat);
        Flag(output, value.Fighting);
        Flag(output, value.RecentContact);
        Flag(output, value.Aggressor);
        Flag(output, value.SneakAttack);
        Flag(output, value.War);
        Flag(output, value.ChangedThisTurn);
        Flag(output, value.Incident);
        Flag(output, value.Nuked);
        Flag(output, value.Tribute);
        Flag(output, value.ExtendedAggressor);
        Flag(output, value.Mercenary);
        Flag(output, value.WarThisTurn);
        Flag(output, value.CityCaptured);
        Flag(output, value.MetThisTurn);
        Flag(output, value.SpyChat);
        output.U8(value.RetainedHighFlags);
    }

    private static Relationship ReadRelationship(ref ByteReader input)
    {
        var value = new Relationship();
        value.Contact = Flag(ref input);
        value.Ceasefire = Flag(ref input);
        value.Peace = Flag(ref input);
        value.Alliance = Flag(ref input);
        value.Vendetta = Flag(ref input);
        value.HostileIntent = Flag(ref input);
        value.BrokenTreaty = Flag(ref input);
        value.Embassy = Flag(ref input);
        value.NuclearThreat = Flag(ref input);
        value.Fighting = Flag(ref input);
        value.RecentContact = Flag(ref input);
        value.Aggressor = Flag(ref input);
        value.SneakAttack = Flag(ref input);
        value.War = Flag(ref input);
        value.ChangedThisTurn = Flag(ref input);
        value.Incident = Flag(ref input);
        value.Nuked = Flag(ref input);
        value.Tribute = Flag(ref input);
        value.ExtendedAggressor = Flag(ref input);
        value.Mercenary = Flag(ref input);
        value.WarThisTurn = Flag(ref input);
        value.CityCaptured = Flag(ref input);
        value.MetThisTurn = Flag(ref input);
        value.SpyChat = Flag(ref input);
        value.RetainedHighFlags = input.U8();
        return value;
    }

    private static void Write(ByteWriter output, in RegionalPresence value)
    {
        Flag(output, value.CitiesWithoutPeace);
        Flag(output, value.CitiesWithPeace);
        Flag(output, value.MilitaryWithoutPeace);
        Flag(output, value.MilitaryWithPeace);
        Flag(output, value.StrongerEnemy);
        output.U8(value.SettlementRestrictions);
        Flag(output, value.TransportRequested);
    }

    private static RegionalPresence ReadRegionalPresence(ref ByteReader input)
    {
        var value = new RegionalPresence();
        value.CitiesWithoutPeace = Flag(ref input);
        value.CitiesWithPeace = Flag(ref input);
        value.MilitaryWithoutPeace = Flag(ref input);
        value.MilitaryWithPeace = Flag(ref input);
        value.StrongerEnemy = Flag(ref input);
        value.SettlementRestrictions = input.U8();
        value.TransportRequested = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in SpaceshipStatus value)
    {
        Flag(output, value.Exists);
        Flag(output, value.Launched);
        Flag(output, value.Arrived);
        Flag(output, value.FusionAtLaunch);
        Flag(output, value.FirstArrivalVictory);
    }

    private static SpaceshipStatus ReadSpaceshipStatus(ref ByteReader input)
    {
        var value = new SpaceshipStatus();
        value.Exists = Flag(ref input);
        value.Launched = Flag(ref input);
        value.Arrived = Flag(ref input);
        value.FusionAtLaunch = Flag(ref input);
        value.FirstArrivalVictory = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in CivilizationGoal value)
    {
        Write(output, value.Position);
        output.I8(value.Role);
        output.I8(value.Priority);
    }

    private static CivilizationGoal ReadCivilizationGoal(ref ByteReader input)
    {
        return new(ReadMapPoint(ref input), input.I8(), input.I8());
    }

    private static void Write(ByteWriter output, in MapPoint value)
    {
        output.I32(value.X);
        output.I32(value.Y);
    }

    private static MapPoint ReadMapPoint(ref ByteReader input)
    {
        return new(input.I32(), input.I32());
    }

    private static void Write(ByteWriter output, in CivilizationNames value)
    {
        output.I16(value.CityStyle);
        Text(output, value.Leader);
        Text(output, value.Tribe);
        Text(output, value.Adjective);
        Texts(output, value.Titles);
    }

    private static CivilizationNames ReadCivilizationNames(ref ByteReader input)
    {
        var value = new CivilizationNames();
        value.CityStyle = input.I16();
        value.Leader = Text(ref input)!;
        value.Tribe = Text(ref input)!;
        value.Adjective = Text(ref input)!;
        value.Titles = Texts(ref input)!;
        return value;
    }

    private static void Write(ByteWriter output, in MultiplayerState value, bool extended)
    {
        Write(output, value.Saved, extended);
        Write(output, value.Passwords);
        output.I32(value.LocalHuman);
        output.I32(value.ResumeCiv);
        output.I32(value.ResumeEvent);
        output.U8(StateConversion.EncodeCivilizations(value.HotseatParticipants));
        output.I32(value.NetworkTurnCiv);
        Flag(output, value.NetworkHost);
        output.I32(value.PlayerCount);
        Flag(output, value.Handoff);
        Write(output, value.Vote);
    }

    private static MultiplayerState ReadMultiplayerState(ref ByteReader input, bool extended)
    {
        var value = new MultiplayerState();
        value.Saved = ReadMultiplayerValues(ref input, extended);
        value.Passwords = ReadPasswordFlags(ref input);
        value.LocalHuman = input.I32();
        value.ResumeCiv = input.I32();
        value.ResumeEvent = input.I32();
        value.HotseatParticipants = StateConversion.DecodeCivilizations(input.U8());
        value.NetworkTurnCiv = input.I32();
        value.NetworkHost = Flag(ref input);
        value.PlayerCount = input.I32();
        value.Handoff = Flag(ref input);
        value.Vote = ReadOptionVoteState(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in MultiplayerValues value, bool extended)
    {
        for (int i = 0; i < 8; ++i)
        { Write(output, value.Centers[i]); }
        for (int i = 0; i < 8; ++i)
        { if (extended) { output.I16(value.Introduced[i]); } else { Flag(output, value.Introduced[i] == 1); } }
        output.I32(value.TurnTimeLimit);
        Texts(output, value.Passwords);
        Flag(output, value.OpenGame);
        Flag(output, value.KillOnRetirement);
        Flag(output, value.ChatFromStart);
        Flag(output, value.Simultaneous);
        output.I16(value.ShowHumanStarts);
        output.I32(value.CheatTurnTime);
        Texts(output, value.Emails);
        output.U8(value.ResumeCiv);
        output.I16(value.ResumeEvent);
        output.I16(value.AutoplayTurns);
        Flag(output, value.AutoplayActive);
        output.I16(value.ClaimedHumans);
        Flag(output, value.DoubleProduction);
        Flag(output, value.DoubleMovement);
    }

    private static MultiplayerValues ReadMultiplayerValues(ref ByteReader input, bool extended)
    {
        var value = new MultiplayerValues();
        for (int i = 0; i < 8; ++i)
        { value.Centers[i] = ReadMapPoint(ref input); }
        for (int i = 0; i < 8; ++i)
        { value.Introduced[i] = extended ? input.I16() : Flag(ref input) ? (short)1 : (short)0; }
        value.TurnTimeLimit = input.I32();
        value.Passwords = Texts(ref input)!;
        value.OpenGame = Flag(ref input);
        value.KillOnRetirement = Flag(ref input);
        value.ChatFromStart = Flag(ref input);
        value.Simultaneous = Flag(ref input);
        value.ShowHumanStarts = input.I16();
        value.CheatTurnTime = input.I32();
        value.Emails = Texts(ref input)!;
        value.ResumeCiv = input.U8();
        value.ResumeEvent = input.I16();
        value.AutoplayTurns = input.I16();
        value.AutoplayActive = Flag(ref input);
        value.ClaimedHumans = input.I16();
        value.DoubleProduction = Flag(ref input);
        value.DoubleMovement = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in PasswordFlags value)
    {
        for (int i = 0; i < 8; ++i)
        { Flag(output, value.Pending[i]); }
        for (int i = 0; i < 8; ++i)
        { Flag(output, value.Present[i]); }
    }

    private static PasswordFlags ReadPasswordFlags(ref ByteReader input)
    {
        var value = new PasswordFlags();
        for (int i = 0; i < 8; ++i)
        { value.Pending[i] = Flag(ref input); }
        for (int i = 0; i < 8; ++i)
        { value.Present[i] = Flag(ref input); }
        return value;
    }

    private static void Write(ByteWriter output, in OptionVoteState value)
    {
        output.I32(value.Pending);
        output.I32(value.Status);
        output.U32(value.PopupTick);
    }

    private static OptionVoteState ReadOptionVoteState(ref ByteReader input)
    {
        return new(input.I32(), input.I32(), input.U32());
    }

    private static void Write(ByteWriter output, in CoreEliminations value)
    {
        output.I16(value.Count);
        for (int i = 0; i < 12; ++i)
        { output.I16(value.Turns[i]); }
        for (int i = 0; i < 12; ++i)
        { output.U8(value.Killers[i]); }
        for (int i = 0; i < 12; ++i)
        { output.U8(value.Portraits[i]); }
        Texts(output, value.Names);
    }

    private static CoreEliminations ReadEliminationHistory(ref ByteReader input)
    {
        var value = new CoreEliminations();
        value.Count = input.I16();
        for (int i = 0; i < 12; ++i)
        { value.Turns[i] = input.I16(); }
        for (int i = 0; i < 12; ++i)
        { value.Killers[i] = input.U8(); }
        for (int i = 0; i < 12; ++i)
        { value.Portraits[i] = input.U8(); }
        value.Names = Texts(ref input)!;
        return value;
    }

    private static void Write(ByteWriter output, in CoreScenario value)
    {
        Write(output, value.Flags);
        Text(output, value.Name);
        output.I16(value.TechnologyParadigm);
        output.I16(value.YearIncrement);
        output.I16(value.StartYear);
        output.I16(value.MaximumTurns);
        output.I16(value.ObjectiveCiv);
        for (int i = 0; i < 4; ++i)
        { output.I16(value.VictoryThresholds[i]); }
    }

    private static CoreScenario ReadScenarioParameters(ref ByteReader input)
    {
        var value = new CoreScenario();
        value.Flags = ReadScenarioOptions(ref input);
        value.Name = Text(ref input)!;
        value.TechnologyParadigm = input.I16();
        value.YearIncrement = input.I16();
        value.StartYear = input.I16();
        value.MaximumTurns = input.I16();
        value.ObjectiveCiv = input.I16();
        for (int i = 0; i < 4; ++i)
        { value.VictoryThresholds[i] = input.I16(); }
        return value;
    }

    private static void Write(ByteWriter output, in ScenarioOptions value)
    {
        Flag(output, value.RevolutionRestriction);
        Flag(output, value.ObjectiveVictory);
        Flag(output, value.WonderObjectives);
        Flag(output, value.WholeMapReveal);
        Flag(output, value.GovernmentLock);
        Flag(output, value.NoConquestTechnology);
        Flag(output, value.NoPollution);
        Flag(output, value.HistoricalAi);
    }

    private static ScenarioOptions ReadScenarioOptions(ref ByteReader input)
    {
        var value = new ScenarioOptions();
        value.RevolutionRestriction = Flag(ref input);
        value.ObjectiveVictory = Flag(ref input);
        value.WonderObjectives = Flag(ref input);
        value.WholeMapReveal = Flag(ref input);
        value.GovernmentLock = Flag(ref input);
        value.NoConquestTechnology = Flag(ref input);
        value.NoPollution = Flag(ref input);
        value.HistoricalAi = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in Layout value)
    {
        Flag(output, value.Valid);
        for (int i = 0; i < 13; ++i)
        { Write(output, value.Rectangles[i]); }
    }

    private static Layout ReadLayout(ref ByteReader input)
    {
        var value = new Layout();
        value.Valid = Flag(ref input);
        for (int i = 0; i < 13; ++i)
        { value.Rectangles[i] = ReadRectangle(ref input); }
        return value;
    }

    private static void Write(ByteWriter output, in Rectangle value)
    {
        output.I32(value.Left);
        output.I32(value.Top);
        output.I32(value.Right);
        output.I32(value.Bottom);
    }

    private static Rectangle ReadRectangle(ref ByteReader input)
    {
        return new(input.I32(), input.I32(), input.I32(), input.I32());
    }

    private static void Write(ByteWriter output, in MapView value)
    {
        Flag(output, value.Open);
        Flag(output, value.TrackMoves);
        Write(output, value.Center);
        output.I16(value.Zoom);
    }

    private static MapView ReadMapView(ref ByteReader input)
    {
        return new(Flag(ref input), Flag(ref input), ReadMapPoint(ref input), input.I16());
    }

    private static void Write(ByteWriter output, in CasualtyRecord value)
    {
        output.I16(value.Type);
        output.I16(value.Year);
        output.I16(value.OpponentColor);
        Write(output, value.Position);
        Text(output, value.OpponentName);
    }

    private static CasualtyRecord ReadCasualtyRecord(ref ByteReader input)
    {
        var value = new CasualtyRecord();
        value.Type = input.I16();
        value.Year = input.I16();
        value.OpponentColor = input.I16();
        value.Position = ReadMapPoint(ref input);
        value.OpponentName = Text(ref input)!;
        return value;
    }
    private static void Flag(ByteWriter output, bool value) => output.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Noncanonical native world flag") };
    private static void Slot(ByteWriter output, UnitSlot? value)
    { Flag(output, value.HasValue); if (value is { } slot) { output.U16(slot.Value); } }
    private static UnitSlot? Slot(ref ByteReader input) => Flag(ref input) ? new(input.U16()) : null;
    private static void Advances(ByteWriter output, AdvanceSet value)
    { for (int i = 0; i < 100; ++i) { Flag(output, value.Contains(i)); } }
    private static AdvanceSet Advances(ref ByteReader input)
    {
        AdvanceSet value = default;
        for (int i = 0; i < 100; ++i)
        { value = value.With(i, Flag(ref input)); }
        return value;
    }
    private static void Budget(ByteWriter output, int addition)
    { if (output.Count > MaximumBytes - addition) { throw new InvalidDataException("Native world record budget exceeded"); } }
    private static void Text(ByteWriter output, string? value)
    {
        int count = value?.Length ?? -1;
        if (count > MaximumTextUnits)
        { throw new InvalidDataException("Native world text exceeds its budget"); }
        Budget(output, 4 + Math.Max(0, count) * 2 + 32);
        output.I32(count);
        if (value is not null)
        { foreach (char unit in value) { output.U16(unit); } }
    }
    private static string? Text(ref ByteReader input)
    {
        int count = input.I32();
        if (count == -1)
        { return null; }
        if (count is < 0 or > MaximumTextUnits)
        { throw new InvalidDataException("Invalid native world text length"); }
        var reader = new ByteReader(input.Take(count * 2));
        var chars = new char[count];
        for (int i = 0; i < count; ++i)
        { chars[i] = (char)reader.U16(); }
        return new(chars);
    }
    private static void Texts(ByteWriter output, OwnedList<string>? values)
    {
        int count = values?.Count ?? -1;
        if (count > MaximumListItems)
        { throw new InvalidDataException("Native world text list exceeds its budget"); }
        Budget(output, 36);
        output.I32(count);
        if (values is not null)
        { foreach (var value in values) { Text(output, value); } }
    }
    private static OwnedList<string>? Texts(ref ByteReader input)
    {
        int count = input.I32();
        if (count == -1)
        { return null; }
        if (count is < 0 or > MaximumListItems || count > input.Remaining.Length / 4)
        { throw new InvalidDataException("Invalid native world text list length"); }
        var values = new string[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Text(ref input)!; }
        return new(values);
    }
}
