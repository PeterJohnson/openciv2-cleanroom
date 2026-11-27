using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

public static partial class NativeProcessCodec
{
    private static void Write(ByteWriter output, in OrdinaryPreferences value)
    {
        Write(output, value.Rules);
        output.I16(value.DefaultLevel);
        output.I16(value.Tribe);
        output.I32((int)value.Difficulty);
        output.I32((int)value.Gender);
        output.I16(value.Science);
        output.I16(value.Tax);
        Write(output, value.GameOptions);
        Write(output, value.DisabledMessages);
        output.I16(value.Opponents);
        output.I16(value.Barbarians);
        output.I32((int)value.MapSize);
        for (int i = 0; i < 5; ++i)
        { output.I16(value.WorldParameters[i]); }
        Text(output, value.Text);
        output.I16(value.AcceleratedStart);
        output.I32((int)value.RulesChoice);
    }
    private static OrdinaryPreferences ReadOrdinaryPreferences(ref ByteReader input)
    {
        var value = new OrdinaryPreferences();
        value.Rules = ReadGameRules(ref input);
        value.DefaultLevel = input.I16();
        value.Tribe = input.I16();
        value.Difficulty = (Difficulty)input.I32();
        value.Gender = (Gender)input.I32();
        value.Science = input.I16();
        value.Tax = input.I16();
        value.GameOptions = ReadGameOptions(ref input);
        value.DisabledMessages = ReadMessageSuppression(ref input);
        value.Opponents = input.I16();
        value.Barbarians = input.I16();
        value.MapSize = (WorldSize)input.I32();
        for (int i = 0; i < 5; ++i)
        { value.WorldParameters[i] = input.I16(); }
        value.Text = Text(ref input)!;
        value.AcceleratedStart = input.I16();
        value.RulesChoice = (RuleSelection)input.I32();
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

    private static void Write(ByteWriter output, in MultiplayerPreferences value)
    {
        Flag(output, value.KillOnRetirement);
        Flag(output, value.ShowHumanStarts);
        Flag(output, value.ChatFromStart);
        Flag(output, value.Simultaneous);
        output.I16(value.MainMenu);
        output.I16(value.Type);
        output.I16(value.HotseatMenu);
        output.I16(value.LanMenu);
        output.I16(value.EmailMenu);
        output.I32((int)value.Protocol);
        Flag(output, value.OpenGame);
        Text(output, value.GameName);
        Text(output, value.PlayerName);
        Text(output, value.EmailAddress);
        Text(output, value.IpAddress);
        output.I16(value.Timer);
        Text(output, value.CustomTimer);
        output.I16(value.HotseatPlayers);
        Write(output, value.Parley);
        Write(output, value.Chat);
        Flag(output, value.ClearChatNewGame);
        Flag(output, value.ClearChatBoot);
        Flag(output, value.DoubleProduction);
        Flag(output, value.DoubleMovement);
    }
    private static MultiplayerPreferences ReadMultiplayerPreferences(ref ByteReader input)
    {
        var value = new MultiplayerPreferences();
        value.KillOnRetirement = Flag(ref input);
        value.ShowHumanStarts = Flag(ref input);
        value.ChatFromStart = Flag(ref input);
        value.Simultaneous = Flag(ref input);
        value.MainMenu = input.I16();
        value.Type = input.I16();
        value.HotseatMenu = input.I16();
        value.LanMenu = input.I16();
        value.EmailMenu = input.I16();
        value.Protocol = (NetworkProtocol)input.I32();
        value.OpenGame = Flag(ref input);
        value.GameName = Text(ref input)!;
        value.PlayerName = Text(ref input)!;
        value.EmailAddress = Text(ref input)!;
        value.IpAddress = Text(ref input)!;
        value.Timer = input.I16();
        value.CustomTimer = Text(ref input)!;
        value.HotseatPlayers = input.I16();
        value.Parley = ReadRectangle(ref input);
        value.Chat = ReadRectangle(ref input);
        value.ClearChatNewGame = Flag(ref input);
        value.ClearChatBoot = Flag(ref input);
        value.DoubleProduction = Flag(ref input);
        value.DoubleMovement = Flag(ref input);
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

    private static void Write(ByteWriter output, in Tile value)
    {
        output.U8((byte)value.Terrain);
        Flag(output, value.River);
        Flag(output, value.ResourceSuppressed);
        output.U8((byte)value.Features);
        output.U8(value.Claimant);
        output.U8(value.Region);
        output.U8(StateConversion.EncodeCivilizations(value.RevealedTo));
        output.U8(value.Fertility);
        Optional(output, value.Owner);
    }
    private static Tile ReadTile(ref ByteReader input)
    {
        return new()
        {
            Terrain = (Terrain)input.U8(),
            River = Flag(ref input),
            ResourceSuppressed = Flag(ref input),
            Features = (MapFeatures)input.U8(),
            Claimant = input.U8(),
            Region = input.U8(),
            RevealedTo = StateConversion.DecodeCivilizations(input.U8()),
            Fertility = input.U8(),
            Owner = Optional(ref input),
        };
    }

    private static void Write(ByteWriter output, CosmicRules? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.U8(value.RoadMovementMultiplier);
        output.U8(value.TriremeLossDenominator);
        output.U8(value.FoodPerCitizen);
        output.U8(value.FoodBoxRows);
        output.U8(value.ShieldBoxRows);
        output.U8(value.SettlerFoodLowGovernment);
        output.U8(value.SettlerFoodHighGovernment);
        output.U8(value.UnhappinessCitySize);
        output.U8(value.UnhappinessEmpireSize);
        output.U8(value.AqueductSize);
        output.U8(value.SewerSize);
        output.U8(value.TechnologyCostParadigm);
        output.U8(value.TransformationWork);
        output.U8(value.MonarchyFreeSupport);
        output.U8(value.CommunismFreeSupport);
        output.U8(value.FundamentalismFreeSupport);
        output.U8(value.CommunismPalaceDistance);
        output.U8(value.FundamentalismScienceLossPercent);
        output.U8(value.ProductionSwitchLossPercent);
        output.U8(value.ParadropRange);
        output.U8(value.SpaceshipMassThrustParadigm);
        output.U8(value.FundamentalismScienceCapTenths);
    }
    private static CosmicRules ReadCosmicRules(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new()
        {
            RoadMovementMultiplier = input.U8(),
            TriremeLossDenominator = input.U8(),
            FoodPerCitizen = input.U8(),
            FoodBoxRows = input.U8(),
            ShieldBoxRows = input.U8(),
            SettlerFoodLowGovernment = input.U8(),
            SettlerFoodHighGovernment = input.U8(),
            UnhappinessCitySize = input.U8(),
            UnhappinessEmpireSize = input.U8(),
            AqueductSize = input.U8(),
            SewerSize = input.U8(),
            TechnologyCostParadigm = input.U8(),
            TransformationWork = input.U8(),
            MonarchyFreeSupport = input.U8(),
            CommunismFreeSupport = input.U8(),
            FundamentalismFreeSupport = input.U8(),
            CommunismPalaceDistance = input.U8(),
            FundamentalismScienceLossPercent = input.U8(),
            ProductionSwitchLossPercent = input.U8(),
            ParadropRange = input.U8(),
            SpaceshipMassThrustParadigm = input.U8(),
            FundamentalismScienceCapTenths = input.U8(),
        };
    }

    private static void Write(ByteWriter output, AdvanceRule? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Identity);
        output.I8(value.AiValue);
        output.I8(value.CivilizedAiModifier);
        AdvanceReferences(output, value.Prerequisites);
        output.U8((byte)value.Epoch);
        output.U8((byte)value.Category);
        Flag(output, value.Enabled);
    }
    private static AdvanceRule ReadAdvanceRule(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new()
        {
            Identity = ReadRuleName(ref input),
            AiValue = input.I8(),
            CivilizedAiModifier = input.I8(),
            Prerequisites = AdvanceReferences(ref input)!,
            Epoch = (AdvanceEpoch)input.U8(),
            Category = (AdvanceCategory)input.U8(),
            Enabled = Flag(ref input),
        };
    }

    private static void Write(ByteWriter output, RuleName? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Text(output, value.Id);
        Text(output, value.Name);
    }
    private static RuleName ReadRuleName(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new(Text(ref input)!, Text(ref input)!);
    }

    private static void Write(ByteWriter output, ImprovementRule? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Identity);
        output.U8(value.CostRows);
        output.U8(value.Upkeep);
        output.I16((short)value.Prerequisite);
    }
    private static ImprovementRule ReadImprovementRule(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new()
        {
            Identity = ReadRuleName(ref input),
            CostRows = input.U8(),
            Upkeep = input.U8(),
            Prerequisite = (AdvanceReference)input.I16(),
        };
    }

