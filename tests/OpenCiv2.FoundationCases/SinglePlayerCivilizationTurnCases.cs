using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class UpkeepView : IRelationReviewEffects
    {
        public List<BorderNotice> Notices { get; } = [];
        public void Notice(BorderNotice notice) => Notices.Add(notice);
        public void RedrawTile(MapPoint point) { }
        public void RedrawMaps(int observer) { }
    }
    private sealed class UpkeepFixture
    {
        public CityPassFixture Cities { get; }
        public GameState World => Cities.World;
        public List<string> Events { get; } = [];
        public SinglePlayerCivilizationTurns Turns { get; }
        public OperationContext Context { get; }
        public int Saves, Windows, RecoveredGold;
        public bool FailRecovery, FailSave;
        public OwnedList<short>? BeforeParts;
        public UpkeepFixture(bool human = true, int[]? maintenance = null, bool politics = true, RevelationFixture? data = null)
        {
            List<Choice> choices = politics ?
                [Choice.Create(new("V04.turn-random", "upkeep/politics"), new SamplingLaw.PrimaryModulo(100), ChoiceCode.Primary(42)),
                 Choice.Create(new("V04.turn-senate", "upkeep/politics"), new SamplingLaw.PrimaryModulo(3), ChoiceCode.Primary(1))] : [];
            Cities = new(human, maintenance, data, choices, "upkeep/cities");
            var game = Cities.Game;
            World.TurnLoopActive = true;
            World.Civilizations[1].CityCount = 77; World.Civilizations[1].TotalCitySize = 99;
            foreach (int city in new[] { 0, 2 })
            { World.Civilizations[1].ContinentPolicy[World.Map.TileAt(World.Entities.Cities.Storage[city].Position).Region] = 5; }
            Turns = new(World, Cities.Data.Process, game.F.Life.Random, game.Services, Cities.Turns, GameplayContent.Builtin.Values,
                new(new UpkeepView(), (_, _) => Events.Add("war-ended"), () => Events.Add("refresh"), _ =>
                {
                    Equal(true, World.Production.CivilizationTurnInProgress);
                    RecoveredGold = World.Civilizations[1].Gold; Events.Add("recovery");
                    if (FailRecovery) throw new IOException("Recovery view unavailable");
                }, (_, parts) =>
                {
                    Equal(true, World.Production.CivilizationTurnInProgress);
                    ++Windows; BeforeParts = parts; Events.Add("ship"); return null;
                }, (_, owner) =>
                {
                    Equal(1, owner); Equal(false, World.Production.CivilizationTurnInProgress);
                    ++Saves; Events.Add("autosave");
                    if (FailSave) throw new IOException("Save unavailable");
                }), new BufferedPreferenceWriter(), new());
            Context = Cities.Context with { Effect = (name, _) => Events.Add(name) };
        }
        public IContinuation Begin() => Turns.Begin(1, c => new((ulong)c), _ => throw new InvalidOperationException("Unexpected report"), "upkeep");
        public OperationStep NextDecision(IContinuation operation)
        {
            for (int step = 0; step < 30; ++step)
            {
                var result = operation.Resume(Context, new());
                if (result.Status != CommandStatus.Pending) { return result; }
                Equal(true, result.ReadyToContinue);
            }
            throw new InvalidOperationException("Upkeep did not reach a decision or completion");
        }
    }

    private static void SinglePlayerCivilizationUpkeepOrder()
    {
        foreach (bool human in new[] { false, true })
        {
            var f = new UpkeepFixture(human); var w = f.World;
            f.Cities.Data.AddUnit(0, 1, 4, w.Entities.Cities.Storage[2].Position);
            f.Cities.Data.Unit(0).Damage = 8; f.Cities.Data.Unit(0).Orders = UnitOrder.Sleeping;
            f.Cities.Data.Unit(0).Visibility = CivilizationSet.Only(w.Multiplayer.LocalHuman);
            BuildingQueries.SetBuilding(w, new(2), BuildingIds.Barracks, true);
            w.Civilizations[1].Gold = -20000;
            if (human)
            {
                // F04 admission belongs to the round scheduler, not another upkeep eligibility gate.
                w.Globals.CivsAlive = CivilizationSet.Only(2); w.TurnLoopActive = false;
            }
            using var operation = f.Begin();
            Equal(CommandStatus.Pending, operation.Resume(f.Context, new()).Status);
            Equal(30000, f.RecoveredGold); Equal((byte)0, f.Cities.Data.Unit(0).Damage);
            Equal((short)77, w.Civilizations[1].CityCount); Equal((short)99, w.Civilizations[1].TotalCitySize);
            Equal((byte)0, w.Civilizations[1].DiploRandom); Equal(true, w.Production.CivilizationTurnInProgress);
            Equal(CommandStatus.Completed, f.NextDecision(operation).Status);
            Equal((short)2, w.Civilizations[1].CityCount); Equal((short)4, w.Civilizations[1].TotalCitySize);
            Equal((short)1, w.Civilizations[1].MilitaryCount); Equal((byte)42, w.Civilizations[1].DiploRandom);
            Equal(false, w.Production.CivilizationTurnInProgress); Equal(1, f.Saves); Equal(0, f.Windows);
            Equal(true, f.Events.IndexOf("recovery") < f.Events.IndexOf("city.food.completed"));
            Equal(true, f.Events.LastIndexOf("research.flow.completed") < f.Events.IndexOf("diplomacy.turn.completed"));
            Equal(true, f.Events.IndexOf("diplomacy.turn.completed") < f.Events.IndexOf("civilization.assessment.completed"));
            Equal(true, f.Events.IndexOf("civilization.assessment.completed") < f.Events.IndexOf("autosave"));
            Equal(CommandStatus.Completed, operation.Resume(f.Context, new()).Status); Equal(1, f.Saves);
            f.Cities.Game.F.Consumed();
        }
    }

    private static void SinglePlayerCivilizationUpkeepFailureAndDisposal()
    {
        foreach (bool recoveryFailure in new[] { false, true })
        {
            var f = new UpkeepFixture(); f.FailRecovery = recoveryFailure;
            f.Cities.View.FailCompletion = !recoveryFailure;
            f.Cities.Data.AddUnit(0, 1, 4, f.World.Entities.Cities.Storage[2].Position); f.Cities.Data.Unit(0).Damage = 3;
            using var operation = f.Begin(); var result = f.NextDecision(operation);
            Equal(CommandStatus.Failed, result.Status);
            Equal(recoveryFailure ? "civilization_recovery_presentation_failed" : "city_turn_presentation_failed", result.Code);
            Equal((short)2, f.World.Civilizations[1].CityCount); Equal(1, f.Saves);
            Equal(false, f.World.Production.CivilizationTurnInProgress); f.Cities.Game.F.Consumed();
        }
        var stopped = new UpkeepFixture(maintenance: [2], politics: false);
        using var pending = stopped.Begin(); Equal(CommandStatus.Pending, pending.Resume(stopped.Context, new()).Status);
        Equal(true, stopped.World.Production.CivilizationTurnInProgress); pending.Dispose();
        Equal(false, stopped.World.Production.CivilizationTurnInProgress); Equal(0, stopped.Saves);
        Equal((short)77, stopped.World.Civilizations[1].CityCount);
        Throws<ObjectDisposedException>(() => pending.Resume(stopped.Context, new())); stopped.Cities.Game.F.Consumed();
        var failedSave = new UpkeepFixture { FailSave = true };
        using var failed = failedSave.Begin(); Throws<IOException>(() => failedSave.NextDecision(failed));
        Equal((short)2, failedSave.World.Civilizations[1].CityCount); Equal(1, failedSave.Saves);
        Equal(false, failedSave.World.Production.CivilizationTurnInProgress);
        Throws<InvalidOperationException>(() => failed.Resume(failedSave.Context, new())); Equal(1, failedSave.Saves);
        failedSave.Cities.Game.F.Consumed();
    }

    private static void SinglePlayerCivilizationUpkeepSpaceship()
    {
        var f = new UpkeepFixture(); var w = f.World;
        w.Entities.Cities.Storage[2].Production = -BuildingIds.Structural;
        w.Entities.Cities.Storage[2].ShieldBox = 30;
        f.Cities.Data.Rules.Improvements[BuildingIds.Structural] = new() { Identity = new("structure", "Hull segment"), CostRows = 2 };
        using var operation = f.Begin(); var result = f.NextDecision(operation);
        Equal(CommandStatus.AwaitingInteraction, result.Status);
        Equal(true, result.Interaction!.Prompt.Contains("Spaceship", StringComparison.OrdinalIgnoreCase));
        Equal((short)1, w.Civilizations[1].SpaceshipParts[0]); Equal((short)0, f.BeforeParts![0]);
        Equal((short)2, w.Civilizations[1].CityCount); Equal((byte)42, w.Civilizations[1].DiploRandom);
        Equal(1, f.Windows); Equal(0, f.Saves); Equal(true, w.Production.CivilizationTurnInProgress);
        Equal(result.Interaction, operation.Resume(f.Context, new()).Interaction); Equal(1, f.Windows);
        Equal(CommandStatus.Completed, operation.Resume(f.Context, new(OperationInputKind.Cancel)).Status);
        Equal(1, f.Saves); Equal(false, w.Production.CivilizationTurnInProgress); f.Cities.Game.F.Consumed();
    }

    private static void SinglePlayerCivilizationUpkeepPrivateFinance()
    {
        using var runtime = new SessionRuntime(new(), new(812));
        var f = new UpkeepFixture(data: new(runtime.Process, runtime.World));
        f.World.Entities.Cities.Storage[2].Size = 5;
        runtime.RegisterCommand(new(new(1, "test.upkeep", "Civilization upkeep", AccessClass.Player, new([]), new([])),
            (_, _, _) => new(), _ => f.Begin()));
        runtime.BeginClientSession(new()); var owner = SessionClient(runtime); var initiator = SessionClient(runtime, 3);
        var command = initiator.Submit(new("test.upkeep", new([]))).Correlation.Command;
        for (int step = 0; step < 6; ++step)
        {
            Equal(true, runtime.AdvanceOne());
            if (RequiredResult(initiator, command).Status != CommandStatus.Pending) { break; }
        }
        Equal(CommandStatus.AwaitingInteraction, RequiredResult(initiator, command).Status);
        var notice = RequiredInteraction(owner, command);
        Equal(null, RequiredResult(initiator, command).Interaction);
        Equal((short)7, f.World.Civilizations[1].TotalCitySize); Equal((byte)42, f.World.Civilizations[1].DiploRandom);
        Equal((short)1, f.World.Civilizations[1].PopulationMilestone); Equal(0, f.Saves);
        Equal(true, f.World.Production.CivilizationTurnInProgress);
        int gold = f.World.Civilizations[1].Gold;
        Equal(false, runtime.AdvanceOne()); Equal(notice, RequiredInteraction(owner, command));
        Equal(gold, f.World.Civilizations[1].Gold);
        Equal(false, initiator.Reply(notice, 0).Accepted); Equal(false, owner.Cancel(command).Accepted);
        Equal(true, owner.Reply(notice, 0).Accepted); Equal(true, runtime.AdvanceOne());
        Equal(CommandStatus.Completed, RequiredResult(initiator, command).Status);
        Equal(1, f.Saves); Equal(false, f.World.Production.CivilizationTurnInProgress);
        Equal(false, runtime.AdvanceOne()); f.Cities.Game.F.Consumed();
    }
}
