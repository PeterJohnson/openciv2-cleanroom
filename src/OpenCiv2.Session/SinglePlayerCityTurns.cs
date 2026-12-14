using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public sealed record SinglePlayerCityTurnEffects(ICityFoodEffects Food, ICityUnitProductionEffects Units,
    ICityProductionEffects Production, ISpaceshipConstructionEffects Spaceship, ICityRetirementEffects Retirement,
    ICityMoodEffects Mood, ICityPollutionEffects Pollution, Action<ImprovementLostNotice> InHock,
    IResearchChoiceEffects ResearchChoices, IResearchCompletionEffects ResearchCompletion,
    Action<CitySlot> WorkerOverflow, Action<CityTarget, bool> CityCompleted);

/// <summary>F04 §6 city processing over the actual local gameplay graph. The host supplies
/// presentation and routes retained decisions; food, production, support, research, pollution
/// and government policy are always the owning gameplay services.</summary>
public sealed class SinglePlayerCityTurns
{
    private readonly GameState world;
    private readonly ProcessContext process;
    private readonly SinglePlayerGameplay gameplay;
    private readonly SinglePlayerCityTurnEffects effects;
    private readonly CityFood food;
    private readonly CityProduction production;
    private readonly CityRetirement retirement;
    private readonly CityMoodTurn mood;
    private readonly ResearchFlow research;
    private readonly CityHumanMaintenance maintenance;
    private readonly CityAnalysis analysis;
    private readonly CityTerrainGoals terrain;
    public SpaceshipConstruction Spaceship { get; }
    internal SpaceshipValues SpaceValues { get; }

    public SinglePlayerCityTurns(GameState world, ProcessContext process, GameplayRandom random,
        SinglePlayerGameplay gameplay, GameplayValues values, string foodName, SinglePlayerCityTurnEffects effects)
    {
        this.world = world;
        this.process = process;
        this.gameplay = gameplay;
        this.effects = effects;
        var rules = process.Rules.Definitions;
        var lifecycle = gameplay.Lifecycle;
        var continuations = new Continuations(gameplay);
        food = new(world, rules, lifecycle.Cities, lifecycle.Loss, continuations, effects.Food);
        var units = new CityUnitProduction(world, rules, lifecycle.Units, gameplay.Deletion, lifecycle.Cities,
            random, continuations, effects.Units, new(world, process.Rules, random, foodName));
        research = gameplay.Research.Flow(gameplay.Production, effects.ResearchChoices, effects.ResearchCompletion);
        SpaceValues = values.Spaceship;
        Spaceship = new(world, process.Rules, values.Spaceship, values.Calendar, city => gameplay.Production.Set(city, 99), effects.Spaceship);
        production = new(world, process.Rules, units, gameplay.Production, research, gameplay.Wonders,
            new(world, rules, values.Spaceship, values.Calendar),
            Spaceship,
            values.Spaceship, gameplay.Economy, effects.Production);
        retirement = new(world, rules, gameplay.Deletion, lifecycle.Loss, effects.Retirement);
        mood = new(world, rules, gameplay.Governments, city => gameplay.Production.Set(city, 99), effects.Mood);
        maintenance = new(world, new(world, random, gameplay.Combat.Nuclear, effects.Pollution), new(world, rules, effects.InHock));
        analysis = new(world, process.Rules);
        terrain = new(world, rules);
    }

    public IContinuation Begin(int owner, Func<int, ParticipantId> recipient,
        Func<EmissaryIntelligence, InteractionSpec> intelligence, string call) => new Pass(this, owner, recipient, intelligence, call);

    private sealed class Continuations(SinglePlayerGameplay gameplay) : ICityFoodContinuations, ICityUnitProductionContinuations
    {
        public void ReconsiderProduction(CitySlot city) => gameplay.Production.Set(city, 99);
        // These synchronous entry points are never used by the retained production/food operations.
        public void CheckCivilization(int owner, int killer) => throw Retained();
        int ICityUnitProductionContinuations.CheckCivilization(int owner, int killer) => throw Retained();
        public void ChooseTradeCargo(CitySlot city, int owner, UnitSlot unit) => throw Retained();
        public bool AbandonCity(CitySlot city, UnitType type) => throw Retained();
        private static InvalidOperationException Retained() => new("City turns require retained lifecycle and production decisions");
    }

