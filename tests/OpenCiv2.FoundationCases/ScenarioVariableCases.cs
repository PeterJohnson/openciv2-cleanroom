using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static JsonNode ScenarioVariableDocument()
    {
        var document = BehaviorDocument(); document["format"] = "openciv2-rule-behaviors/2";
        document["scenario"] = JsonNode.Parse("""{"version":3,"variables":[{"id":"campaign.title","initial":"世界"},{"id":"campaign.open","initial":false},{"id":"campaign.phase","initial":0}]}""");
        document["requirements"]!["terrain.fortress.technology"] = ScenarioEquals("campaign.open", JsonValue.Create(true)!);
        BuildingBehaviorRow(document, "building.bank")["dependencies"] = ScenarioEquals("campaign.open", JsonValue.Create(true)!);
        SetModifier(document, RuleModifierSite.NavalNuclearMovement, 2, 0,
            new JsonObject { ["scenarioAtLeast"] = new JsonObject { ["id"] = "campaign.phase", ["value"] = 2 } });
        return document;
    }
    private static JsonObject ScenarioEquals(string id, JsonNode value) => new()
    { ["scenarioEquals"] = new JsonObject { ["id"] = id, ["value"] = value } };
    private static GameplayBundle ScenarioVariableBundle()
    { var input = BehaviorBundle(ScenarioVariableDocument()); input.Custom(); return input.Load(); }
    public static void WithScenarioVariableOwner(Action<SinglePlayerGame, SessionRuntime> run)
    {
        using var fixture = new LoadedOwnerFixture();
        using var game = StartNativeOwner(fixture, NativeOwnerSelection(fixture, [], selectedBundle: ScenarioVariableBundle()));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        run(game, fixture.Candidate!);
    }
    private static CommandRequest SetScenarioVariable(string name, CommandValue value) => new(value.Kind switch
    { ValueKind.Integer => SessionRuntime.ScenarioSetInteger, ValueKind.Boolean => SessionRuntime.ScenarioSetBoolean, _ => SessionRuntime.ScenarioSetText },
        new([new("name", new CommandValue.Text(name)), new("value", value)]));
    private static void ScenarioVariableContent()
    {
        var bundle = ScenarioVariableBundle(); Equal(bundle, bundle.Archive!.Load());
        Equal(3u, bundle.Behaviors.Scenario!.Version);
        Equal("campaign.open", bundle.Behaviors.Scenario.Definitions[0].Id);
        Throws<NotSupportedException>(() => SinglePlayerRules.Validate(bundle, bundle.Values));
        SinglePlayerRules.Validate(bundle, bundle.Values, nativeScenario: true);
        var document = ScenarioVariableDocument(); document["format"] = "openciv2-rule-behaviors/1";
        Throws<ContentException>(() => RuleBehaviorContent.Parse(BehaviorBytes(document)));
        document = ScenarioVariableDocument(); document["scenario"]!["variables"]![1]!["id"] = "campaign.phase";
        Throws<ContentException>(() => RuleBehaviorContent.Parse(BehaviorBytes(document)));
        document = ScenarioVariableDocument(); document["scenario"]!["variables"]![2]!["initial"] = 2147483648L;
        Throws<ContentException>(() => RuleBehaviorContent.Parse(BehaviorBytes(document)));
        document = ScenarioVariableDocument(); document["requirements"]!["terrain.fortress.technology"] = ScenarioEquals("campaign.absent", JsonValue.Create(true)!);
        Throws<ContentException>(() => RuleBehaviorContent.Bind(RuleBehaviorContent.Parse(BehaviorBytes(document)), new()));
        document = ScenarioVariableDocument(); document["requirements"]!["terrain.fortress.technology"] = ScenarioEquals("campaign.phase", JsonValue.Create(true)!);
        Throws<ContentException>(() => RuleBehaviorContent.Bind(RuleBehaviorContent.Parse(BehaviorBytes(document)), new()));
    }
    private static void ScenarioVariableCodec()
    {
        var schema = ScenarioVariableBundle().Behaviors.Scenario!; var state = new ScenarioVariables(); state.Initialize(schema);
        Equal(true, state.Set(0, new(Boolean: true))); Equal(false, state.Set(0, new(Boolean: true))); Equal(1ul, state.Revision);
        Throws<ArgumentException>(() => state.Set(0, new(Integer: 1))); Equal(1ul, state.Revision);
        state.Set(1, new(Integer: int.MinValue)); state.Set(2, new(Text: "\0\ud800世界"));
        var saved = state.Capture()!; byte[] bytes = NativeScenarioVariableCodec.Encode(saved);
        var decoded = NativeScenarioVariableCodec.Decode(bytes); Equal(saved, decoded);
        BytesEqual(bytes, NativeScenarioVariableCodec.Encode(decoded)); Array.Fill(bytes, (byte)0); Equal(saved, decoded);
        var second = new ScenarioVariables(); second.Restore(decoded); second.Set(0, new(Boolean: false)); Equal(true, state.Read(0).Boolean);
        state.Restore(saved with { Revision = ulong.MaxValue });
        Equal(false, state.Set(0, new(Boolean: true))); Throws<InvalidOperationException>(() => state.Set(0, new(Boolean: false)));
        Equal(true, state.Read(0).Boolean);
        foreach (int offset in new[] { 12, 16 })
        {
            bytes = NativeScenarioVariableCodec.Encode(saved); BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), int.MaxValue);
            SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
            Throws<InvalidDataException>(() => NativeScenarioVariableCodec.Decode(bytes));
        }
        bytes = NativeScenarioVariableCodec.Encode(saved); bytes[^1] ^= 1; Throws<InvalidDataException>(() => NativeScenarioVariableCodec.Decode(bytes));
        var process = new ProcessContext(); var world = new GameState(process);
        process.Rules.Definitions.Behaviors = RuleBehaviorContent.Bind(ScenarioVariableBundle().Behaviors, new());
        world.ScenarioVariables.Restore(saved);
        bytes = NativeWorldCodec.Encode(world, process); Equal(true, bytes.AsSpan().StartsWith("OC2WLD02"u8));
        var restored = NativeWorldCodec.Decode(bytes); Equal(saved, restored.World.ScenarioVariables.Capture());
        BytesEqual(bytes, NativeWorldCodec.Encode(restored.World, restored.Process));
        var oldProcess = new ProcessContext(); Equal(true, NativeWorldCodec.Encode(new(oldProcess), oldProcess).AsSpan().StartsWith("OC2WLD01"u8));
        Throws<InvalidDataException>(() => NativeWorldCodec.Encode(world, oldProcess));
        Throws<ArgumentException>(() => NativeScenarioVariableCodec.Encode(saved with { Schema = schema with { Version = uint.MaxValue } }));
        var maximum = new ScenarioVariableSchema(1, new(Enumerable.Range(0, 128).Select(i =>
            new ScenarioVariableDefinition("a" + i.ToString("D3", System.Globalization.CultureInfo.InvariantCulture) + new string('x', 124), new(Text: new string('界', 256))))));
        var full = new ScenarioVariableState(maximum, 0, new(maximum.Definitions.Select(d => d.Initial)));
        Equal(full, NativeScenarioVariableCodec.Decode(NativeScenarioVariableCodec.Encode(full)));
    }
    private static void ScenarioVariableRuleSites()
    {
        ScenarioVariableHooks(new HookTestCompiler());
        var work = new WorkFixture(); BindBuildingBehavior(work.Rules, ScenarioVariableDocument());
        work.World.ScenarioVariables.Initialize(work.Rules.Behaviors.Scenario!);
        Equal("rule_requirement", work.Check(UnitOrder.Fortress)!.Code);
        work.World.ScenarioVariables.Set(0, new(Boolean: true)); Equal(null, work.Check(UnitOrder.Fortress));
        var city = new AvailabilityFixture(); BindBuildingBehavior(city.Data.Rules, ScenarioVariableDocument());
        city.Data.World.ScenarioVariables.Initialize(city.Data.Rules.Behaviors.Scenario!);
        Equal(false, city.Can(BuildingIds.Bank)); city.Data.World.ScenarioVariables.Set(0, new(Boolean: true)); Equal(true, city.Can(BuildingIds.Bank));
        var (world, rules) = ActivationWorld(); BindBuildingBehavior(rules, ScenarioVariableDocument());
        world.ScenarioVariables.Initialize(rules.Behaviors.Scenario!); world.Globals.Rules.NormalCombat = true;
        var unit = new Unit { Owner = new(1), Type = new(1) };
        Equal(6, UnitMovement.Allowance(world, rules, unit)); world.ScenarioVariables.Set(1, new(Integer: 2));
        var before = world.ScenarioVariables.Capture();
        for (int i = 0; i < 5; ++i) { Equal(12, UnitMovement.Allowance(world, rules, unit)); }
        Equal(before, world.ScenarioVariables.Capture()); world.ScenarioVariables.Set(1, new(Integer: 1)); Equal(6, UnitMovement.Allowance(world, rules, unit));
    }
    public static void ScenarioVariableHooks(IRuleHookCompiler compiler)
    {
        var input = HookBundle();
        input.Files["behaviors.json"] = BehaviorBytes(ScenarioVariableDocument());
        input.Manifest["behaviors"]!["sha256"] = ContentIdentity.Sha256(input.Files["behaviors.json"]);
        input.Manifest["hooks"]![0]!["inputs"]![0]!["fact"] = ScenarioEquals("campaign.open", JsonValue.Create(true)!);
        var bundle = input.Load(); var work = new WorkFixture();
        work.Rules.Behaviors = RuleBehaviorContent.Bind(bundle.Behaviors, work.Rules.Snapshot());
        work.Rules.Hooks = RuleHookContent.Bind(bundle.Hooks, work.Rules.Snapshot(), compiler);
        work.World.ScenarioVariables.Initialize(bundle.Behaviors.Scenario!);
        Equal(false, RuleBehaviorEvaluation.Requirement(RuleRequirementSite.FortressTechnology, new(work.World, work.Rules, 1)));
        work.World.ScenarioVariables.Set(0, new(Boolean: true));
        Equal(null, work.Check(UnitOrder.Fortress));
        var before = work.World.ScenarioVariables.Capture();
        for (int i = 0; i < 3; ++i) { Equal(null, work.Check(UnitOrder.Fortress)); }
        Equal(before, work.World.ScenarioVariables.Capture());
    }
    private static void ScenarioVariableOwner()
    {
        WithScenarioVariableOwner((game, runtime) =>
        {
            var grant = ScenarioAccess(ScenarioReadScope.Variables,
                [SessionRuntime.ScenarioSetBoolean, SessionRuntime.ScenarioSetInteger, SessionRuntime.ScenarioSetText, SessionRuntime.ScenarioDialog],
                new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer));
            var client = game.BindScenario(ReplayScript, 1, grant);
            using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript);
            var page = client.Variables(); Equal(3, page.Total);
            Equal(CommandStatus.Rejected, game.Player.Submit(SetScenarioVariable("campaign.open", new CommandValue.Boolean(true))).Status);
            Equal("scenario_variable_unknown", client.Submit(SetScenarioVariable("absent", new CommandValue.Boolean(true))).Code);
            Equal("scenario_variable_type", client.Submit(SetScenarioVariable("campaign.open", new CommandValue.Integer(1))).Code);
            var change = client.Submit(SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
            var pendingSave = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
            WithRestoredNativeOwnerState(pendingSave, (restored, target) =>
            {
                Equal(true, restored.Game.AdvanceOne()); Equal(true, target.World.ScenarioVariables.Read(0).Boolean);
                Equal(1ul, target.World.ScenarioVariables.Revision); Equal(false, restored.Game.AdvanceOne());
            });
            Equal(false, runtime.World.ScenarioVariables.Read(0).Boolean);
            Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, client.Result(change.Correlation.Command)!.Status);
            Equal(true, client.Variables(revision: page.Revision).Stale); Equal(new CommandValue.Boolean(false), page.Items[0].Value);
            var repeat = client.Submit(SetScenarioVariable("campaign.open", new CommandValue.Boolean(true))); Equal(true, game.AdvanceOne());
            Equal(new CommandValue.Boolean(false), CommandDescriptor.Value(client.Result(repeat.Correlation.Command)!.Result, "changed"));
            var phase = client.Submit(SetScenarioVariable("campaign.phase", new CommandValue.Integer(2))); Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Completed, client.Result(phase.Correlation.Command)!.Status);
            var dialog = client.Submit(ScenarioChoiceRequest(game.Player.Identity.Participant)); Equal(true, game.AdvanceOne());
            var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
            WithRestoredNativeOwnerState(saved, (restored, target) =>
            {
                Equal(runtime.World.ScenarioVariables.Capture(), target.World.ScenarioVariables.Capture());
                Equal(true, restored.Game.Player.Reply(restored.Scenarios[0].Result(dialog.Correlation.Command)!.Interaction!.Id, 0).Accepted);
                Equal(true, restored.Game.AdvanceOne()); Equal(2ul, target.World.ScenarioVariables.Revision);
            });
            using var next = new LoadedOwnerFixture(); using var replayed = RunNativeReplay(NativeReplayRoundTrip(recording.Capture()), next);
            SameNativeReplayWorld(runtime, next.Candidate!);
        });
    }
}
