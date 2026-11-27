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
    private static void HookMechanicSites() => HookGameplayMechanics(new HookTestCompiler());
    private static void HookOwnerContinuations() => HookGameplayOwners(new HookTestCompiler());
    private const string HookGameplaySource = "return {fortress=function(ctx) return ctx.known end, " +
        "content=function(ctx) if not ctx.known then return 0 end return math.min(2,math.floor(ctx.size/8)) end}";
    private const string HookFailureSource = "return {fortress=function(ctx) return ctx.known end, content=function(ctx) if ctx.known then error('private fact') end return 0 end}";

    private static BundleInput HookBundle(string source = HookGameplaySource)
    {
        var input = BehaviorBundle(); input.Custom(); input.Files["rules.lua"] = Encoding.UTF8.GetBytes(source);
        JsonObject Descriptor(string id, string site, string export, bool predicate, JsonArray fields) => new()
        {
            ["id"] = id,
            ["site"] = site,
            ["api"] = RuleHookApi.Version,
            ["profile"] = RuleHookApi.NumericProfile,
            ["path"] = "rules.lua",
            ["sha256"] = ContentIdentity.Sha256(input.Files["rules.lua"]),
            ["export"] = export,
            ["binding"] = "replace",
            ["inputs"] = fields,
            ["output"] = new JsonObject { ["kind"] = predicate ? "boolean" : "integer", ["minimum"] = 0, ["maximum"] = predicate ? 1 : 2 }
        };
        input.Manifest["hooks"] = new JsonArray(
            Descriptor("fortress-gate", "terrain.fortress.technology", "fortress", true,
                new(new JsonObject { ["name"] = "known", ["fact"] = new JsonObject { ["knowsAdvance"] = "advance.radio" } })),
            Descriptor("colosseum-bonus", "building.colosseum.technology-content", "content", false,
                new(new JsonObject { ["name"] = "known", ["fact"] = new JsonObject { ["knowsAdvance"] = "advance.electronics" } },
                    new JsonObject { ["name"] = "size", ["integer"] = "city-size" })));
        return input;
    }

    // The Lua-free suite tests host/provider plumbing with this explicit test double.
    // Optional automation cases run the same public mechanic/owner cases with real compiled Lua.
    private sealed class HookTestCompiler : IRuleHookCompiler
    {
        public string Profile => RuleHookApi.NumericProfile;
        public string Identity => new('a', 64);
        public IRuleHookProgram Compile(RuleHookSignature signature, string source)
        {
            if (source is not (HookGameplaySource or HookFailureSource or HookLibraryFailureSource or HookRequirementFailureSource or HookNavalFailureSource) && source != HookGameplaySource + "\n")
                throw new InvalidOperationException("Unknown test fixture source");
            return new HookTestProgram(signature, inputs =>
            {
                if (source == HookNavalFailureSource || source == HookRequirementFailureSource && inputs[0].Value != 0) throw new RuleHookException(signature.Id, signature.Site, "script_error");
                if (signature.Export == "fortress") return RuleHookValue.Boolean(source != HookRequirementFailureSource && inputs[0].Value != 0);
                if (source == HookLibraryFailureSource && inputs[0].Value == 0 || source == HookFailureSource && inputs[0].Value != 0) throw new RuleHookException(signature.Id, signature.Site, "script_error");
                return RuleHookValue.Integer(source == HookLibraryFailureSource || inputs[0].Value == 0 ? 0 : Math.Min(2, inputs[1].Value / 8));
            });
        }
    }
    private sealed class HookTestProgram(RuleHookSignature signature, Func<OwnedList<RuleHookValue>, RuleHookValue> run) : IRuleHookProgram
    {
        public RuleHookSignature Signature => signature;
        public RuleHookValue Invoke(OwnedList<RuleHookValue> inputs, CancellationToken cancellationToken = default) => run(inputs);
    }
    private sealed class ChangedHookProvider(IRuleHookCompiler inner) : IRuleHookCompiler
    {
        public string Profile => inner.Profile;
        public string Identity => inner.Identity[0] == '0' ? new('1', 64) : new('0', 64);
        public IRuleHookProgram Compile(RuleHookSignature signature, string source) => inner.Compile(signature, source);
    }

    private static void HookSourceAdmission()
    {
        var input = HookBundle(); var bundle = input.Load();
        Equal(8, input.Requests.Count); Equal(1, input.Requests.Count(p => p == "rules.lua"));
        Equal(2, bundle.Hooks.Count); Equal(bundle, bundle.Archive!.Load()); Equal(false, bundle.ClassicValues);
        ContentError("classic-values-required", () => input.Load(true));
        var changed = HookBundle(); changed.Files["rules.lua"] = Encoding.UTF8.GetBytes(HookFailureSource);
        ContentError("hash-mismatch", () => changed.Load());
        foreach (var edit in new Action<JsonNode>[]
        {
            row => row["binding"] = "append", row => row["api"] = "unknown", row => row["profile"] = "unknown",
            row => row["profile"] = "openciv2-numeric-lua-pilot/1",
            row => row["unexpected"] = true, row => row["output"]!["kind"] = "integer",
            row => row["inputs"] = new JsonArray(new JsonObject { ["name"] = "size", ["integer"] = "city-size" }),
            row => row["inputs"] = new JsonArray(new JsonObject { ["name"] = "known", ["fact"] = new JsonObject { ["any"] = new JsonArray(true) } })
        })
        {
            var invalid = HookBundle(); edit(invalid.Manifest["hooks"]![0]!);
            ContentError("invalid-content", () => invalid.Load());
        }
        var duplicate = HookBundle(); duplicate.Manifest["hooks"]!.AsArray().Add(duplicate.Manifest["hooks"]![0]!.DeepClone());
        ContentError("invalid-content", () => duplicate.Load());
        var reordered = HookBundle(); var list = reordered.Manifest["hooks"]!.AsArray();
        var first = list[0]!.DeepClone(); list[0] = list[1]!.DeepClone(); list[1] = first;
        Equal(false, bundle.SemanticSha256 == reordered.Load().SemanticSha256);
        var whitespace = HookBundle(HookGameplaySource + "\n").Load(); Equal(false, bundle.SemanticSha256 == whitespace.SemanticSha256);
    }

    private static void HookBindingAdmission()
    {
        var bundle = HookBundle().Load(); var rules = new RuleDefinitions(); var compiler = new HookTestCompiler();
        ContentError("hook-provider-required", () => RuleHookContent.Bind(bundle.Hooks, rules, null));
        var bound = RuleHookContent.Bind(bundle.Hooks, rules, compiler)!;
        Equal(AdvanceIds.Radio, bound.Definitions[0].Inputs[0].Fact!.Reference);
        Equal(AdvanceIds.Electronics, bound.Definitions[1].Inputs[0].Fact!.Reference);
        var invalid = HookBundle(); invalid.Manifest["hooks"]![0]!["inputs"]![0]!["fact"] = new JsonObject { ["hasBuilding"] = "building.temple" };
        ContentError("unsupported-input", () => RuleHookContent.Bind(invalid.Load().Hooks, rules, compiler));
        invalid = HookBundle(); invalid.Manifest["hooks"]![0]!["inputs"]![0]!["fact"] = new JsonObject { ["knowsAdvance"] = "unknown.advance" };
        ContentError("unresolved-reference", () => RuleHookContent.Bind(invalid.Load().Hooks, rules, compiler));
        Equal(null, RuleHookContent.Bind(GameplayContent.Builtin.Hooks, rules, null));
        var installed = new RuleTables { Hooks = bound };
        var identity = GameRuleIdentityContent.Create(bundle, installed);
        Equal("openciv2-game-rules/2", identity.Format); Equal(compiler.Identity, identity.HookProviderSha256);
        Equal(identity, GameRuleIdentityContent.Decode(GameRuleIdentityContent.Encode(identity)));
        var capsule = RuleContinuationCodec.Encode(identity, bundle, [1, 2, 3]);
        Equal(bundle, RuleContinuationCodec.Decode(capsule).Bundle);
        Throws<InvalidDataException>(() => RuleContinuationCodec.Encode(identity with
        { Format = "openciv2-game-rules/1", HookBindingsSha256 = null, HookProviderSha256 = null }, bundle, [1]));
        var classic = GameRuleIdentityContent.Create(GameplayContent.Builtin, new());
        Equal("openciv2-game-rules/1", classic.Format);
        Equal(false, Encoding.UTF8.GetString(GameRuleIdentityContent.Encode(classic)).Contains("Hook"));
    }

    public static void HookGameplayMechanics(IRuleHookCompiler compiler)
    {
        var bundle = HookBundle().Load();
        var work = new WorkFixture(); work.Rules.Hooks = RuleHookContent.Bind(bundle.Hooks, work.Rules.Snapshot(), compiler);
        for (int i = 0; i < 3; ++i)
        {
            var rejection = work.Check(UnitOrder.Fortress)!;
            Equal("rule_hook", rejection.Code); Equal("fortress-gate", rejection.RuleIdentity);
            Equal("The configured requirement 'fortress-gate' is not met.", RuleRejectionPresentation.Describe(rejection, work.Rules));
        }
        Equal(0, work.Effects.Count); work.Know(AdvanceIds.Radio); Equal(null, work.Check(UnitOrder.Fortress));
        work.World.Civilizations[1].Advances = default; Equal("rule_hook", work.Check(UnitOrder.Fortress)!.Code);
        var city = WorkingFixture(); city.Rules.Hooks = RuleHookContent.Bind(bundle.Hooks, city.Rules.Snapshot(), compiler);
        BuildingQueries.SetBuilding(city.World, new(0), BuildingIds.Colosseum, true);
        city.World.Entities.Cities.Storage[0].Size = 20;
        Economy(city).Distribute(new(0), 0); Equal(3, city.World.Calculation.BuildingContent);
        city.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Electronics);
        // The replaced data operand is not even read: its deliberately invalid wonder
        // reference would fault if the old condition were evaluated alongside the hook.
        var displaced = BehaviorDocument();
        SetModifier(displaced, RuleModifierSite.ColosseumTechnologyContent, 99, when: new JsonObject { ["hasActiveWonder"] = "wonder.oracle" });
        BindBuildingBehavior(city.Rules, displaced); city.World.Globals.WonderCity[WonderIds.Oracle] = short.MaxValue;
        Economy(city).Distribute(new(0), 0); Equal(5, city.World.Calculation.BuildingContent);
        city.World.Entities.Cities.Storage[0].Size = 7;
        Economy(city).Distribute(new(0), 0); Equal(3, city.World.Calculation.BuildingContent);
        city.World.Entities.Cities.Storage[0].Size = 20;
        city.World.Globals.WonderCity[WonderIds.Oracle] = -1;
        city.Rules.Hooks = RuleHookContent.Bind(HookBundle(HookFailureSource).Load().Hooks, city.Rules.Snapshot(), compiler);
        try { new CityHappiness(city.World, city.Rules, city.Stacks).Calculate(new(0), 1); throw new InvalidOperationException("Expected hook failure"); }
        catch (RuleHookException error) { Equal("script_error", error.Code); Equal("colosseum-bonus", error.Hook); }
        Equal(city.World.Calculation.HistoryUnhappy[1] - 3, city.World.Mood.Unhappy);
    }

    private static byte[] HookCitySave(bool electronics = true, bool library = false)
    {
        using (var template = new LoadedOwnerFixture())
        {
            var settler = template.Active.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            Equal(CommandStatus.Completed, DriveOwnedGame(template.Active, template.Active.Player, new(SinglePlayerSession.Found,
                new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))]))).Status);
            var world = template.Source.Loaded!.World; var city = template.Active.Player.OwnCities().Records.Single();
            BuildingQueries.SetBuilding(world, city.Slot, BuildingIds.Colosseum, true);
            if (library) BuildingQueries.SetBuilding(world, city.Slot, BuildingIds.Library, true);
            world.Entities.Cities.At(city.Slot).Size = 16;
            ref var civilization = ref world.Civilizations[world.Entities.Cities.At(city.Slot).Owner.Value];
            civilization.Advances = civilization.Advances.With(AdvanceIds.Radio);
            if (electronics) civilization.Advances = civilization.Advances.With(AdvanceIds.Electronics);
            civilization.Gold = 1000; civilization.Government = Government.Fundamentalism;
            Equal(CoreSaveStatus.Success, template.Active.SaveClassic("hook-source.SAV", template.Source.Storage));
            return template.Source.Files["hook-source.SAV"];
        }
    }

    public static void HookGameplayOwners(IRuleHookCompiler compiler)
    {
        var bundle = HookBundle().Load();
        using (var generated = new GeneratedOwnerFixture())
        {
            generated.Services = generated.Services with { Bundle = bundle, RuleHooks = compiler };
            using var selected = generated.Start()!;
            Equal("openciv2-game-rules/2", selected.RuleIdentity.Format);
            Equal(compiler.Identity, selected.RuleIdentity.HookProviderSha256);
        }
        byte[] initial = HookCitySave();
        LoadedOwnerFixture Fixture(IRuleHookCompiler? provider, GameplayBundle? selection = null)
        {
            var fixture = new LoadedOwnerFixture(); fixture.Bytes = initial;
            fixture.Services = fixture.Services with { Bundle = selection ?? bundle, RuleHooks = provider };
            return fixture;
        }
        using var source = Fixture(compiler); using var owner = source.Load().Game!;
        var recording = owner.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        void Inspect()
        {
            var city = owner.Player.OwnCities().Records.Single();
            Equal(CommandStatus.Completed, DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.PrepareCity,
                new([new("city", new CommandValue.City(new(city.Slot, city.Token)))]))).Status);
            Equal(3 + Math.Min(2, city.Size / 8), source.Candidate!.World.Calculation.BuildingContent);
            var before = SinglePlayerSnapshot.Capture(owner.Player); var random = source.Candidate.GameplayRandom.Capture();
            int civilization = source.Candidate.World.Entities.Cities.At(city.Slot).Owner.Value;
            for (int i = 0; i < 8; ++i)
            {
                Equal(Math.Min(2, city.Size / 8), RuleBehaviorEvaluation.Modifier(RuleModifierSite.ColosseumTechnologyContent,
                    new(source.Candidate.World, source.Candidate.Process.Rules.Definitions, civilization, city.Slot)));
                Equal(true, RuleBehaviorEvaluation.Requirement(RuleRequirementSite.FortressTechnology,
                    new(source.Candidate.World, source.Candidate.Process.Rules.Definitions, civilization)));
            }
            Equal(before, SinglePlayerSnapshot.Capture(owner.Player)); Equal(random, source.Candidate.GameplayRandom.Capture());
        }
        Inspect();
        for (int i = 0; i < 2; ++i)
        {
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status); Inspect();
        }
        Equal(CoreSaveStatus.Success, owner.SaveContinuation("hooks.oc2save", source.Source.Storage));
        var tape = RoundTripOwnerTape(recording.Capture());
        using var target = Fixture(compiler); using var replayed = target.Load().Game!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Source.Storage);
        BytesEqual(source.Source.Files["hooks.oc2save"], target.Source.Files["hooks.oc2save"]);
        Equal(SinglePlayerSnapshot.Capture(owner.Player), SinglePlayerSnapshot.Capture(replayed.Player));
        Equal(source.Candidate!.GameplayRandom.Capture(), target.Candidate!.GameplayRandom.Capture());
        using var continuation = Fixture(compiler); using var resumed = LoadRuleCandidate(continuation, source.Source.Files["hooks.oc2save"]);
        Equal(owner.RuleIdentity, resumed.RuleIdentity); Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.Advance).Status);
        using var missing = Fixture(null); var original = SinglePlayerSnapshot.Capture(missing.Active.Player);
        ContentError("hook-provider-required", () => missing.Load()); Equal(original, SinglePlayerSnapshot.Capture(missing.Active.Player));
        using var mismatch = Fixture(new ChangedHookProvider(compiler));
        Throws<InvalidDataException>(() => LoadRuleCandidate(mismatch, source.Source.Files["hooks.oc2save"]));
        using var other = mismatch.Load().Game!; var unchanged = SinglePlayerSnapshot.Capture(other.Player);
        Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape, other, ReplayOwnerInitialization, _ => mismatch.Source.Storage));
        Equal(unchanged, SinglePlayerSnapshot.Capture(other.Player));
        using var changed = Fixture(compiler, HookBundle(HookGameplaySource + "\n").Load()); using var changedGame = changed.Load().Game!;
        var beforeChangedReplay = SinglePlayerSnapshot.Capture(changedGame.Player);
        Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape, changedGame, ReplayOwnerInitialization, _ => changed.Source.Storage));
        Equal(beforeChangedReplay, SinglePlayerSnapshot.Capture(changedGame.Player));
        using var fresh = new GeneratedOwnerFixture(); using var classic = fresh.Start()!;
        Equal("openciv2-game-rules/1", classic.RuleIdentity.Format); Equal(null, fresh.Loaded!.Process.Rules.Definitions.Hooks);
    }
}
