using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

/// <summary>S03 §3 accepted destruction commands. The caller owns trusted editor admission
/// and draft validation; actual U01/C01/V01 children own deletion, restart and private choices.</summary>
public sealed partial class WorldDestructionEditor(GameState world, StackOperations stacks, UnitLoss loss,
    CityRemoval cities, CivilizationElimination elimination, EspionageIncidents incidents)
{
    private GameState World => world;
    private CivilizationElimination.Operation StartStack(MapPoint cursor, string call, int budget) =>
        elimination.BeginEraseStack(loss, stacks.FirstAt(cursor), call, incidents, budget);
    private CivilizationElimination.Operation StartCity(int slot, string call, int budget) =>
        elimination.BeginRemoveCity(cities, slot, call, incidents, budget);
    private CivilizationElimination.Operation StartCheck(int owner, string call, int budget) =>
        elimination.Begin(owner, world.Multiplayer.LocalHuman, call, incidents, budget);
    private CivilizationElimination.Operation RestoreChild(CivilizationEliminationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation) =>
        elimination.Restore(saved, incidents, loss, cities, restoreCreation);
    public Operation BeginUnits(MapPoint cursor, string call, int candidateBudget = 64) =>
        new(this, new(null, cursor, call, candidateBudget));
    public Operation BeginCivilization(CivilizationSlot civilization, string call, int candidateBudget = 64) =>
        new(this, new(civilization, default, call, candidateBudget));

    public sealed partial class Operation : IDisposable
    {
        private readonly WorldDestructionEditor parent;
        private WorldDestructionEditState state;
        private CivilizationElimination.Operation? child;
        private readonly List<Exception> failures = [];
        private bool disposed, faulted, advancing;
        public ObjectEditResult? Result => state.Result;
        public LifecycleDecision? Pending => child?.Pending;
        public WorldDestructionPhase Phase => state.Phase;
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();

        internal Operation(WorldDestructionEditor parent, WorldDestructionEditState state)
        {
            ArgumentException.ThrowIfNullOrEmpty(state.Call);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(state.CandidateBudget);
            this.parent = parent;
            this.state = state with { Child = null, PresentationFailures = new([]) };
        }
        public LifecycleDecision? Resume(ResearchReply? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("Failed or executing destruction edit cannot resume");
            }

            if (Result is not null)
            {
                return null;
            }

            advancing = true;
            try
            {
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null && answer is null)
                {
                    return Pending;
                }

                if (Pending is null)
                {
                    answer = null;
                }

                if (state.Phase == WorldDestructionPhase.Initial)
                {
                    Begin();
                }

                while (Result is null)
                {
                    if (child is not null)
                    {
                        var decision = child.ResumeDecision(answer);
                        answer = null;
                        if (child.Result is null)
                        {
                            return decision;
                        }

                        failures.AddRange(child.PresentationFailures);
                        child.Dispose();
                        child = null;
                        if (state.Phase is WorldDestructionPhase.Stack or WorldDestructionPhase.Civilization)
                        { Finish(ObjectEditResult.Applied); break; }
                    }
                    NextCity();
                }
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private void Begin()
        {
            if (state.Civilization is not { } owner)
            {
                // Preserve U01's accepted Absent path and its captured first stack.
                state = state with { Phase = WorldDestructionPhase.Stack };
                child = parent.StartStack(state.Cursor, state.Call + "/stack", state.CandidateBudget);
                return;
            }
            if (owner.Value is 0 or >= EntityLimits.Civilizations || !parent.World.Globals.CivsAlive.Contains(owner.Value))
            { Finish(ObjectEditResult.Unavailable); return; }
            parent.World.Globals.HumanPlayers = parent.World.Globals.HumanPlayers.With(owner.Value, false);
            state = state with { Phase = WorldDestructionPhase.City, NextCity = parent.World.Entities.Cities.End - 1 };
        }
        private void NextCity()
        {
            var owner = state.Civilization!.Value;
            while (state.NextCity >= 0)
            {
                int slot = state.NextCity;
                state = state with { NextCity = slot - 1 };
                ref readonly var city = ref parent.World.Entities.Cities.Storage[slot];
                if (!city.Token.Occupied || city.Owner != owner)
                {
                    continue;
                }

                child = parent.StartCity(slot, state.Call + "/city/" + slot, state.CandidateBudget);
                return;
            }
            // The final V01 child owns destruction/recreation; S03 adds no unit purge.
            state = state with { Phase = WorldDestructionPhase.Civilization };
            child = parent.StartCheck(owner.Value, state.Call + "/civilization", state.CandidateBudget);
        }
        private void Finish(ObjectEditResult result) => state = state with { Phase = WorldDestructionPhase.Completed, NextCity = -1, Result = result };
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