    private static void Write(ByteWriter output, UnitRule? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Identity);
        output.I16((short)value.ObsoleteBy);
        output.I16((short)value.Prerequisite);
        output.U8((byte)value.Domain);
        output.U8((byte)value.Role);
        output.U8(value.Movement);
        output.U8(value.Range);
        output.U8(value.Attack);
        output.U8(value.Defense);
        output.U8(value.HitPoints);
        output.U8(value.Firepower);
        output.U8(value.CostRows);
        output.U8(value.Capacity);
        Write(output, value.Abilities);
    }
    private static UnitRule ReadUnitRule(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new()
        {
            Identity = ReadRuleName(ref input),
            ObsoleteBy = (AdvanceReference)input.I16(),
            Prerequisite = (AdvanceReference)input.I16(),
            Domain = (RuleDomain)input.U8(),
            Role = (RuleRole)input.U8(),
            Movement = input.U8(),
            Range = input.U8(),
            Attack = input.U8(),
            Defense = input.U8(),
            HitPoints = input.U8(),
            Firepower = input.U8(),
            CostRows = input.U8(),
            Capacity = input.U8(),
            Abilities = ReadUnitAbilities(ref input),
        };
    }

    private static void Write(ByteWriter output, in UnitAbilities value)
    {
        Flag(output, value.SeeTwo);
        Flag(output, value.IgnoreZonesOfControl);
        Flag(output, value.Amphibious);
        Flag(output, value.Submarine);
        Flag(output, value.AttackAir);
        Flag(output, value.CoastBound);
        Flag(output, value.IgnoreWalls);
        Flag(output, value.CarryAircraft);
        Flag(output, value.Paradrop);
        Flag(output, value.Alpine);
        Flag(output, value.AntiHorseDefense);
        Flag(output, value.FundamentalismFreeSupport);
        Flag(output, value.DestroyedAfterAttack);
        Flag(output, value.AntiAirDefense);
        Flag(output, value.DetectSubmarines);
    }
    private static UnitAbilities ReadUnitAbilities(ref ByteReader input)
    {
        var value = new UnitAbilities();
        value.SeeTwo = Flag(ref input);
        value.IgnoreZonesOfControl = Flag(ref input);
        value.Amphibious = Flag(ref input);
        value.Submarine = Flag(ref input);
        value.AttackAir = Flag(ref input);
        value.CoastBound = Flag(ref input);
        value.IgnoreWalls = Flag(ref input);
        value.CarryAircraft = Flag(ref input);
        value.Paradrop = Flag(ref input);
        value.Alpine = Flag(ref input);
        value.AntiHorseDefense = Flag(ref input);
        value.FundamentalismFreeSupport = Flag(ref input);
        value.DestroyedAfterAttack = Flag(ref input);
        value.AntiAirDefense = Flag(ref input);
        value.DetectSubmarines = Flag(ref input);
        return value;
    }

    private static void Write(ByteWriter output, TerrainRule? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Identity);
        output.U8(value.MovementCost);
        output.U8(value.DefenseFactor);
        output.U8(value.Food);
        output.U8(value.Shields);
        output.U8(value.Trade);
        Write(output, value.Work);
    }
    private static TerrainRule ReadTerrainRule(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new()
        {
            Identity = ReadRuleName(ref input),
            MovementCost = input.U8(),
            DefenseFactor = input.U8(),
            Food = input.U8(),
            Shields = input.U8(),
            Trade = input.U8(),
            Work = ReadBaseTerrainWork(ref input),
        };
    }

    private static void Write(ByteWriter output, BaseTerrainWork? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Irrigation);
        Write(output, value.Mining);
        output.I16((short)value.Transformation);
    }
    private static BaseTerrainWork ReadBaseTerrainWork(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new(ReadTerrainWork(ref input), ReadTerrainWork(ref input), (TerrainResult)input.I16());
    }

    private static void Write(ByteWriter output, TerrainWork? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        output.I16((short)value.Result);
        output.U8(value.YieldBonus);
        output.U8(value.WorkTurns);
        output.U8(value.AiGovernmentThreshold);
    }
    private static TerrainWork ReadTerrainWork(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new((TerrainResult)input.I16(), input.U8(), input.U8(), input.U8());
    }

    private static void Write(ByteWriter output, GovernmentRule? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Identity);
        Write(output, value.Titles);
    }
    private static GovernmentRule ReadGovernmentRule(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new()
        {
            Identity = ReadRuleName(ref input),
            Titles = ReadTitlePair(ref input),
        };
    }

    private static void Write(ByteWriter output, TitlePair? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Text(output, value.Male);
        Text(output, value.Female);
    }
    private static TitlePair ReadTitlePair(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new(Text(ref input)!, Text(ref input)!);
    }

    private static void Write(ByteWriter output, TribeRule? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Text(output, value.Id);
        Text(output, value.Plural);
        Text(output, value.Adjective);
        Texts(output, value.Leaders);
        output.I32((int)value.PreferredGender);
        output.U8(value.PreferredColor);
        output.U8(value.CityStyle);
        SignedBytes(output, value.Personality);
        TitlePairs(output, value.Titles);
    }
    private static TribeRule ReadTribeRule(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new()
        {
            Id = Text(ref input)!,
            Plural = Text(ref input)!,
            Adjective = Text(ref input)!,
            Leaders = Texts(ref input)!,
            PreferredGender = (Gender)input.I32(),
            PreferredColor = input.U8(),
            CityStyle = input.U8(),
            Personality = SignedBytes(ref input)!,
            Titles = TitlePairs(ref input)!,
        };
    }

    private static void Write(ByteWriter output, OrderRule? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Write(output, value.Identity);
        Text(output, value.Shortcut);
    }
    private static OrderRule ReadOrderRule(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new()
        {
            Identity = ReadRuleName(ref input),
            Shortcut = Text(ref input)!,
        };
    }

    private static void Write(ByteWriter output, LeaderText? value)
    {
        Flag(output, value is not null);
        if (value is null)
        { return; }
        Text(output, value.Text);
        Flag(output, value.Custom);
    }
    private static LeaderText ReadLeaderText(ref ByteReader input)
    {
        if (!Flag(ref input))
        { return null!; }
        return new(Text(ref input)!, Flag(ref input));
    }

    private static void AdvanceReferences(ByteWriter output, OwnedList<AdvanceReference>? values)
    {
        Count(output, values?.Count ?? -1);
        if (values is not null)
        { foreach (var value in values) { output.I16((short)value); } }
    }
    private static OwnedList<AdvanceReference>? AdvanceReferences(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var values = new AdvanceReference[count];
        for (int i = 0; i < count; ++i)
        { values[i] = (AdvanceReference)input.I16(); }
        return new(values);
    }

    private static void Texts(ByteWriter output, OwnedList<string>? values)
    {
        Count(output, values?.Count ?? -1);
        if (values is not null)
        { foreach (var value in values) { Text(output, value); } }
    }
    private static OwnedList<string>? Texts(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var values = new string[count];
        for (int i = 0; i < count; ++i)
        { values[i] = Text(ref input)!; }
        return new(values);
    }

    private static void SignedBytes(ByteWriter output, OwnedList<sbyte>? values)
    {
        Count(output, values?.Count ?? -1);
        if (values is not null)
        { foreach (var value in values) { output.I8(value); } }
    }
    private static OwnedList<sbyte>? SignedBytes(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var values = new sbyte[count];
        for (int i = 0; i < count; ++i)
        { values[i] = input.I8(); }
        return new(values);
    }

    private static void TitlePairs(ByteWriter output, OwnedList<TitlePair>? values)
    {
        Count(output, values?.Count ?? -1);
        if (values is not null)
        { foreach (var value in values) { Write(output, value); } }
    }
    private static OwnedList<TitlePair>? TitlePairs(ref ByteReader input)
    {
        int count = Count(ref input);
        if (count == -1)
        { return null; }
        var values = new TitlePair[count];
        for (int i = 0; i < count; ++i)
        { values[i] = ReadTitlePair(ref input); }
        return new(values);
    }
}
