using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed partial class CivilizationCreation
{
    public int? Advance(int candidateBudget, int? answer = null) => AdvanceDecision(candidateBudget, answer is { } value ? new(value) : null);
    public int? AdvanceDecision(int candidateBudget, ResearchReply? answer = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(candidateBudget);
        if (faulted || advancing)
        { throw new InvalidOperationException("Failed or executing civilization creation cannot resume"); }
        if (Result is not null)
        { return Result; }
        advancing = true;
        try
        {
            if (phase != CivilizationCreationPhase.Initial)
            { MapKnowledge.RequireLocal(world); }
            if (Pending is not null && answer is null)
            { return null; }
            if (Pending is null)
            { answer = null; }
            Pending = null;
            if (phase == CivilizationCreationPhase.Initial)
            {
                if (world.RemoteEntities is { } client && !(world.Globals.HumanPlayers.Contains(civilization) && world.Globals.Turn != 0))
                {
                    if (client.NewCivilization(civilization) is { } result)
                    { Complete(result); }
                    return Result;
                }
                Begin();
            }
            if (phase == CivilizationCreationPhase.Catchup && !Catchup(answer))
            { return null; }
            // A reply consumed by a catch-up grant must never answer placement contact.
            if (phase == CivilizationCreationPhase.Search)
            {
                if (search!.Advance(candidateBudget) is not { } site)
                { return null; }
                Admit(site);
                answer = null;
            }
            return phase is CivilizationCreationPhase.FirstUnit or CivilizationCreationPhase.SecondUnit or CivilizationCreationPhase.Defender
                ? Place(answer) : Result;
        }
        catch { faulted = true; grant?.Dispose(); unit?.Dispose(); throw; }
        finally { advancing = false; }
    }
    private void Begin()
    {
        if (world.Globals.HumanPlayers.Contains(civilization) && world.Globals.Turn != 0)
        { Complete(0); return; }
        MapKnowledge.RequireLocal(world);
        oldTribe = world.Civilizations[civilization].Tribe;
        regionalCounts = ResetPrefix();
        if (world.Globals.Turn != 0)
        {
            restoreAlive = world.Globals.CivsAlive.Contains(civilization);
            world.Globals.CivsAlive = world.Globals.CivsAlive.With(civilization, false);
            phase = CivilizationCreationPhase.Catchup;
        }
        else
        { InitializeSearch(); }
    }
    private bool Catchup(ResearchReply? answer)
    {
        while (advance < RuleLimits.Advances - 1)
        {
            if (grant is not null)
            {
                var decision = grant.Resume(answer?.Selected);
                answer = null;
                if (!grant.Completed)
                { Pending = decision; return false; }
                presentationFailures.AddRange(grant.PresentationFailures);
                grant.Dispose();
                grant = null;
                ++advance;
                continue;
            }
            if ((!world.Globals.HumanPlayers.Contains(world.Globals.FirstDiscoverer[advance])
                    || world.Globals.AdvanceKnownBy[advance].Count > 2)
                && world.Globals.AdvanceKnownBy[advance].Intersects(world.Globals.HumanPlayers))
            {
                int difficulty = unchecked((byte)world.Globals.Difficulty);
                if (difficulty != 0 && random.PrimaryModulo(new ChoiceKey("V01.creation.catch-up", call, advance), difficulty + 1) != 0)
                {
                    var research = services.CatchupResearch ?? throw new InvalidOperationException("Nonzero-turn catch-up requires the research grant service");
                    grant = research.Begin(civilization, advance, civilization, false, call + "/catch-up/" + advance);
                    continue;
                }
            }
            ++advance;
        }
        if (restoreAlive)
        { world.Globals.CivsAlive = world.Globals.CivsAlive.With(civilization); }
        restoreAlive = false;
        advance = 0;
        InitializeSearch();
        return true;
    }
    private void InitializeSearch()
    {
        world.Civilizations[civilization].UnitsActive = world.Civilizations[civilization].UnitsInProduction = world.Civilizations[civilization].UnitsLost = default;
        if (civilization == 0 || !world.Globals.HumanPlayers.Contains(civilization) && !SelectLeader()
            || !world.Globals.CivsAlive.Contains(civilization))
        { Complete(1); return; }
        search = new(world, civilization, regionalCounts!, random, call + "/site");
        regionalCounts = null;
        phase = CivilizationCreationPhase.Search;
    }
    private void Admit(StartingSite site)
    {
        if (world.Globals.Turn == 0)
        { site = StartingSites.ApplyHint(world, site, hints.Positions[world.Civilizations[civilization].Tribe]); }
        Site = site;
        if (site.Attempts > 2000 || site.Position.Y < 3 || site.Position.Y >= world.Map.Geometry.Height - 3)
        { blocked = 1; }
        ref var civ = ref world.Civilizations[civilization];
        if (!world.Globals.HumanPlayers.Contains(civilization))
        {
            civ.ScienceRate = unchecked((byte)(process.Rules.Leaders[civ.Tribe].Civilize + 3));
            civ.TaxRate = unchecked((byte)(9 - civ.ScienceRate));
        }
        if (world.Globals.HumanPlayers.Contains(civilization)
            || blocked == 0 && (world.Globals.Turn == 0 || !world.Globals.Rules.NoRestart)
                && world.Globals.Turn <= 350 - 35 * unchecked((byte)world.Globals.Difficulty))
        {
            BeginPlacement(site.Position);
            return;
        }
        world.Globals.CivsAlive = world.Globals.CivsAlive.With(civilization, false);
        civ.Tribe = oldTribe;
        if (world.Globals.CivsAlive.Except(CivilizationSet.Only(0)).Count >= 2)
        { Complete(0); return; }
        if (!world.Globals.Status.Won)
        { world.PendingEndReason = EndReason.Conquest; world.Globals.Status.Won = true; }
        Complete(-1);
    }
    private void BeginPlacement(MapPoint point)
    {
        world.Civilizations[civilization].NumAdvances = 1;
        // Barbarian checks terminate at V01's zero-owner guard, so this prefix has no decision boundary.
        for (int slot = world.Entities.Units.End - 1; slot >= 0; --slot)
        {
            ref readonly var candidate = ref world.Entities.Units.Storage[slot];
            if (candidate.Token.Occupied && candidate.Owner.Value == 0
                && world.Map.Geometry.WeightedDistance(point, candidate.Position, world.Globals.Rules.FlatWorld) < 9)
            { services.Deletion.Erase(slot, true); }
        }
        if (civilization == world.Multiplayer.LocalHuman)
        { world.Views[0] = world.Views[0] with { Center = point }; }
        Create(CivilizationCreationPhase.FirstUnit);
    }
    private void Create(CivilizationCreationPhase next)
    {
        phase = next;
        unit = services.Units.Begin(new((byte)(next == CivilizationCreationPhase.Defender ? 3 : 0)), new((byte)civilization),
            Site!.Value.Position, call + "/placement/" + PlacementName(next));
    }
    private static string PlacementName(CivilizationCreationPhase value) => value switch
    { CivilizationCreationPhase.FirstUnit => "first", CivilizationCreationPhase.SecondUnit => "second", CivilizationCreationPhase.Defender => "defender", _ => throw new ArgumentException("Not a placement phase") };
    private int? Place(ResearchReply? answer)
    {
        var point = Site!.Value.Position;
        while (unit is not null)
        {
            var decision = unit.Resume(answer);
            answer = null;
            if (!unit.Completed)
            { Pending = decision is null ? null : new LifecycleContact(decision); return null; }
            presentationFailures.AddRange(unit.PresentationFailures);
            unit.Dispose();
            unit = null;
            if (phase == CivilizationCreationPhase.FirstUnit)
            {
                world.Civilizations[civilization].CapitalX = unchecked((short)point.X);
                if (world.Globals.Turn > 20 && blocked == 0 && !world.Map.TileAt(point).RevealedTo.Intersects(world.Globals.HumanPlayers))
                { Create(CivilizationCreationPhase.SecondUnit); continue; }
            }
            else if (phase == CivilizationCreationPhase.SecondUnit && world.Globals.Turn > 40 && services.CanBuildUnit(civilization, new(3)))
            { Create(CivilizationCreationPhase.Defender); continue; }
        }
        for (int i = 0; i <= 20; ++i)
        {
            var tile = MapNeighborhoods.Offset(world.Map.Geometry, point, MapNeighborhoods.Radius[i], world.Globals.Rules.FlatWorld);
            if (world.Map.Geometry.InBounds(tile))
            { MapKnowledge.Explore(world, civilization, tile); }
        }
        Complete(1);
        return Result;
    }
    private void Complete(int result)
    { phase = CivilizationCreationPhase.Completed; Result = result; regionalCounts = null; restoreAlive = false; advance = 0; }
    public void Dispose() { if (disposed) { return; } disposed = true; grant?.Dispose(); unit?.Dispose(); }
}
