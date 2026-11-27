using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private const string UpkeepFormula = "return {run=function(ctx,builtin) return ctx.base_upkeep+math.floor(ctx.city_size/8) end}";
    private const string BuiltinFormula = "return {run=function(ctx,builtin) return builtin() end}";
    private const string ContentFormula = "return {run=function(ctx,builtin) return {facilities=ctx.has_temple and 7 or 0,wonders=0} end}";
    private const string MoodFormula = "return {run=function(ctx,builtin) local r=builtin(); r.happy=2; r.history_happy[5]=2; return r end}";
    private const string ReplacementMoodFormula = "return {run=function(ctx,builtin) return {happy=ctx.city_size,unhappy=0,excess_unhappy=0,martial_law=ctx.martial_law," +
        "history_happy={0,0,0,0,ctx.city_size},history_unhappy={0,0,0,0,0},history_excess={0,0,0,0,0}} end}";

    private static BundleInput CalculationBundle(RuleCalculationSite site, string source)
    {
        var input = BehaviorBundle(); input.Custom(); input.Manifest["format"] = "openciv2-gameplay/3";
        input.Files["calculations.lua"] = Encoding.UTF8.GetBytes(source);
        input.Manifest["calculations"] = new JsonArray(new JsonObject
        {
            ["id"] = "custom-calculation",
            ["site"] = RuleCalculationApi.Name(site),
            ["api"] = RuleCalculationApi.Version,
            ["profile"] = RuleCalculationApi.Profile,
            ["path"] = "calculations.lua",
            ["sha256"] = ContentIdentity.Sha256(input.Files["calculations.lua"]),
            ["export"] = "run",
            ["binding"] = "replace",
            ["facts"] = new JsonArray(new JsonObject { ["name"] = "has_temple", ["fact"] = new JsonObject { ["hasBuilding"] = "building.temple" } })
        });
        return input;
    }

    private sealed class CalculationTestCompiler : IRuleCalculationCompiler
    {
        public string CalculationProfile => RuleCalculationApi.Profile;
        public string Identity => new('b', 64);
        public IRuleCalculationProgram CompileCalculation(RuleCalculationSignature signature, string source) => new CalculationTestProgram(signature, (read, builtin) =>
        {
            int Field(string name) => read(signature.Fields.ToList().FindIndex(f => f.Name == name)).Value;
            return source switch
            {
                UpkeepFormula => new([Field("base_upkeep") + Field("city_size") / 8]),
                BuiltinFormula => builtin(),
                ContentFormula => new([Field("has_temple") != 0 ? 7 : 0, 0]),
                MoodFormula => new(builtin().Select((v, i) => i is 0 or 8 ? 2 : v)),
                ReplacementMoodFormula => new([Field("city_size"), 0, 0, Field("martial_law"), 0, 0, 0, 0, Field("city_size"), 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
                _ => throw new InvalidOperationException("Unknown calculation fixture")
            };
        });
    }
    private sealed class CalculationTestProgram(RuleCalculationSignature signature,
        Func<Func<int, RuleHookValue>, Func<OwnedList<int>>, OwnedList<int>> invoke) : IRuleCalculationProgram
    {
        public RuleCalculationSignature Signature => signature;
        public OwnedList<int> Invoke(Func<int, RuleHookValue> read, Func<OwnedList<int>> builtin, CancellationToken cancellationToken = default) => invoke(read, builtin);
    }

    private static void CalculationAdmission()
    {
        var input = CalculationBundle(RuleCalculationSite.BuildingUpkeep, UpkeepFormula); var bundle = input.Load();
        Equal(false, bundle.ClassicValues); Equal(bundle, bundle.Archive!.Load());
        ContentError("classic-values-required", () => input.Load(true));
        ContentError("calculation-provider-required", () => RuleCalculationContent.Bind(bundle.Calculations, new(), null));
        var rules = new RuleTables { Calculations = RuleCalculationContent.Bind(bundle.Calculations, new(), new CalculationTestCompiler()) };
        var identity = GameRuleIdentityContent.Create(bundle, rules);
        Equal("openciv2-game-rules/3", identity.Format);
        Equal(identity, GameRuleIdentityContent.Decode(GameRuleIdentityContent.Encode(identity)));
        Equal(bundle, RuleContinuationCodec.Decode(RuleContinuationCodec.Encode(identity, bundle, [1, 2, 3])).Bundle);
        Throws<InvalidDataException>(() => RuleContinuationCodec.Encode(identity with { CalculationBindingsSha256 = null }, bundle, [1]));
        var mixed = CalculationBundle(RuleCalculationSite.BuildingUpkeep, UpkeepFormula);
        var numeric = HookBundle(); mixed.Manifest["hooks"] = numeric.Manifest["hooks"]!.DeepClone();
        mixed.Files["rules.lua"] = numeric.Files["rules.lua"];
        var mixedBundle = mixed.Load();
        rules.Hooks = RuleHookContent.Bind(mixedBundle.Hooks, rules.Snapshot(), new HookTestCompiler());
        var mixedIdentity = GameRuleIdentityContent.Create(mixedBundle, rules);
        Equal(mixedIdentity, GameRuleIdentityContent.Decode(GameRuleIdentityContent.Encode(mixedIdentity)));
        Equal(mixedBundle, RuleContinuationCodec.Decode(RuleContinuationCodec.Encode(mixedIdentity, mixedBundle, [1])).Bundle);
        foreach (var change in new Action<JsonNode>[]
        {
            r => r["profile"] = RuleHookApi.NumericProfile, r => r["api"] = RuleHookApi.Version,
            r => r["site"] = "unknown", r => r["binding"] = "append", r => r["facts"]![0]!["name"] = "city_size"
        })
        {
            var invalid = CalculationBundle(RuleCalculationSite.BuildingUpkeep, UpkeepFormula);
            change(invalid.Manifest["calculations"]![0]!); ContentError("invalid-content", () => invalid.Load());
        }
        var bad = CalculationBundle(RuleCalculationSite.BuildingUpkeep, UpkeepFormula);
        bad.Files["calculations.lua"] = Encoding.UTF8.GetBytes(BuiltinFormula); ContentError("hash-mismatch", () => bad.Load());
        var unsupported = CalculationBundle(RuleCalculationSite.BuildingUpkeep, UpkeepFormula);
        unsupported.Manifest["calculations"]![0]!["facts"]![0]!["fact"] = new JsonObject { ["unitType"] = "unit.engineers" };
        ContentError("unsupported-input", () => RuleCalculationContent.Bind(unsupported.Load().Calculations, new(), new CalculationTestCompiler()));
    }

    private static void CalculationMechanics() => CalculationGameplay(new CalculationTestCompiler());
    public static void CalculationGameplay(IRuleCalculationCompiler compiler)
    {
        var f = WorkingFixture(); f.World.Entities.Cities.Storage[0].Size = 8;
        var classicHappiness = new CityHappiness(f.World, f.Rules, f.Stacks);
        var classicUpkeep = new BuildingMaintenance(f.World, f.Rules, _ => { });
        for (int i = 0; i < 32; ++i) { classicHappiness.Calculate(new(0), 1); _ = classicUpkeep.Quote(new CitySlot(0), BuildingIds.Temple); }
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; ++i) { classicHappiness.Calculate(new(0), 1); _ = classicUpkeep.Quote(new CitySlot(0), BuildingIds.Temple); }
        Equal(0L, GC.GetAllocatedBytesForCurrentThread() - allocated);
        f.AddCity(1, 1, new(12, 6), 16);
        f.Rules.Improvements[BuildingIds.Temple] = f.Rules.Improvements[BuildingIds.Temple] with { Upkeep = 2 };
        foreach (ushort city in new ushort[] { 0, 1 }) BuildingQueries.SetBuilding(f.World, new(city), BuildingIds.Temple, true);
        f.World.Civilizations[1].Government = Government.Fundamentalism;
        var upkeepBundle = CalculationBundle(RuleCalculationSite.BuildingUpkeep, UpkeepFormula).Load();
        f.Rules.Calculations = RuleCalculationContent.Bind(upkeepBundle.Calculations, f.Rules.Snapshot(), compiler);
        var maintenance = new BuildingMaintenance(f.World, f.Rules, _ => throw new InvalidOperationException("Unexpected forced loss"));
        Equal(3, maintenance.Quote(new CitySlot(0), BuildingIds.Temple));
        Equal(4, maintenance.Quote(new CitySlot(1), BuildingIds.Temple));
        Throws<InvalidOperationException>(() => maintenance.Quote(1, BuildingIds.Temple));
        var report = (TradeAdvisorReport)new AdvisorReports(f.World, f.Process.Rules, Economy(f), Workers(f)).Prepare(1, AdvisorKind.Trade);
        Equal(7, report.Upkeep); Equal(7, report.Buildings.Single().Upkeep);
        var rates = new CivilizationRates(f.World, f.Process, f.Stacks);
        Equal(7, rates.Preview(1, rates.Prepare(1)).Upkeep);
        f.World.Civilizations[1].Gold = 100;
        Equal(0, maintenance.Run(new(0)).Count); Equal(97, f.World.Civilizations[1].Gold);
        Equal(0, maintenance.Run(new(1)).Count); Equal(93, f.World.Civilizations[1].Gold);
        f.Rules.Calculations = RuleCalculationContent.Bind(CalculationBundle(RuleCalculationSite.BuildingUpkeep, BuiltinFormula).Load().Calculations, f.Rules.Snapshot(), compiler);
        Equal(0, maintenance.Quote(new CitySlot(0), BuildingIds.Temple)); // Explicit builtin retains the Fundamentalism exemption.

        f = WorkingFixture(); f.World.Entities.Cities.Storage[0].Size = 20;
        f.Rules.Cosmic = f.Rules.Cosmic with { UnhappinessCitySize = 10, UnhappinessEmpireSize = 20 };
        f.World.Civilizations[1].CityCount = 1;
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Temple, true);
        f.Rules.Calculations = RuleCalculationContent.Bind(CalculationBundle(RuleCalculationSite.CityBuildingContent, ContentFormula).Load().Calculations, f.Rules.Snapshot(), compiler);
        var happiness = new CityHappiness(f.World, f.Rules, f.Stacks);
        happiness.Calculate(new(0), 1);
        Equal(f.World.Calculation.HistoryUnhappy[1] - 7, (int)f.World.Calculation.HistoryUnhappy[2]);
        f.World.Civilizations[1].Government = Government.Fundamentalism;
        Economy(f).Distribute(new(0), 0);
        Equal(7, f.World.Calculation.BuildingContent); Equal(7, f.World.Calculation.Tax);

        f.Rules.Calculations = null;
        foreach (Government government in Enum.GetValues<Government>())
        {
            f.World.Civilizations[1].Government = government;
            f.World.Calculation.MartialLaw = 99;
            happiness.Calculate(new(0), 1);
            int[] Snapshot() => [f.World.Mood.Happy, f.World.Mood.Unhappy, f.World.Calculation.ExcessUnhappy, f.World.Calculation.MartialLaw,
                .. f.World.Calculation.HistoryHappy.Select(v => (int)v), .. f.World.Calculation.HistoryUnhappy.Select(v => (int)v), .. f.World.Calculation.HistoryExcess.Select(v => (int)v)];
            var expected = Snapshot();
            f.Rules.Calculations = RuleCalculationContent.Bind(CalculationBundle(RuleCalculationSite.CityHappiness, BuiltinFormula).Load().Calculations, f.Rules.Snapshot(), compiler);
            f.World.Calculation.MartialLaw = 99; happiness.Calculate(new(0), 1);
            Sequence(expected, Snapshot()); f.Rules.Calculations = null;
        }
        f.Rules.Calculations = RuleCalculationContent.Bind(CalculationBundle(RuleCalculationSite.CityHappiness, MoodFormula).Load().Calculations, f.Rules.Snapshot(), compiler);
        happiness.Calculate(new(0), 1); Equal(2, f.World.Mood.Happy); Equal((byte)2, f.World.Calculation.HistoryHappy[4]);
        // A complete replacement does not evaluate the classic algorithm or its irrelevant facts.
        f.World.Globals.WonderCity[WonderIds.HangingGardens] = short.MaxValue;
        f.Rules.Calculations = RuleCalculationContent.Bind(CalculationBundle(RuleCalculationSite.CityHappiness, ReplacementMoodFormula).Load().Calculations, f.Rules.Snapshot(), compiler);
        happiness.Calculate(new(0), 1);
        Equal(20, f.World.Mood.Happy); Equal(0, f.World.Mood.Unhappy);
        Sequence(new byte[] { 0, 0, 0, 0, 20 }, f.World.Calculation.HistoryHappy);
    }

    public static void CalculationOwners(IRuleHookCompiler compiler)
    {
        var bundle = CalculationBundle(RuleCalculationSite.BuildingUpkeep, UpkeepFormula).Load();
        var initial = HookCitySave();
        LoadedOwnerFixture Fixture(IRuleHookCompiler? provider)
        {
            var fixture = new LoadedOwnerFixture(); fixture.Bytes = initial;
            fixture.Services = fixture.Services with { Bundle = bundle, RuleHooks = provider };
            return fixture;
        }
        using var source = Fixture(compiler); using var owner = source.Load().Game!;
        Equal("openciv2-game-rules/3", owner.RuleIdentity.Format);
        var recording = owner.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        Equal(CoreSaveStatus.Success, owner.SaveContinuation("calculations.oc2save", source.Source.Storage));
        var tape = RoundTripOwnerTape(recording.Capture());
        using var target = Fixture(compiler); using var replayed = target.Load().Game!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Source.Storage);
        BytesEqual(source.Source.Files["calculations.oc2save"], target.Source.Files["calculations.oc2save"]);
        Equal(SinglePlayerSnapshot.Capture(owner.Player), SinglePlayerSnapshot.Capture(replayed.Player));
        using var continuation = Fixture(compiler); using var resumed = LoadRuleCandidate(continuation, source.Source.Files["calculations.oc2save"]);
        Equal(owner.RuleIdentity, resumed.RuleIdentity);
        using var missing = Fixture(null); ContentError("calculation-provider-required", () => missing.Load());
        using var classic = new GeneratedOwnerFixture(); using var fresh = classic.Start()!;
        Equal(null, classic.Loaded!.Process.Rules.Definitions.Calculations);
    }

    public static void CalculationFailures(IRuleCalculationCompiler compiler)
    {
        var f = WorkingFixture(); var h = new CityHappiness(f.World, f.Rules, f.Stacks);
        void Bind(string source) => f.Rules.Calculations = RuleCalculationContent.Bind(
            CalculationBundle(RuleCalculationSite.CityHappiness, source).Load().Calculations, f.Rules.Snapshot(), compiler);
        void Fails()
        {
            try { h.Calculate(new(0), 1); }
            catch (RuleHookException) { return; }
            throw new InvalidOperationException("Expected calculation failure");
        }
        f.World.Mood.Happy = 123; f.World.Calculation.HistoryHappy[4] = 234;
        Bind("return {run=function(ctx,builtin) error('secret') end}"); Fails();
        Equal(123, f.World.Mood.Happy); Equal((byte)234, f.World.Calculation.HistoryHappy[4]);
        f.Rules.Calculations = null; h.Calculate(new(0), 1);
        int happy = f.World.Mood.Happy; byte history = f.World.Calculation.HistoryHappy[4];
        f.World.Mood.Happy = 123; f.World.Calculation.HistoryHappy[4] = 234;
        Bind("return {run=function(ctx,builtin) local r=builtin(); r.happy=42; r.history_happy[5]=256; return r end}"); Fails();
        Equal(happy, f.World.Mood.Happy); Equal(history, f.World.Calculation.HistoryHappy[4]); // Builtin effects retained; invalid result unpublished.
        var bundle = CalculationBundle(RuleCalculationSite.BuildingUpkeep,
            "return {run=function(ctx,builtin) if ctx.building_id==4 then error('secret') end return 3 end}").Load();
        f.Rules.Calculations = RuleCalculationContent.Bind(bundle.Calculations, f.Rules.Snapshot(), compiler);
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Barracks, true);
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Temple, true);
        f.World.Civilizations[1].Gold = 100;
        Throws<RuleHookException>(() => new BuildingMaintenance(f.World, f.Rules, _ => { }).Run(new(0)));
        Equal(97, f.World.Civilizations[1].Gold); // Prior building payment survives a later quote failure.
    }
}
