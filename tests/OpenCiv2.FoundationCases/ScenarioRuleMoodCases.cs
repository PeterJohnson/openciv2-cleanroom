using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // C04 facility-stage normalization precedes each government's own mood stage.
    // Native scenario integration expectations, not original-game observations.
    private static void ScenarioRuleMoodStages()
    {
        ScenarioRuleMoodBoundaries();
        foreach (var government in new[] { Government.Monarchy, Government.Communism, Government.Republic,
            Government.Democracy, Government.Fundamentalism }) ScenarioRuleMoodStages(government);
    }
    private static void ScenarioRuleMoodStages(Government government) => WithScenarioRuleIntegration((game, runtime, client, city) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        (int Before, int Facilities, int Final) Inspect(SinglePlayerGame owner, SessionRuntime state, bool enabled)
        {
            Equal(CommandStatus.Completed, DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.PrepareCity,
                new([new("city", new CommandValue.City(city))]))).Status);
            var work = state.World.Calculation;
            int before = work.HistoryUnhappy[1];
            Equal(true, before > 3); // Both branches must have observable, unsaturated input.
            Equal(0, work.ExcessUnhappy);
            Equal(enabled ? 0 : before - 3, (int)work.HistoryUnhappy[2]);
            Equal(true, work.HistoryUnhappy[3] <= work.HistoryUnhappy[2]);
            var report = owner.Player.ObserveCity(city)!.City;
            Equal((int)work.HistoryUnhappy[4], report.Citizens.Unhappy);
            Equal((int)work.HistoryHappy[4], report.Citizens.Happy);
            var random = state.GameplayRandom.Capture();
            Equal(report, owner.Player.ObserveCity(city)!.City);
            Equal(random, state.GameplayRandom.Capture());
            return (before, work.HistoryUnhappy[2], work.HistoryUnhappy[4]);
        }
        var baseline = Inspect(game, runtime, false);
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.phase", new CommandValue.Integer(2)));
        Equal(baseline, Inspect(game, runtime, false));
        RunScenarioRuleCommand(game, client, ScenarioTechnologyRequest(game.Player.Identity.Observer.Value, AdvanceIds.Radio));
        var enabled = Inspect(game, runtime, true);
        Equal(baseline.Before, enabled.Before);
        Equal(0, enabled.Final);
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        WithRestoredNativeOwnerState(saved, (restored, target) =>
        {
            SameNativeReplayWorld(runtime, target);
            Equal(enabled, Inspect(restored.Game, target, true));
        });
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.phase", new CommandValue.Integer(1)));
        Equal(baseline, Inspect(game, runtime, false));
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
    }, allModifiers: true, moodGovernment: government);

    private static void ScenarioRuleMoodBoundaries()
    {
        WithScenarioRuleIntegration((game, runtime, client, city) =>
        {
            using var recording = BeginFixtureNativeReplay(game);
            void Inspect(SinglePlayerGame owner, SessionRuntime state)
            {
                Equal(CommandStatus.Completed, DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.PrepareCity,
                    new([new("city", new CommandValue.City(city))]))).Status);
                var work = state.World.Calculation;
                // (INT_MAX + 1) * 2 wraps to zero. Only the base colosseum remains.
                Equal(3, work.BuildingContent);
                Equal(true, work.HistoryUnhappy[1] > 3);
                Equal(work.HistoryUnhappy[1] - 3, (int)work.HistoryUnhappy[2]);
            }
            RunScenarioRuleCommand(game, client, ScenarioTechnologyRequest(game.Player.Identity.Observer.Value, AdvanceIds.Radio));
            Inspect(game, runtime);
            WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                Inspect(restored.Game, target));
            WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
        }, allModifiers: true, moodGovernment: Government.Monarchy, customizeModifiers: document =>
        {
            SetModifier(document, RuleModifierSite.TempleMysticismContent, int.MaxValue, when: RadioGate());
            SetModifier(document, RuleModifierSite.TempleBurialContent, 1, when: RadioGate());
            SetModifier(document, RuleModifierSite.TempleOracleFactor, 2, 1, RadioGate());
        });

        WithScenarioRuleIntegration((game, runtime, client, city) =>
        {
            int actor = game.Player.Identity.Observer.Value;
            RunScenarioRuleCommand(game, client, ScenarioTechnologyRequest(actor, AdvanceIds.Radio));
            var world = runtime.World;
            // Inject an invalid wonder reference only after admission and the successful grant.
            world.Globals.WonderCity[WonderIds.Oracle] = short.MaxValue;
            var mood = new CityHappiness(world, runtime.Process.Rules.Definitions, new(world, new(100000, 128)));
            Throws<ArgumentOutOfRangeException>(() => mood.Calculate(city.Slot, actor));
            Equal(world.Calculation.HistoryUnhappy[1] - 3, world.Mood.Unhappy);
            Equal(true, world.Civilizations[actor].Advances.Contains(AdvanceIds.Radio));
        }, allModifiers: true, moodGovernment: Government.Monarchy, customizeModifiers: document =>
            SetModifier(document, RuleModifierSite.ColosseumTechnologyContent, 4, when: new JsonObject
            { ["all"] = new JsonArray(RadioGate(), new JsonObject { ["hasActiveWonder"] = "wonder.oracle" }) }));
    }
}
