using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record GlobalTurnThroneState(short AccelerationSelection, string Call, short Turn, ThroneUpgradeState Upgrade,
    OwnedList<string> PresentationFailures);

public abstract record GlobalTurnDecision
{
    public sealed record Lifecycle(LifecycleDecision Choice) : GlobalTurnDecision;
    public sealed record Throne(ThroneUpgrade Upgrade) : GlobalTurnDecision;
    public sealed record History(HistorianReport Report) : GlobalTurnDecision;
    public sealed record Landing(SpaceshipArrivalNotice Arrival) : GlobalTurnDecision;
}
public abstract record GlobalTurnReply
{
    public sealed record Lifecycle(ResearchReply Value) : GlobalTurnReply
    {
        public Lifecycle(int value) : this(new ResearchReply(value)) { }
    }
    public sealed record Throne(ThroneSelection? Selection) : GlobalTurnReply;
    public sealed record Acknowledge : GlobalTurnReply;
}

/// <summary>F04 §4 local global advancement, composed from actual owner operations.
/// Old-turn children finish before calendar/reset/history/arrival work. Presentation
/// acknowledgements and private decisions retain their child without replaying effects.</summary>
public sealed class GlobalTurn(GameState world, RuleTables rules, GameplayRandom random, CalendarValues calendar,
    BarbarianSpawning spawning, GlobalWarming warming, PowerRanking power, ThroneProgress throne, UnitTurnReset reset)
{
    private GameState World => world;
    public Operation Begin(short accelerationSelection, string call) => new(this, accelerationSelection, call);

    public Operation RestoreThrone(GlobalTurnThroneState saved)
    {
        ValidateThroneState(saved);
        if (world.Globals.Turn != saved.Turn)
        { throw new InvalidDataException("Retained global turn does not match its world"); }
        return new(this, saved, ThroneUpgrade.Restore(world, saved.Upgrade));
    }
    public static void ValidateThroneState(GlobalTurnThroneState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentException.ThrowIfNullOrEmpty(saved.Call);
        ThroneUpgrade.ValidateState(saved.Upgrade);
        if (saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null))
        { throw new ArgumentException("Invalid global-turn presentation failures"); }
    }

    public sealed class Operation : IDisposable
    {
        private readonly GlobalTurn parent;
        private readonly IEnumerator<GlobalTurnDecision?> steps;
        private readonly List<Exception> failures = [];
        private bool disposed, faulted, advancing;
        private readonly short accelerationSelection;
        private readonly string call;
        private ThroneUpgrade? restoredUpgrade;
        private ResearchReply? lifecycleReply;
        public bool Completed { get; private set; }
        public GlobalTurnDecision? Pending { get; private set; }
        public ThroneProgressResult? Progress { get; internal set; }
        public SpaceshipArrivalNotice? Arrival { get; internal set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        internal Operation(GlobalTurn parent, short accelerationSelection, string call)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.parent = parent;
            this.accelerationSelection = accelerationSelection;
            this.call = call;
            steps = parent.Execute(this, accelerationSelection, call).GetEnumerator();
        }
        internal Operation(GlobalTurn parent, GlobalTurnThroneState saved, ThroneUpgrade upgrade)
        {
            this.parent = parent;
            accelerationSelection = saved.AccelerationSelection;
            call = saved.Call;
            restoredUpgrade = upgrade;
            Pending = new GlobalTurnDecision.Throne(upgrade);
            Progress = new(upgrade.Civilization, true, saved.Upgrade.Progress, upgrade);
            failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            steps = parent.ContinueAfterThrone(this, call).GetEnumerator();
        }
        public bool CanCaptureThrone => !disposed && !faulted && !advancing && !Completed
            && Pending is GlobalTurnDecision.Throne { Upgrade.CanCapture: true };
        public GlobalTurnThroneState CaptureThrone()
        {
            if (!CanCaptureThrone)
            { throw new InvalidOperationException("Global turn is not at a pending throne selection"); }
            return new(accelerationSelection, call, parent.World.Globals.Turn, ((GlobalTurnDecision.Throne)Pending!).Upgrade.Capture(), new(failures.Select(error => error.Message)));
        }
        internal ResearchReply? TakeLifecycleReply() { var reply = lifecycleReply; lifecycleReply = null; return reply; }
        internal void AddFailures(IEnumerable<Exception> errors) => failures.AddRange(errors);
        public GlobalTurnDecision? Resume(GlobalTurnReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted)
            {
                throw new InvalidOperationException("Failed global advancement cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            if (advancing)
            { throw new InvalidOperationException("Global turn is already advancing"); }
            try
            {
                advancing = true;
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null)
                {
                    switch (Pending, reply)
                    {
                        case (GlobalTurnDecision.Lifecycle, GlobalTurnReply.Lifecycle answer):
                            lifecycleReply = answer.Value;
                            break;
                        case (GlobalTurnDecision.Throne choice, GlobalTurnReply.Throne answer):
                            if (answer.Selection is { } selection && choice.Upgrade.ActorCurrent)
                            {
                                if (!choice.Upgrade.Select(selection))
                                {
                                    return Pending;
                                }
                            }
                            else
                            {
                                choice.Upgrade.Cancel();
                            }

                            break;
                        case (GlobalTurnDecision.History or GlobalTurnDecision.Landing, GlobalTurnReply.Acknowledge):
                            break;
                        default:
                            return Pending;
                    }
                }
                restoredUpgrade?.Dispose();
                restoredUpgrade = null;
                Pending = null;
                if (steps.MoveNext())
                {
                    return Pending = steps.Current;
                }

                Completed = true;
                steps.Dispose();
                return null;
            }
            catch { faulted = true; steps.Dispose(); restoredUpgrade?.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { disposed = true; steps.Dispose(); restoredUpgrade?.Dispose(); }
    }

    private IEnumerable<GlobalTurnDecision?> Execute(Operation operation, short accelerationSelection, string call)
    {
        if (world.Globals.Turn != 0)
        {
            using (var child = spawning.Begin(call + "/barbarians"))
            {
                try
                {
                    while (!child.Completed)
                    {
                        var pending = child.ResumeDecision(operation.TakeLifecycleReply());
                        if (!child.Completed)
                        {
                            yield return pending is null ? null : new GlobalTurnDecision.Lifecycle(pending);
                        }
                    }
                }
                finally { operation.AddFailures(child.PresentationFailures); }
            }
            operation.AddFailures(warming.Update());
            power.Publish(call + "/power");
            operation.Progress = throne.Check(accelerationSelection);
            using var upgrade = operation.Progress.Upgrade;
            if (upgrade is not null)
            {
                yield return new GlobalTurnDecision.Throne(upgrade);
            }
        }
        foreach (var next in ContinueAfterThrone(operation, call))
        { yield return next; }
    }

    private IEnumerable<GlobalTurnDecision?> ContinueAfterThrone(Operation operation, string call)
    {
        world.Globals.Turn = unchecked((short)(world.Globals.Turn + 1));
        world.Globals.Year = unchecked((short)Calendar.Year(world.Globals.Turn, world.Globals, world.Scenario, calendar));
        if (world.Globals.Turn > 199)
        {
            world.Globals.PeaceTurns = unchecked((short)(world.Globals.PeaceTurns + 1));
        }

        world.Globals.TransientFlags.EndOfTurn = false;
        using (var child = reset.Begin(world.Globals.Multiplayer == GameMode.Tcp ? UnitTurnReset.ExhaustAll : UnitTurnReset.All, call + "/reset"))
        {
            while (!child.Completed)
            {
                var pending = child.ResumeDecision(operation.TakeLifecycleReply());
                if (!child.Completed)
                {
                    yield return pending is null ? null : new GlobalTurnDecision.Lifecycle(pending);
                }
            }
        }
        DiplomaticAttitudes.MaintainReputation(world, rules);
        if (world.Globals.NextHistoryTurn < world.Globals.Turn)
        {
            int draw = random.PrimaryModulo(new ChoiceKey("F04.history", call), 40);
            world.Globals.NextHistoryTurn = unchecked((short)(world.Globals.Turn + draw + 20));
            if (!world.Multiplayer.Saved.AutoplayActive)
            {
                // P07 presentation selection reuses the F04 draw without advancing any random stream.
                world.NetworkDecisions?.Historian();
                yield return new GlobalTurnDecision.History(HistorianReport.Prepare(world, (HistorianTopic)(draw % 5)));
            }
        }
        operation.Arrival = SpaceshipArrival.Begin(world);
        if (operation.Arrival is { } arrival)
        {
            if (arrival.ShowLanding)
            {
                yield return new GlobalTurnDecision.Landing(arrival);
            }

            SpaceshipArrival.Complete(world);
        }
    }
}
