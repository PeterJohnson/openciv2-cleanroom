using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>Informational and storage ports for one F04 upkeep. A null ship window selects
/// the actual status interaction. Autosave is supplied only when enabled by the host.</summary>
public sealed record SinglePlayerCivilizationTurnEffects(IRelationReviewEffects Relations,
    Action<int, int> WarEnded, Action RefreshStatus, Action<MapPoint> RecoveryRedraw,
    Func<int, OwnedList<short>, ISpaceshipWindowOperation?> ShipWindow,
    Action<OperationContext, int>? Autosave = null)
{
    public Func<int, bool>? TakeLaunch { get; init; }
}

/// <summary>F04 §6 complete local civilization upkeep over actual shared gameplay services.
/// The round scheduler admits the owner; upkeep does not add a human/alive eligibility test
/// or skip later phases when a child eliminates the owner or clears session-active state.</summary>
public sealed class SinglePlayerCivilizationTurns
{
    private readonly GameState world;
    private readonly ProcessContext process;
    private readonly SinglePlayerGameplay gameplay;
    private readonly SinglePlayerCityTurns cities;
    private readonly GameplayValues values;
    private readonly SinglePlayerCivilizationTurnEffects effects;
    private readonly IPreferenceWriter preferences;
    private readonly RateDecisionPreferences choices;
    private readonly CivilizationRecovery recovery;
    private readonly DiplomacyTurn diplomacy;
    internal DiplomacyTurn.Operation Political(int ai, int human, bool seekAlly, string call) =>
        diplomacy.BeginPolitical(ai, human, seekAlly, call);
    private readonly CivilizationAssessment assessment;

    public SinglePlayerCivilizationTurns(GameState world, ProcessContext process, GameplayRandom random,
        SinglePlayerGameplay gameplay, SinglePlayerCityTurns cities, GameplayValues values,
        SinglePlayerCivilizationTurnEffects effects, IPreferenceWriter preferences, RateDecisionPreferences choices)
    {
        this.world = world;
        this.process = process;
        this.gameplay = gameplay;
        this.cities = cities;
        this.values = values;
        this.effects = effects;
        this.preferences = preferences;
        this.choices = choices;
        var rules = process.Rules;
        var research = gameplay.Research;
        var life = gameplay.Lifecycle;
        recovery = new(world, rules.Definitions, effects.RecoveryRedraw);
        var warAllies = new WarAllyRequests(world, rules, research.Emissaries, research.Grants,
            gameplay.Diplomacy.War, effects.RefreshStatus);
        var review = new RelationReview(world, rules, random, new(world, rules.Definitions, gameplay.Stacks),
            research.Stance, research.Emissaries, gameplay.Stacks, gameplay.Governments, gameplay.Diplomacy.War, effects.Relations);
        diplomacy = new(world, rules.Definitions, random, gameplay.Diplomacy.Exchange, warAllies, review,
            gameplay.Diplomacy.Contact, new DiplomacyPresentation(effects.WarEnded));
        assessment = new(world, rules, gameplay.Stacks, gameplay.Production, research.GovernmentPolicy,
            life.Loss, life.Elimination, random);
    }

    public IContinuation Begin(int owner, Func<int, ParticipantId> recipient,
        Func<EmissaryIntelligence, InteractionSpec> intelligence, string call) => new Upkeep(this, owner, recipient, intelligence, call);

    private sealed class DiplomacyPresentation(Action<int, int> warEnded) : IDiplomacyTurnEffects
    {
        public void WarEnded(int from, int to) => warEnded(from, to);
        // The complete retained graph above owns these gameplay branches.
        public void ExchangeAdvances(int from, int to) => throw Retained();
        public void Meet(int from, int to) => throw Retained();
        public void ReviewRelation(int from, int human) => throw Retained();
        public void SeekWarAlly(int from, int human) => throw Retained();
        private static InvalidOperationException Retained() => new("Civilization upkeep requires retained diplomacy children");
    }

    private sealed class Upkeep(SinglePlayerCivilizationTurns services, int owner, Func<int, ParticipantId> recipient,
        Func<EmissaryIntelligence, InteractionSpec> intelligence, string call) : IContinuation
    {
        private IContinuation? child;
        private SpaceshipUpkeep? ship;
        private OperationStep? completed;
        private int stage, startGold;
        private bool entered, faulted, disposed;
        private string failure = "";
        private GameState World => services.world;

        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted)
            { throw new InvalidOperationException("A failed civilization upkeep cannot resume"); }
            if (completed is not null)
            { return completed; }
            try
            {
                if (!ReferenceEquals(context.World, World) || !ReferenceEquals(context.Process, services.process))
                { throw new InvalidOperationException("Civilization upkeep belongs to its original world and rules"); }
                if (!World.CanRunUpkeep(owner))
                { throw new InvalidOperationException("Civilization upkeep requires civilization authority"); }
                ArgumentOutOfRangeException.ThrowIfNegative(owner);
                ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(owner, EntityLimits.Civilizations);
                ArgumentException.ThrowIfNullOrEmpty(call);
                while (true)
                {
                    if (child is not null)
                    {
                        var result = child.Resume(context, input);
                        if (!result.Status.Terminal())
                        { return result; }
                        if (result.Status == CommandStatus.Failed && failure.Length == 0)
                        { failure = result.Code; }
                        child.Dispose();
                        child = null;
                        input = new();
                    }
                    switch (stage++)
                    {
                        case 0:
                            entered = true;
                            World.Production.CivilizationTurnInProgress = true;
                            ship = new(World, owner);
                            startGold = CivilizationFinances.NormalizeTreasury(World, owner);
                            if (services.recovery.Run(owner).Count != 0)
                            { failure = "civilization_recovery_presentation_failed"; }
                            child = services.cities.Begin(owner, recipient, intelligence, call + "/cities");
                            break;
                        case 1:
                            // V07 already launched the rival in C06. Drain the request while
                            // this owner still holds upkeep, before another civilization acts.
                            if (services.effects.TakeLaunch?.Invoke(owner) == true)
                            {
                                child = services.effects.ShipWindow(-owner, ship!.BeforeParts);
                            }
                            break;
                        case 2:
                            child = new CivilizationPostCityOperation(owner, startGold, services.diplomacy, services.assessment,
                                services.gameplay.Lifecycle.Incidents, services.preferences, services.choices, recipient, intelligence,
                                call + "/politics", call + "/assessment");
                            break;
                        case 3:
                            if (ship!.NeedsPresentation())
                            {
                                child = new SpaceshipPresentationOperation(owner, ship.BeforeParts, _ => services.cities.Spaceship,
                                    services.effects.ShipWindow, recipient(owner), services.values.Spaceship, services.values.Calendar);
                            }
                            break;
                        default:
                            World.Production.CivilizationTurnInProgress = false;
                            entered = false;
                            context.Publish();
                            services.effects.Autosave?.Invoke(context, owner);
                            return completed = new(failure.Length == 0 ? CommandStatus.Completed : CommandStatus.Failed, Code: failure);
                    }
                    input = new();
                }
            }
            catch { faulted = true; Release(); context.Publish(); throw; }
        }

        private void Release()
        {
            var active = child;
            child = null;
            try
            { active?.Dispose(); }
            finally
            {
                if (entered)
                { World.Production.CivilizationTurnInProgress = false; entered = false; }
            }
        }
        public void Dispose() { disposed = true; Release(); }
    }
}