    private sealed class Pass(SinglePlayerCityTurns services, int owner, Func<int, ParticipantId> recipient,
        Func<EmissaryIntelligence, InteractionSpec> intelligence, string call) : IContinuation
    {
        private CityPass.Operation? pass;
        private IContinuation? child;
        private OperationStep? completed;
        private CitySlot city;
        private int capturedOwner, incomingFood, surplus, stage;
        private bool zoom, faulted, disposed;
        private string failure = "";
        private GameState World => services.world;

        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted)
            { throw new InvalidOperationException("A failed city pass cannot resume"); }
            if (completed is not null)
            { return completed; }
            try
            {
                if (!ReferenceEquals(context.World, World) || !ReferenceEquals(context.Process, services.process))
                { throw new InvalidOperationException("City turns belong to their original world and rules"); }
                ArgumentException.ThrowIfNullOrEmpty(call);
                pass ??= new CityPass(World, services.gameplay.Research.GovernmentPolicy).Begin(owner);
                while (true)
                {
                    if (child is not null)
                    {
                        var result = child.Resume(context, input);
                        if (!result.Status.Terminal())
                        { return result; }
                        if (result.Status == CommandStatus.Failed)
                        { Remember(result.Code); }
                        bool removed = child is CityFoodOperation { Removed: true };
                        if (child is CityProductionOperation produced)
                        {
                            zoom = produced.ZoomRequested;
                            PublishProduction(context, produced.Result!);
                        }
                        child.Dispose();
                        child = null;
                        input = new();
                        if (removed)
                        {
                            // F04's removed-city return bypasses calculation and trailing workspace cleanup.
                            pass.CompleteCity(null);
                            stage = 0;
                            return Yield(context);
                        }
                    }
                    var lifecycle = services.gameplay.Lifecycle;
                    switch (stage++)
                    {
                        case 0:
                            if (pass.NextCity() is not { } next)
                            {
                                pass.Finish();
                                context.Publish();
                                return completed = new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, Code: failure);
                            }
                            city = next;
                            zoom = false;
                            ref var record = ref World.Entities.Cities.At(city);
                            capturedOwner = record.Owner.Value;
                            if ((record.TurnsCaptured - 1 & 63) == (World.Globals.Turn & 63))
                            { record.Founder = record.Owner; }
                            record.Flags.ImprovementSold = record.Flags.SettlerNearby = record.Flags.Investigated = false;
                            incomingFood = record.FoodBox;
                            child = new CityFoodOperation(services.food.Begin(city, lifecycle.Elimination, lifecycle.Incidents, Key("food")),
                                recipient, intelligence);
                            break;
                        case 1:
                            services.gameplay.Economy.Calculate(city);
                            if (World.Calculation.WorkersOverflow)
                            { Present(() => services.effects.WorkerOverflow(city)); }
                            surplus = services.food.Accumulate(city, incomingFood);
                            child = new CityProductionOperation(services.production.Begin(city, Key("production"), lifecycle.Elimination,
                                lifecycle.Incidents), recipient, intelligence);
                            break;
                        case 2:
                            child = new CityRetirementOperation(services.retirement.Begin(city, lifecycle.Elimination, lifecycle.Incidents,
                                Key("retirement")), recipient, intelligence);
                            break;
                        case 3:
                            World.Calculation.Reallocating = World.Calculation.Processing = true;
                            World.Calculation.JobFound = false;
                            World.Calculation.JobPriority = 0;
                            services.gameplay.Economy.Calculate(city);
                            World.Calculation.Reallocating = false;
                            services.analysis.AddGovernmentScores(city, capturedOwner);
                            services.mood.Run(city, surplus);
                            child = new ResearchFlowOperation(services.research.AddPoints(capturedOwner, World.Entities.Cities.At(city).Science,
                                Key("research")), recipient, intelligence);
                            break;
                        case 4:
                            if (services.maintenance.Run(city, capturedOwner, Key("maintenance")).Count != 0)
                            { Remember("city_maintenance_presentation_failed"); }
                            services.terrain.Publish(city);
                            services.analysis.PublishBestShields(capturedOwner);
                            World.Mood.City = null;
                            World.Calculation.Processing = false;
                            pass.CompleteCity(unchecked(World.Mood.Happy - World.Mood.Unhappy));
                            Present(() => services.effects.CityCompleted(new(city, World.Entities.Cities.At(city).Token), zoom));
                            stage = 0;
                            return Yield(context);
                    }
                    input = new();
                }
            }
            catch { faulted = true; Release(); context.Publish(); throw; }
        }

        private string Key(string operation) => FormattableString.Invariant($"{call}/city/{city.Value}/{operation}");
        private static OperationStep Yield(OperationContext context)
        { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
        private void Remember(string code) { if (failure.Length == 0) { failure = code; } }
        private void Present(Action action)
        { try { action(); } catch (Exception error) when (error is not OutOfMemoryException) { Remember("city_turn_presentation_failed"); } }
        private void PublishProduction(OperationContext context, CityProductionResult result)
        {
            // Hotseat upkeep belongs to the round, not an individual command.
            // Its production event is routed separately to the owning seat.
            var actor = context.PlayerActor?.Civilization;
            ref readonly var current = ref World.Entities.Cities.At(city);
            CityTarget target = new(city, current.Token);
            if (result.Unit is { Outcome: UnitProductionOutcome.Completed, Unit: { } unit })
            {
                if (actor == current.Owner
                    && actor == World.Entities.Units.At(unit.Slot).Owner)
                { context.Effect("unit.produced", new([new("unit", new CommandValue.Unit(unit)), new("city", new CommandValue.City(target))])); }
                else
                { context.Publish(); }
                context.CityProductionCompleted?.Invoke(target, World.Entities.Units.At(unit.Slot).Type.Value);
            }
            else if (result.Unit?.Outcome == UnitProductionOutcome.CreationFailed)
            {
                if (actor == current.Owner)
                { context.Effect("city.production_spent", new([new("city", new CommandValue.City(target))])); }
                else
                { context.Publish(); }
            }
            else if (result is { Outcome: CityProductionOutcome.Completed, Improvement: { } improvement })
            { context.CityProductionCompleted?.Invoke(target, -improvement); }
        }
        private void Release() { child?.Dispose(); child = null; }
        public void Dispose() { disposed = true; Release(); }
    }
}
