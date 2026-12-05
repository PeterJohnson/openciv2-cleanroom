using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // M5-R02/A02/C06/F04: real AI upkeep completes a Granary, then selects its next
    // building under a declared scenario requirement. No direct policy invocation.
    private static void ScenarioRuleAiBuildingTurn()
    {
        foreach (bool open in new[] { false, true })
        {
            using var fixture = new LoadedOwnerFixture();
            ConfigureScenarioRuleCapture(fixture);
            var saved = ClassicFiles.DecodeStoredSave(fixture.Bytes);
            int rival = saved.Cities[1].Owner.Value;
            fixture.Bytes = ClassicFiles.EncodeStoredSave(saved with
            {
                Cities = new(saved.Cities.Select(city => city.Owner.Value == rival
                    ? city with { Production = -BuildingIds.Granary, ShieldBox = 100 } : city)),
                Civilizations = new(saved.Civilizations.Select((civ, index) =>
                    index == rival ? civ with { Government = (byte)Government.Monarchy } : civ))
            });
            var input = fixture.Source.Entry.Input;
            fixture.Source.Entry.Input = input with
            {
                Definitions = input.Definitions with
                {
                    Units = new(input.Definitions.Units.Select(rule => rule with { Prerequisite = AdvanceReference.Never })),
                    Improvements = new(input.Definitions.Improvements.Select((rule, index) => rule with
                    {
                        Prerequisite = index is BuildingIds.Granary or BuildingIds.Bank ? AdvanceReference.None : AdvanceReference.Never,
                        CostRows = 1
                    }))
                }
            };
            using var game = StartNativeOwner(fixture, NativeOwnerSelection(fixture, [], selectedBundle: ScenarioVariableBundle(),
                configure: pack => pack.Manifest["files"]!["council"]!["en"] = pack.Source("council.en.json", new CouncilInput().Document.ToJsonString())));
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var runtime = fixture.Candidate!;
            Equal(true, runtime.Process.Rules.Definitions.Units.All(rule => rule.Prerequisite == AdvanceReference.Never));
            var city = new CityTarget(new(1), runtime.World.Entities.Cities.Storage[1].Token);
            Equal(false, runtime.World.Globals.HumanPlayers.Contains(rival));
            Equal(false, BuildingQueries.HasBuilding(runtime.World, city.Slot, BuildingIds.Granary));
            Equal(null, game.Player.ObserveProductionChoices(city));
            using var recording = BeginFixtureNativeReplay(game);
            var client = game.BindScenario(ReplayScript, 1,
                ScenarioAccess(ScenarioReadScope.Variables, [SessionRuntime.ScenarioSetBoolean]));
            RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
            if (!open) RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(false)));
            var checkpoint = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
            RunRound(game, runtime);
            Check(runtime);
            Equal(null, game.Player.ObserveProductionChoices(city));
            WithRestoredNativeOwnerState(checkpoint, (restored, target) =>
            {
                RunRound(restored.Game, target);
                Check(target);
                Equal(null, restored.Game.Player.ObserveProductionChoices(city));
                SameNativeReplayWorld(runtime, target);
            });
            WithReplayedNativeScenario(recording.Capture(), (replayed, target) =>
            {
                Check(target);
                Equal(null, replayed.Player.ObserveProductionChoices(city));
                SameNativeReplayWorld(runtime, target);
            });

            void Check(SessionRuntime state)
            {
                Equal(true, BuildingQueries.HasBuilding(state.World, city.Slot, BuildingIds.Granary));
                Equal(open ? -BuildingIds.Bank : -BuildingIds.Granary, (int)state.World.Entities.Cities.At(city.Slot).Production);
                Equal(rival, (int)state.World.Entities.Cities.At(city.Slot).Owner.Value);
                Equal(city.Token, state.World.Entities.Cities.At(city.Slot).Token);
                Equal(open, state.World.ScenarioVariables.Read(0).Boolean);
            }
        }

        static void RunRound(SinglePlayerGame owner, SessionRuntime state)
        {
            int turn = state.World.Globals.Turn;
            int aiPasses = 0;
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
            for (int i = 0; i < 30 && (state.World.Globals.Turn == turn || !owner.Player.ObserveSinglePlayer()!.CanAct); ++i)
            {
                var step = DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.Advance, new([])), stopAtInteraction: true);
                for (int question = 0; question < 30 && step.Interaction is { } prompt; ++question)
                    step = ReplyOwnedOutcome(owner, step, prompt.Spec.Options?.FirstOrDefault(option => option.Label == "Close council")?.Value
                        ?? prompt.Spec.DefaultChoice ?? prompt.Spec.Choices[0]);
                if (step.Status != CommandStatus.Completed)
                    throw new InvalidOperationException($"AI round failed: {step.Code}; {string.Join(',', step.Committed.Select(effect => effect.Name))}");
                aiPasses += step.Committed.Count(effect => effect.Name == "ai.unit-passes.completed");
            }
            Equal(turn + 1, (int)state.World.Globals.Turn);
            Equal(1, aiPasses);
            Equal(true, owner.Player.ObserveSinglePlayer()!.CanAct);
        }
    }
}
