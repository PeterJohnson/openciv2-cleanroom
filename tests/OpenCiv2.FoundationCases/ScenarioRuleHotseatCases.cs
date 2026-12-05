using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CommandUpdate HotseatScenarioRuleCommand(HotseatGame game, IScenarioClient client, CommandRequest request)
    {
        var submitted = client.Submit(request);
        PumpHotseatOwner(game, () => client.Result(submitted.Correlation.Command)!.Status.Terminal());
        var result = client.Result(submitted.Correlation.Command)!;
        Equal(CommandStatus.Completed, result.Status);
        return result;
    }

    private static CommandUpdate HotseatRulePlayerCommand(HotseatGame game, CommandRequest request)
    {
        var player = game.Player!;
        var submitted = player.Submit(request);
        PumpHotseatOwner(game, () => player.Result(submitted.Correlation.Command)!.Status.Terminal());
        return player.Result(submitted.Correlation.Command)!;
    }

    public static void WithScenarioRuleHotseat(Action<HotseatGame, SessionRuntime, IScenarioClient, CityTarget, UnitTarget, UnitTarget> run,
        string? ruleTaskSource = null)
    {
        using var fixture = new HotseatScenarioFixture(protect: false);
        var input = fixture.Load.Input.Source.Entry.Input;
        var units = input.Definitions.Units.ToArray(); var buildings = input.Definitions.Improvements.ToArray();
        units[33] = units[33] with { Movement = 6, Domain = RuleDomain.Sea };
        buildings[BuildingIds.Bank] = buildings[BuildingIds.Bank] with { Prerequisite = AdvanceReference.None };
        fixture.Load.Input.Source.Entry.Input = input with
        { Definitions = input.Definitions with { Units = new(units), Improvements = new(buildings) }, MovementPoints = new(units.Select(u => (int)u.Movement / 3)) };
        var document = ScenarioVariableDocument();
        SetModifier(document, RuleModifierSite.NavalNuclearMovement, 2, 0, new JsonObject
        { ["all"] = new JsonArray(RadioGate(), new JsonObject { ["scenarioAtLeast"] = new JsonObject { ["id"] = "campaign.phase", ["value"] = 2 } }) });
        var bundle = BehaviorBundle(document); bundle.Custom();
        var selected = NativeHotseatSelection(fixture, [], selectedBundle: bundle.Load(), configure: pack =>
        {
            pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", NativeEspionageDocument().ToJsonString());
            pack.Manifest["files"]!["council"]!["en"] = pack.Source("council.en.json", new CouncilInput().Document.ToJsonString());
            var task = ScenarioTaskInput(pack);
            task["operations"] = new JsonArray(SessionRuntime.ScenarioMoney, SessionRuntime.ScenarioDialog,
                SessionRuntime.ScenarioSetBoolean, SessionRuntime.ScenarioSetInteger, SessionRuntime.ScenarioTechnology, SessionRuntime.ScenarioCreateUnit);
            DeclareScenarioTask(pack, task);
            if (ruleTaskSource is not null)
            {
                var rules = task.DeepClone(); rules["id"] = "task.rules";
                rules["source"] = pack.Source("tasks/rules.lua", ruleTaskSource);
                rules["execution"] = "steps"; rules["stateVersion"] = 7;
                pack.Manifest["scenarios"]![0]!["scripts"] = pack.Source("tasks/catalog.json", new JsonObject
                { ["format"] = "openciv2-scenario-scripts/1", ["tasks"] = new JsonArray(task.DeepClone(), rules) }.ToJsonString());
            }
        }) with
        { EnableScripts = true };
        var game = StartNativeHotseat(fixture, selected).Game!;
        PumpHotseatOwner(game, () => game.CanSave);
        var runtime = fixture.Runtime; var actor = game.Player!.Identity.Observer;
        var task = game.BindDeclaredScenarioScript("task.main");
        var founder = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        MapPoint Point(Terrain terrain) => Enumerable.Range(0, runtime.World.Map.Geometry.Area).Select(runtime.World.Map.Geometry.Coordinates)
            .Where(p => p != founder.Position && runtime.World.Map.TileAt(p).Terrain == terrain
                && runtime.World.Map.UnitOwner(p) is null && runtime.World.Map.CityOwner(p) is null
                && (runtime.World.Map.TileAt(p).Features & (MapFeatures.Fortification | MapFeatures.CitySite)) == 0)
            .OrderBy(p => runtime.World.Map.Geometry.WeightedDistance(founder.Position, p, runtime.World.Globals.Rules.FlatWorld)).First();
        var workPoint = Point(Terrain.Grassland); var seaPoint = Point(Terrain.Ocean);
        HotseatScenarioRuleCommand(game, task, ScenarioCreationRequest(actor, workPoint));
        HotseatScenarioRuleCommand(game, task, ScenarioCreationRequest(actor, seaPoint, type: 33));
        Equal(CommandStatus.Completed, HotseatRulePlayerCommand(game, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(founder.Slot, founder.Token)))]))).Status);
        PumpHotseatOwner(game, () => game.CanSave);
        Equal(actor, game.Player!.Identity.Observer);
        var city = game.Player.OwnCities().Records.Single();
        var worker = game.Player.OwnUnits().Records.Single(u => u.Position == workPoint && u.Type.Value == 0);
        var ship = game.Player.OwnUnits().Records.Single(u => u.Type.Value == 33);
        run(game, runtime, ruleTaskSource is null ? task : game.BindDeclaredScenarioScript("task.rules"),
            new(city.Slot, city.Token), new(worker.Slot, worker.Token), new(ship.Slot, ship.Token));
    }

    private static void InspectScenarioHotseatRules(HotseatGame owner, CityTarget city, UnitTarget worker, UnitTarget ship, bool enabled)
    {
        Equal(enabled, owner.Player!.ObserveProductionChoices(city)!.Options.Any(o => o.Id == -BuildingIds.Bank));
        Equal(enabled, owner.Player.ObserveTerrainWorkChoices(worker)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress).Rejection is null);
        Equal(enabled ? 12 : 6, owner.Player.ObserveSinglePlayer()!.Units.Single(u => u.Unit.Slot == ship.Slot).MovementAllowance);
    }

    public sealed record ScenarioRuleHotseatChoice(NativeHotseatOwnerState State, CityTarget City, UnitTarget Worker,
        UnitTarget Ship, int Actor, int Gold, CommandId Command);

    public static void WithScenarioRuleHotseatChoice(bool accepted, Action<ScenarioRuleHotseatChoice> run)
        => WithScenarioRuleHotseat((game, runtime, task, city, worker, ship) =>
        {
            var (actor, gold, command) = PrepareScenarioRuleHotseatChoice(game, runtime, task, city, worker, ship, accepted, 0);
            run(new(RoundTripHotseatOwner(game.CaptureNativeScenarioOwner()), city, worker, ship, actor, gold, command));
        });

    private static (int Actor, int Gold, CommandId Command) PrepareScenarioRuleHotseatChoice(HotseatGame game,
        SessionRuntime runtime, IScenarioClient task, CityTarget city, UnitTarget worker, UnitTarget ship, bool accepted, int choice)
    {
        int actor = game.Player!.Identity.Observer.Value;
        var original = game.Player;
        var recipient = task.Grant.Recipients.Single(r => r.Civilization.Value != actor);
        InspectScenarioHotseatRules(game, city, worker, ship, false);
        CommandRequest Work() => new(SinglePlayerSession.Work,
            new([new("unit", new CommandValue.Unit(worker)), new("job", new CommandValue.Integer((int)UnitOrder.Fortress))]));
        Equal(CommandStatus.Failed, HotseatRulePlayerCommand(game, Work()).Status);
        Equal("command_not_available", original.Submit(SetScenarioVariable("campaign.open", new CommandValue.Boolean(true))).Code);
        HotseatScenarioRuleCommand(game, task, SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
        HotseatScenarioRuleCommand(game, task, SetScenarioVariable("campaign.phase", new CommandValue.Integer(2)));
        Equal(6, original.ObserveSinglePlayer()!.Units.Single(u => u.Unit.Slot == ship.Slot).MovementAllowance);
        HotseatScenarioRuleCommand(game, task, ScenarioTechnologyRequest(actor, AdvanceIds.Radio));
        InspectScenarioHotseatRules(game, city, worker, ship, true);
        Equal(CommandStatus.Completed, HotseatRulePlayerCommand(game, new(SinglePlayerSession.Production,
            new([new("city", new CommandValue.City(city)), new("type", new CommandValue.Integer(-BuildingIds.Bank))]))).Status);
        int gold = runtime.World.Civilizations[actor].Gold;
        HotseatScenarioRuleCommand(game, task, ScenarioMoneyRequest(13, actor));
        var command = task.Submit(ScenarioChoiceRequest(recipient.Participant)).Correlation.Command;
        Equal(true, game.AdvanceOne());
        Equal(null, original.Result(command));
        PumpHotseatOwner(game, () => game.PendingAccess is not null);
        CheckRevoked(original, AccessFailure.Revoked);
        Equal(null, game.Player); Equal(null, game.Decision);
        Equal(true, game.AnswerAccess(game.PendingAccess!, true));
        var foreign = game.Player!;
        Equal(recipient.Civilization, foreign.Identity.Observer);
        Equal(null, foreign.ObserveProductionChoices(city)); Equal(null, foreign.ObserveTerrainWorkChoices(worker));
        Equal(false, foreign.OwnUnits().Records.Any(u => u.Slot == ship.Slot));
        Equal(CommandStatus.Rejected, foreign.Submit(new(SinglePlayerSession.EndTurn, new([]))).Status);
        var question = game.Decision!.Interaction!;
        if (accepted)
        { Equal(true, foreign.Reply(question.Id, choice).Accepted); Equal(false, foreign.Reply(question.Id, choice).Accepted); }
        return (actor, gold, command);
    }

    // M5-R02/R03/R04 + N04: declared effects/rules survive a different seat's private choice.
    private static void ScenarioRuleHotseatPrivateContinuation()
    {
        foreach (bool accepted in new[] { false, true })
            foreach (int choice in new[] { 0, 1 })
                WithScenarioRuleHotseat((game, runtime, task, city, worker, ship) =>
                {
                    var (actor, gold, command) = PrepareScenarioRuleHotseatChoice(game, runtime, task, city, worker, ship, accepted, choice);
                    void Inspect(HotseatGame owner, bool enabled) => InspectScenarioHotseatRules(owner, city, worker, ship, enabled);
                    CommandRequest Work() => new(SinglePlayerSession.Work,
                        new([new("unit", new CommandValue.Unit(worker)), new("job", new CommandValue.Integer((int)UnitOrder.Fortress))]));
                    var saved = RoundTripHotseatOwner(game.CaptureNativeScenarioOwner());
                    WithRestoredHotseatScenario(saved, (restored, state) =>
                    {
                        Equal(null, restored.Player); Equal(null, restored.Decision); Equal(false, restored.AdvanceOne());
                        SameHotseatOwners(runtime, state);
                        Equal(true, restored.AnswerAccess(restored.PendingAccess!, true));
                        var resumed = restored.RestoreDeclaredScenarioScript("task.main");
                        Equal(task.Identity, resumed.Identity);
                        Equal(null, restored.Player!.ObserveProductionChoices(city));
                        foreach (var (owner, client, data) in new[] { (game, task, runtime), (restored, resumed, state) })
                        {
                            var privatePlayer = owner.Player!;
                            if (!accepted) Equal(true, privatePlayer.Reply(owner.Decision!.Interaction!.Id, choice).Accepted);
                            PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer.Value == actor);
                            CheckRevoked(privatePlayer, AccessFailure.Revoked);
                            Equal(null, owner.Player!.Result(command));
                            Equal(new CommandValue.Text(choice == 0 ? "accept" : "decline"), CommandDescriptor.Value(client.Result(command)!.Result, "choice"));
                            Equal(gold + 13, data.World.Civilizations[actor].Gold);
                            Inspect(owner, true);
                            HotseatScenarioRuleCommand(owner, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(choice == 0)));
                            HotseatScenarioRuleCommand(owner, client, SetScenarioVariable("campaign.phase", new CommandValue.Integer(choice == 0 ? 2 : 1)));
                            HotseatScenarioRuleCommand(owner, client, ScenarioMoneyRequest(choice == 0 ? 5 : 7, actor));
                            Inspect(owner, choice == 0);
                            Equal(gold + 13 + (choice == 0 ? 5 : 7), data.World.Civilizations[actor].Gold);
                        }
                        SameHotseatOwners(runtime, state);
                        for (int handoff = 0; handoff < 2; ++handoff)
                            foreach (var owner in new[] { game, restored })
                            {
                                var previous = owner.Player!;
                                var previousObserver = previous.Identity.Observer;
                                _ = previous.Submit(new(SinglePlayerSession.EndTurn, new([])));
                                PumpHotseatOwner(owner, () => owner.CanSave && owner.Player!.Identity.Observer != previousObserver);
                                CheckRevoked(previous, AccessFailure.Revoked);
                                if (owner.Player!.Identity.Observer.Value != actor) Equal(null, owner.Player.ObserveProductionChoices(city));
                                else Inspect(owner, choice == 0);
                            }
                        foreach (var owner in new[] { game, restored })
                            Equal(choice == 0 ? CommandStatus.Completed : CommandStatus.Failed,
                                HotseatRulePlayerCommand(owner, Work()).Status);
                        SameHotseatOwners(runtime, state);
                        WithRestoredHotseatScenario(RoundTripHotseatOwner(restored.CaptureNativeScenarioOwner()), (_, final) => SameHotseatOwners(state, final));
                    });
                });
    }
}
