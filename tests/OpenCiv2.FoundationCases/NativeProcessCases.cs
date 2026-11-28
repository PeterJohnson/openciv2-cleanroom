using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ProcessContext NativeProcessFixture()
    {
        var p = new ProcessContext(); var g = NativeRecordWorld().Globals;
        p.Tokens.NextUnit = uint.MaxValue; p.Tokens.NextCity = 0;
        p.OrdinaryPreferences = new()
        {
            Rules = g.Rules,
            DefaultLevel = -103,
            Tribe = 32767,
            Difficulty = (Difficulty)(-7),
            Gender = (Gender)70000,
            Science = -61,
            Tax = -47,
            GameOptions = g.GameOptions,
            DisabledMessages = g.MessageOptions,
            Opponents = -11,
            Barbarians = -13,
            MapSize = (WorldSize)(-17),
            Text = "process-pref-unique\0\ud800",
            AcceleratedStart = -19,
            RulesChoice = (RuleSelection)70001
        };
        for (int i = 0; i < 5; ++i) { p.OrdinaryPreferences.WorldParameters[i] = (short)(i - 277); }
        p.MultiplayerPreferences = new()
        {
            KillOnRetirement = true,
            ShowHumanStarts = true,
            ChatFromStart = true,
            Simultaneous = true,
            MainMenu = -123,
            Type = -124,
            HotseatMenu = -125,
            LanMenu = -126,
            EmailMenu = -127,
            Protocol = (NetworkProtocol)80000,
            OpenGame = true,
            GameName = "遊戲",
            PlayerName = "player\0",
            EmailAddress = "",
            IpAddress = null!,
            Timer = -134,
            CustomTimer = "unchanged",
            HotseatPlayers = -135,
            Parley = new(int.MinValue, -70000, 70000, int.MaxValue),
            Chat = new(7, 9, 11, 13),
            ClearChatNewGame = true,
            ClearChatBoot = true,
            DoubleProduction = true,
            DoubleMovement = true
        };
        for (int i = 0; i < 6; ++i) { p.TextParameters.Numbers[i] = int.MinValue + i; }
        for (int i = 0; i < 11; ++i) { p.TextParameters.Strings[i] = i == 1 ? null! : $"slot{i}𐐀\udfff"; }
        p.TextParameters.Line = "pending text line";
        p.Fallback.Value = new() { Terrain = (Terrain)255, River = true, ResourceSuppressed = true, Features = (MapFeatures)255, Claimant = 213, Region = 61, RevealedTo = CivilizationSet.Only(0).With(7), Fertility = 214, Owner = null };
        var r = p.Rules; r.IsLoaded = true; r.DoubleMovementApplied = true;
        r.Labels.StatusLanguage = int.MinValue; r.Labels.DeclaredCount = 70000; r.Labels.Entries.AddRange(["first", null, "", "名\0\ud800"]);
        r.Labels.Popups[0] = null; r.Labels.Popups[1] = ""; r.Labels.Popups[2] = "custom cancel";
        for (int i = 0; i < 21; ++i)
        {
            var l = r.Leaders[i]; l.Attack = (sbyte)(i - 80); l.Expand = (sbyte)(i - 60); l.Civilize = (sbyte)(i - 40);
            l.TimesUsed = (byte)(i + 220); l.CityNameIndex = (byte)(i + 130); l.Female = i % 2 == 0; l.Color = (short)(i - 700); l.CityStyle = (short)(i + 1000);
            l.LeaderName = new($"leader{i}\0", true); l.Plural = new($"plural{i}", false); l.Adjective = new($"adj{i}", true);
            for (int gender = 0; gender < 2; ++gender)
            {
                l.Names[gender] = new($"name{i}:{gender}\ud800", gender == 1);
                for (int gov = 0; gov < 7; ++gov) { l.Titles[gov][gender] = new($"title{i}:{gov}:{gender}", gov % 2 == 0); }
            }
        }
        var t = r.Definitions;
        t.Cosmic = new()
        {
            RoadMovementMultiplier = 1,
            TriremeLossDenominator = 2,
            FoodPerCitizen = 3,
            FoodBoxRows = 4,
            ShieldBoxRows = 5,
            SettlerFoodLowGovernment = 6,
            SettlerFoodHighGovernment = 7,
            UnhappinessCitySize = 8,
            UnhappinessEmpireSize = 9,
            AqueductSize = 10,
            SewerSize = 11,
            TechnologyCostParadigm = 12,
            TransformationWork = 13,
            MonarchyFreeSupport = 14,
            CommunismFreeSupport = 15,
            FundamentalismFreeSupport = 16,
            CommunismPalaceDistance = 17,
            FundamentalismScienceLossPercent = 18,
            ProductionSwitchLossPercent = 19,
            ParadropRange = 20,
            SpaceshipMassThrustParadigm = 21,
            FundamentalismScienceCapTenths = 22
        };
        t.EnabledAdvanceCount = 65535;
        for (int i = 0; i < 100; ++i)
        {
            t.Advances[i] = new()
            {
                Identity = new($"a{i}", $"advance{i}"),
                AiValue = (sbyte)(i - 100),
                CivilizedAiModifier = (sbyte)(i - 50),
                Prerequisites = new([(AdvanceReference)(i - 10), (AdvanceReference)(i - 20)]),
                Epoch = (AdvanceEpoch)(i + 100),
                Category = (AdvanceCategory)(i + 150),
                Enabled = i % 2 == 0
            };
        }
        for (int i = 0; i < 67; ++i) { t.Improvements[i] = new() { Identity = new($"b{i}", $"building{i}"), CostRows = (byte)(i + 20), Upkeep = (byte)(i + 30), Prerequisite = (AdvanceReference)(i - 40) }; }
        for (int i = 0; i < 28; ++i) { t.WonderObsolescence[i] = (AdvanceReference)(i - 10000); }
        var abilities = new UnitAbilities { SeeTwo = true, IgnoreZonesOfControl = true, Amphibious = true, Submarine = true, AttackAir = true, CoastBound = true, IgnoreWalls = true, CarryAircraft = true, Paradrop = true, Alpine = true, AntiHorseDefense = true, FundamentalismFreeSupport = true, DestroyedAfterAttack = true, AntiAirDefense = true, DetectSubmarines = true };
        for (int i = 0; i < 62; ++i)
        {
            t.Units[i] = new()
            {
                Identity = new($"u{i}", $"unit{i}"),
                ObsoleteBy = (AdvanceReference)(i - 300),
                Prerequisite = (AdvanceReference)(i - 400),
                Domain = (RuleDomain)(i + 50),
                Role = (RuleRole)(i + 100),
                Movement = (byte)(i + 1),
                Range = (byte)(i + 2),
                Attack = (byte)(i + 3),
                Defense = (byte)(i + 4),
                HitPoints = (byte)(i + 5),
                Firepower = (byte)(i + 6),
                CostRows = (byte)(i + 7),
                Capacity = (byte)(i + 8),
                Abilities = abilities
            };
        }
        for (int i = 0; i < 33; ++i)
        {
            t.Terrain[i] = new()
            {
                Identity = new($"t{i}", $"terrain{i}"),
                MovementCost = (byte)(i + 11),
                DefenseFactor = (byte)(i + 12),
                Food = (byte)(i + 13),
                Shields = (byte)(i + 14),
                Trade = (byte)(i + 15),
                Work = i % 2 == 0 ? new(new((TerrainResult)(i - 10), (byte)(i + 16), (byte)(i + 17), (byte)(i + 18)), new((TerrainResult)(i - 20), (byte)(i + 19), (byte)(i + 20), (byte)(i + 21)), (TerrainResult)(i - 30)) : null
            };
        }
        for (int i = 0; i < 7; ++i) { t.Governments[i] = new() { Identity = new($"g{i}", $"government{i}"), Titles = new($"male{i}", $"female{i}") }; }
        for (int i = 0; i < 21; ++i)
        {
            t.Tribes[i] = new()
            {
                Id = $"tribe{i}",
                Plural = $"pl{i}",
                Adjective = $"ad{i}",
                Leaders = new([$"m{i}", $"f{i}"]),
                PreferredGender = (Gender)(-i),
                PreferredColor = (byte)(i + 160),
                CityStyle = (byte)(i + 190),
                Personality = new([(sbyte)(i - 50), (sbyte)(i - 60), (sbyte)(i - 70)]),
                Titles = new(Enumerable.Range(0, 7).Select(gov => new TitlePair($"m{i}:{gov}", $"f{i}:{gov}")))
            };
        }
        for (int i = 0; i < 16; ++i) { t.Commodities[i] = new($"c{i}", $"commodity{i}"); }
        for (int i = 0; i < 12; ++i) { t.Orders[i] = new() { Identity = new($"o{i}", $"order{i}"), Shortcut = $"shortcut{i}" }; }
        for (int i = 0; i < 6; ++i) { t.Difficulties[i] = new($"d{i}", $"difficulty{i}"); }
        for (int i = 0; i < 9; ++i) { t.DiplomaticAttitudes[i] = new($"att{i}", $"attitude{i}"); }
        // Both default nulls and nonstandard logical payloads must survive without classic text conversion.
        t.Units[61] = t.Units[61] with { Identity = new("", "漢字\0\ud800") };
        t.Advances[99] = t.Advances[99] with { Prerequisites = new([(AdvanceReference)short.MinValue]) };
        return p;
    }
    private static void AssertNativeProcess(ProcessContext a, ProcessContext b)
    {
        Equal((a.Tokens.NextUnit, a.Tokens.NextCity), (b.Tokens.NextUnit, b.Tokens.NextCity));
        Equal(a.OrdinaryPreferences, b.OrdinaryPreferences); Equal(a.MultiplayerPreferences, b.MultiplayerPreferences);
        Equal(a.TextParameters.Numbers, b.TextParameters.Numbers); Sequence(a.TextParameters.Strings, b.TextParameters.Strings); Equal(a.TextParameters.Line, b.TextParameters.Line);
        Equal(a.Fallback.Value, b.Fallback.Value); Equal(a.Rules.IsLoaded, b.Rules.IsLoaded); Equal(a.Rules.DoubleMovementApplied, b.Rules.DoubleMovementApplied);
        Equal(a.Rules.Definitions.Snapshot(), b.Rules.Definitions.Snapshot());
        Equal((a.Rules.Labels.StatusLanguage, a.Rules.Labels.DeclaredCount), (b.Rules.Labels.StatusLanguage, b.Rules.Labels.DeclaredCount));
        Sequence(a.Rules.Labels.Entries, b.Rules.Labels.Entries); Sequence(a.Rules.Labels.Popups, b.Rules.Labels.Popups);
        for (int i = 0; i < 21; ++i) { Equal(a.Rules.Leaders[i].Snapshot(), b.Rules.Leaders[i].Snapshot()); }
    }
    private static void NativeProcessOwned()
    {
        var source = NativeProcessFixture(); byte[] bytes = NativeProcessCodec.Encode(source);
        var first = NativeProcessCodec.Decode(bytes); var second = NativeProcessCodec.Decode(bytes); AssertNativeProcess(source, first);
        first.Rules.Leaders[20].Titles[6][1] = new("changed"); first.Rules.Labels.Entries[3] = "changed";
        first.Rules.Definitions.Units[61] = new(); first.Fallback.Value.Region = 3; first.TextParameters.Strings[10] = "changed";
        AssertNativeProcess(source, second); Array.Clear(bytes); source.Rules.Leaders[0].CityNameIndex = 0;
        Equal((byte)130, second.Rules.Leaders[0].CityNameIndex); Equal((byte)61, second.Fallback.Value.Region);
        var cold = new ProcessContext(); AssertNativeProcess(cold, NativeProcessCodec.Decode(NativeProcessCodec.Encode(cold)));
        source.Rules.Definitions.Terrain[0] = null!; source.Rules.Definitions.Tribes[0] = source.Rules.Definitions.Tribes[0] with { Leaders = null!, Personality = new([]), Titles = new([null!]) };
        source.Rules.Definitions.Behaviors = new(null!, new([null!]), new([null!]));
        AssertNativeProcess(source, NativeProcessCodec.Decode(NativeProcessCodec.Encode(source)));
    }
    private static void NativeProcessAdmission()
    {
        var source = NativeProcessFixture(); byte[] valid = NativeProcessCodec.Encode(source);
        var bad = valid.ToArray(); bad[24] ^= 1; Throws<InvalidDataException>(() => NativeProcessCodec.Decode(bad));
        var body = valid[..^32]; body[8] = 2; Throws<InvalidDataException>(() => NativeProcessCodec.Decode(NativeRecordSeal(body)));
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(NativeRecordSeal(valid[..^33])));
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(NativeRecordSeal([.. valid[..^32], 0])));
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(new byte[NativeProcessCodec.MaximumBytes + 1]));
        int text = valid.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes("process-pref-unique")); Equal(true, text > 4);
        body = valid[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(text - 4), 65537);
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(NativeRecordSeal(body)));
        source.Rules.Labels.Entries.Add(new string('\ud800', NativeProcessCodec.MaximumTextUnits));
        var restored = NativeProcessCodec.Decode(NativeProcessCodec.Encode(source)); Equal(65536, restored.Rules.Labels.Entries[^1]!.Length);
        source.Rules.Labels.Entries[^1] += "x"; Throws<InvalidDataException>(() => NativeProcessCodec.Encode(source)); source.Rules.Labels.Entries.RemoveAt(source.Rules.Labels.Entries.Count - 1);
        var leaf = new BoundRuleCondition(RuleFact.True, -7, "identity", new([])); var node = leaf;
        for (int i = 1; i < 64; ++i) { node = new(RuleFact.Not, i, null, new([node])); }
        source.Rules.Definitions.Behaviors = new(new([node]), new([]), new([]));
        var depthBytes = NativeProcessCodec.Encode(source);
        AssertNativeProcess(source, NativeProcessCodec.Decode(depthBytes));
        static byte[] AddNullChild(byte[] bytes)
        {
            byte[] marker = System.Text.Encoding.Unicode.GetBytes("identity");
            int children = bytes.AsSpan().IndexOf(marker) + marker.Length;
            var body = bytes[..^32]; BinaryPrimitives.WriteInt32LittleEndian(body.AsSpan(children), 1);
            return NativeRecordSeal([.. body[..(children + 4)], 0, .. body[(children + 4)..]]);
        }
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(AddNullChild(depthBytes)));
        node = new(RuleFact.Not, 0, null, new([node])); source.Rules.Definitions.Behaviors = new(new([node]), new([]), new([]));
        Throws<InvalidDataException>(() => NativeProcessCodec.Encode(source));
        source.Rules.Definitions.Behaviors = new(new(Enumerable.Repeat(leaf, 65536)), new([]), new([]));
        var budgetBytes = NativeProcessCodec.Encode(source); AssertNativeProcess(source, NativeProcessCodec.Decode(budgetBytes));
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(AddNullChild(budgetBytes)));
        source.Rules.Definitions.Behaviors = new(new(Enumerable.Repeat(leaf, 65537)), new([]), new([]));
        Throws<InvalidDataException>(() => NativeProcessCodec.Encode(source));
        source.Rules.Definitions.Behaviors = ClassicRuleBehaviors.Value; source.Rules.Leaders[20].Titles[6] = [];
        Throws<InvalidDataException>(() => NativeProcessCodec.Encode(source));
    }
    private sealed class NativeSavedHook(RuleHookSignature signature) : IRuleHookProgram
    {
        public RuleHookSignature Signature { get; } = signature; public int Calls;
        public RuleHookValue Invoke(OwnedList<RuleHookValue> inputs, CancellationToken cancellationToken = default) { ++Calls; return RuleHookValue.Boolean(true); }
    }
    private sealed class NativeSavedCalculation(RuleCalculationSignature signature) : IRuleCalculationProgram
    {
        public RuleCalculationSignature Signature { get; } = signature; public int Calls;
        public OwnedList<int> Invoke(Func<int, RuleHookValue> read, Func<OwnedList<int>> builtin, CancellationToken cancellationToken = default) { ++Calls; return new([77]); }
    }
    private static void NativeProcessBindings()
    {
        var hs = new RuleHookSignature("saved-hook", "terrain.fortress.technology", "allow", RuleHookValueKind.Boolean, 0, 1, new([]));
        var hd = new BoundRuleHookDefinition(hs, RuleHookApi.Version, RuleHookApi.NumericProfile, "hook.lua", new('a', 64), RuleRequirementSite.FortressTechnology, null, new([]));
        var cs = new RuleCalculationSignature("saved-calculation", RuleCalculationSite.BuildingUpkeep, "upkeep", new([]));
        var cd = new BoundRuleCalculationDefinition(cs, RuleCalculationApi.Version, RuleCalculationApi.Profile, "calculation.lua", new('b', 64), new([]));
        var hp = new NativeSavedHook(hs); var cp = new NativeSavedCalculation(cs);
        var source = NativeProcessFixture(); source.Rules.Definitions.Hooks = new("provider-one", [(hd, hp)]); source.Rules.Definitions.Calculations = new("provider-two", [(cd, cp)]);
        byte[] bytes = NativeProcessCodec.Encode(source);
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(bytes));
        var nextHp = new NativeSavedHook(hs); var nextCp = new NativeSavedCalculation(cs);
        var hooks = new RuleHookBindings("provider-one", [(hd, nextHp)]); var calculations = new RuleCalculationBindings("provider-two", [(cd, nextCp)]);
        var restored = NativeProcessCodec.Decode(bytes, hooks, calculations); AssertNativeProcess(source, restored);
        int bindings = 0;
        var rebound = NativeProcessCodec.Decode(bytes, bind: rules =>
        {
            ++bindings;
            Equal(source.Rules.Definitions.Cosmic, rules.Cosmic);
            Sequence(source.Rules.Definitions.Units, rules.Units);
            return new(hooks, calculations);
        });
        Equal(1, bindings); AssertNativeProcess(source, rebound);
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(bytes, bind: _ => new(null, null)));
        Throws<ArgumentException>(() => NativeProcessCodec.Decode(bytes, hooks, bind: _ => new(hooks, calculations)));
        byte[] damaged = bytes.ToArray(); damaged[^1] ^= 1;
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(damaged, bind: _ => { ++bindings; return new(hooks, calculations); }));
        Equal(1, bindings);
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(bytes, new("changed-provider", [(hd, nextHp)]), calculations));
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(bytes, new("provider-one", [(hd with { Sha256 = new('c', 64) }, nextHp)]), calculations));
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(bytes, hooks, new("provider-two", [(cd with { Path = "changed.lua" }, nextCp)])));
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(bytes, hooks));
        Throws<InvalidDataException>(() => NativeProcessCodec.Decode(NativeProcessCodec.Encode(new()), hooks, calculations));
        Equal((0, 0, 0, 0), (hp.Calls, cp.Calls, nextHp.Calls, nextCp.Calls));
        var context = new RuleBehaviorContext(new(restored), restored.Rules.Definitions, 1);
        Equal((bool?)true, restored.Rules.Definitions.Hooks!.Requirement(RuleRequirementSite.FortressTechnology, context));
        Sequence(new[] { 77 }, restored.Rules.Definitions.Calculations!.Invoke(RuleCalculationSite.BuildingUpkeep, context, () => new([-1])));
        Equal((0, 0, 1, 1), (hp.Calls, cp.Calls, nextHp.Calls, nextCp.Calls));
    }
    private static void NativeProcessConsumers()
    {
        var source = NativeProcessFixture(); source.Rules.Leaders[0].Plural = new("tribes 0"); source.Rules.Leaders[0].CityNameIndex = 1;
        var restored = NativeProcessCodec.Decode(NativeProcessCodec.Encode(source));
        Equal(new UnitToken(uint.MaxValue), restored.Tokens.AssignUnit()); Equal(new UnitToken(0), restored.Tokens.AssignUnit()); Equal(new UnitToken(1), restored.Tokens.AssignUnit());
        Equal(new CityToken(0), restored.Tokens.AssignCity()); Equal(new CityToken(1), restored.Tokens.AssignCity());
        Equal(uint.MaxValue, source.Tokens.NextUnit); Equal(0U, source.Tokens.NextCity);
        var world = new GameState(restored); world.Map.Allocate(new(10, 8)); Equal((byte)61, world.Map.TileAt(new(-2, -2)).Region);
        world.Civilizations[1].Tribe = 0; var city = new OpenCiv2.Core.State.City { Owner = new(1) };
        Equal(true, CityNames.DefaultName(ref city, world.Civilizations, restored.Rules, NamingCatalog(["First", "Second"]))); Equal("Second", city.Name); Equal((byte)2, restored.Rules.Leaders[0].CityNameIndex);
        Equal((byte)1, source.Rules.Leaders[0].CityNameIndex); Equal(true, restored.Rules.DoubleMovementApplied); Equal((byte)1, restored.Rules.Definitions.Units[0].Movement);
        var context = new RuleBehaviorContext(world, restored.Rules.Definitions, 1);
        foreach (var requirement in restored.Rules.Definitions.Behaviors.Requirements.Take(5))
        { Equal(RuleBehaviorEvaluation.Evaluate(requirement, new(world, source.Rules.Definitions, 1)), RuleBehaviorEvaluation.Evaluate(requirement, context)); }
    }
}
