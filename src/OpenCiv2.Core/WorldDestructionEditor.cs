using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

/// <summary>S03 §3 accepted destruction commands. The caller owns trusted editor admission
/// and draft validation; actual U01/C01/V01 children own deletion, restart and private choices.</summary>
public sealed class WorldDestructionEditor(GameState world, StackOperations stacks, UnitLoss loss,
    CityRemoval cities, CivilizationElimination elimination, EspionageIncidents incidents)
{
    private GameState World => world;
    public Operation BeginUnits(MapPoint cursor, string call, int candidateBudget = 64) =>
        new(this, null, cursor, call, candidateBudget);
    public Operation BeginCivilization(CivilizationSlot civilization, string call, int candidateBudget = 64) =>
        new(this, civilization, default, call, candidateBudget);

    public sealed class Operation : IDisposable
    {
        private readonly WorldDestructionEditor parent;
        private readonly IEnumerator<LifecycleDecision?> steps;
        private readonly List<Exception> failures = [];
        private ResearchReply? reply;
        private bool disposed, faulted, advancing;
        public ObjectEditResult? Result { get; private set; }
        public LifecycleDecision? Pending { get; private set; }
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();

        internal Operation(WorldDestructionEditor parent, CivilizationSlot? civilization, MapPoint cursor,
            string call, int candidateBudget)
        {
            ArgumentException.ThrowIfNullOrEmpty(call);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(candidateBudget);
            this.parent = parent;
            steps = parent.Execute(this, civilization, cursor, call, candidateBudget).GetEnumerator();
        }
        internal ResearchReply? TakeReply() { var value = reply; reply = null; return value; }
        internal void Report(IEnumerable<Exception> errors) => failures.AddRange(errors);
        internal void Finish(ObjectEditResult result) => Result = result;

        public LifecycleDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing destruction edit cannot resume"); }
            if (Result is not null)
            { return null; }
            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                { return Pending; }
                reply = Pending is null ? null : answer;
                Pending = null;
                if (steps.MoveNext())
                { return Pending = steps.Current; }
                steps.Dispose();
                return null;
            }
            catch { faulted = true; steps.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; steps.Dispose(); }
    }

    private static IEnumerable<LifecycleDecision?> Child(Operation parent, CivilizationElimination.Operation child)
    {
        using (child)
        {
            while (child.Result is null)
            {
                var decision = child.ResumeDecision(parent.TakeReply());
                if (child.Result is null)
                { yield return decision; }
            }
            parent.Report(child.PresentationFailures);
        }
    }

    private IEnumerable<LifecycleDecision?> Execute(Operation operation, CivilizationSlot? civilization,
        MapPoint cursor, string call, int candidateBudget)
    {
        if (civilization is not { } owner)
        {
            // U01's Absent path remains an accepted no-op. Do not substitute active-unit,
            // owner, cargo, city or domain selection for the cursor's actual first stack.
            foreach (var decision in Child(operation,
                elimination.BeginEraseStack(loss, stacks.FirstAt(cursor), call + "/stack", incidents, candidateBudget)))
            { yield return decision; }
        }
        else
        {
            if (owner.Value is 0 or >= EntityLimits.Civilizations || !world.Globals.CivsAlive.Contains(owner.Value))
            { operation.Finish(ObjectEditResult.Unavailable); yield break; }
            world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(owner.Value, false);
            int bound = world.Entities.Cities.End;
            for (int city = bound - 1; city >= 0; --city)
            {
                if (!world.Entities.Cities.Storage[city].Token.Occupied || world.Entities.Cities.Storage[city].Owner != owner)
                { continue; }
                foreach (var decision in Child(operation,
                    elimination.BeginRemoveCity(cities, city, call + "/city/" + city, incidents, candidateBudget)))
                { yield return decision; }
            }
            // The final child decides whether destruction/recreation is necessary. S03
            // adds no independent unit purge, retirement flag, password or turn reset.
            foreach (var decision in Child(operation,
                elimination.Begin(owner.Value, world.Multiplayer.LocalHuman, call + "/civilization", incidents, candidateBudget)))
            { yield return decision; }
        }
        operation.Finish(ObjectEditResult.Applied);
    }
}
