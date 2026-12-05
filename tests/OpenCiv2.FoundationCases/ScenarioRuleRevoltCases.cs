using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static void WithNativeScenarioRevoltOwner(Action<SinglePlayerGame, SessionRuntime, UnitTarget, CityTarget> run,
        bool treaty = true)
    {
        var document = ScenarioVariableDocument();
        document["scenario"]!["variables"]!.AsArray().Single(v => v!["id"]!.GetValue<string>() == "campaign.open")!["initial"] = true;
        BuildingBehaviorRow(document, "building.bank")["dependencies"] = new JsonObject
        { ["all"] = new JsonArray(ScenarioEquals("campaign.open", JsonValue.Create(true)!), RadioGate()) };
        var bundle = BehaviorBundle(document); bundle.Custom();
        WithNativeEspionageOwner(run, treaty, null, bundle.Load(), pack =>
        {
            pack.Manifest["files"]!["events"] = pack.Source("revolt-events.json", new JsonObject
            {
                ["format"] = "openciv2-events/1",
                ["events"] = new JsonArray(NativeEventRow(
                    """{"type":"cityTaken","cityName":"Last Citadel","attacker":{"special":"anybody"},"defender":{"special":"anybody"}}""",
                    """{"changeTreasury":{"receiver":{"civilizationSlot":4},"amount":17},"showText":{"lines":["Revolt event applied"]}}""", true))
            }.ToJsonString());
        });
    }

    public static void PrepareNativeScenarioRevolt(SinglePlayerGame game, bool open, bool known)
    {
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var options = game.Editor.InspectScenario()!;
        Equal(true, game.Editor.ApplyScenario(new(ScenarioWorldEditKind.NoConquestTechnology, options.Revision)).Accepted);
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.Variables,
            [SessionRuntime.ScenarioSetBoolean, SessionRuntime.ScenarioTechnology],
            new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer)));
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(open)));
        if (known) RunScenarioRuleCommand(game, client, ScenarioTechnologyRequest(game.Player.Identity.Observer.Value, AdvanceIds.Radio));
    }

    // V06 §8 → C09/C06/S02: real movement, paid revolt and new-owner production repair.
    private static void ScenarioRuleIncitedProduction()
    {
        foreach (var (treaty, payment) in new[] { (false, 1), (true, 1), (true, 2) })
            foreach (var (open, known) in new[] { (false, true), (true, false), (true, true) })
                WithNativeScenarioRevoltOwner((game, runtime, unit, city) =>
                {
                    using var recording = BeginFixtureNativeReplay(game);
                    PrepareNativeScenarioRevolt(game, open, known);
                    var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
                    void Execute(SinglePlayerGame owner, SessionRuntime state)
                    {
                        int actor = owner.Player.Identity.Observer.Value, victim = state.World.Entities.Cities.At(city.Slot).Owner.Value;
                        int gold = state.World.Civilizations[actor].Gold, victimGold = state.World.Civilizations[victim].Gold;
                        int subversions = state.World.Civilizations[actor].SubversionCount;
                        Equal(null, owner.Player.ObserveProductionChoices(city));
                        var menu = ReachNativeEspionageMenu(owner, unit);
                        var offer = ReplyOwnedOutcome(owner, menu, (int)CityMission.Incite);
                        Equal("Incite a revolt in Last Citadel for 71?", offer.Interaction!.Spec.Prompt);
                        Equal(treaty ? "Native incident" : "Native payment", offer.Interaction.Spec.Options!.Single(o => o.Value == 1).Label);
                        Equal(false, owner.CanCaptureNativeScenarioOwner);
                        var result = ReplyOwnedOutcome(owner, offer, payment);
                        bool sawEvent = false, sawReport = false;
                        for (int i = 0; i < 1000 && !result.Status.Terminal(); ++i)
                        {
                            if (result.Interaction is { } prompt)
                            {
                                Equal(owner.Player.Identity.Participant, prompt.Recipient);
                                if (prompt.Spec.Prompt.Contains("Revolt event applied", StringComparison.Ordinal))
                                {
                                    Equal(false, sawEvent); sawEvent = true;
                                    Equal(gold - 71 * payment + 42 + 17, state.World.Civilizations[actor].Gold);
                                    Equal(false, state.World.Events.Collection.At(0).Values.Actions.Consumed);
                                }
                                if (prompt.Spec.CityReport is not null)
                                {
                                    Equal(false, sawReport); sawReport = true;
                                    Equal(city, ((CommandValue.City)prompt.Spec.Target!).Value);
                                    Equal(open && known ? -BuildingIds.Bank : UnitTypeIds.Warriors,
                                        (int)state.World.Entities.Cities.At(city.Slot).Production);
                                }
                                result = ReplyOwnedOutcome(owner, result, prompt.Spec.DefaultChoice ?? prompt.Spec.Choices[0]);
                            }
                            else { owner.AdvanceOne(); result = owner.Player.Result(result.Correlation.Command)!; }
                        }
                        Equal(CommandStatus.Completed, result.Status);
                        Equal(true, sawEvent); Equal(true, sawReport);
                        Equal(city.Token, state.World.Entities.Cities.At(city.Slot).Token);
                        Equal(actor, (int)state.World.Entities.Cities.At(city.Slot).Owner.Value);
                        Equal(gold - 71 * payment + 42 + 17, state.World.Civilizations[actor].Gold);
                        Equal(victimGold - 42, state.World.Civilizations[victim].Gold);
                        Equal(subversions + 2, (int)state.World.Civilizations[actor].SubversionCount);
                        Equal(true, state.World.Events.Collection.At(0).Values.Actions.Consumed);
                        Equal(true, state.World.Globals.CivsAlive.Contains(victim));
                        Equal(known, state.World.Civilizations[actor].Advances.Contains(AdvanceIds.Radio));
                        Equal(open && known, owner.Player.ObserveProductionChoices(city)!.Options.Any(o => o.Id == -BuildingIds.Bank));
                        Equal(true, owner.CanCaptureNativeScenarioOwner);
                    }
                    Execute(game, runtime);
                    WithRestoredNativeOwnerState(saved, (restored, state) => { Execute(restored.Game, state); SameNativeReplayWorld(runtime, state); });
                    WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (_, state) => SameNativeReplayWorld(runtime, state));
                    WithReplayedNativeScenario(recording.Capture(), (_, state) => SameNativeReplayWorld(runtime, state));
                }, treaty);
    }
}
