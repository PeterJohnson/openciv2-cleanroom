using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record ScenarioGrantState(ulong EventIdentity, string Call, bool Started, int? Result, ResearchGrantState? Grant);

/// <summary>S02 §9 MakeAggression and GiveTechnology with actual V04/V03 children.
/// Indirection is resolved once; the child owns treaty and advance semantics.</summary>
public sealed class ScenarioCivilizationActions(GameState world, DiplomaticWar war, ResearchGrants grants)
{
    public int MakeAggression(Event entry)
    {
        MapKnowledge.RequireLocal(world);
        int who = ScenarioActions.ResolveCivilization(entry, entry.Values.AggressionWhoCiv);
        int whom = ScenarioActions.ResolveCivilization(entry, entry.Values.AggressionWhomCiv);
        return MakeAggression(who, whom);
    }

    public static bool AggressionRecipients(GameState world, int who, int whom)
        => whom is >= 1 and <= 7 && world.Globals.CivsAlive.Contains(whom)
            && who is >= 1 and <= 7 && world.Globals.CivsAlive.Contains(who);

    /// <summary>S02 resolved operands; a zero V04 result can still include treaty changes.</summary>
    public int MakeAggression(int who, int whom)
    {
        MapKnowledge.RequireLocal(world);
        if (!AggressionRecipients(world, who, whom))
        { return 0; }
        return war.Force(who, whom) ? 1 : 0;
    }

    /// <summary>S02 resolved technology operands. Null means the live recipient was rejected;
    /// an admitted child retains V03 effects and choices with source zero and quiet false.</summary>
    public ResearchGrants.Operation? BeginGrant(int recipient, int advance, string call) =>
        BeginResolvedGrant(world, grants, recipient, advance, call);

    private static ResearchGrants.Operation? BeginResolvedGrant(
        GameState world, ResearchGrants grants, int recipient, int advance, string call)
    {
        MapKnowledge.RequireLocal(world);
        if (recipient is < 1 or > 7 || !world.Globals.CivsAlive.Contains(recipient))
        {
            return null;
        }
        return grants.Begin(recipient, advance, 0, false, call);
    }

    public GrantOperation BeginGrant(Event entry, string call) => new(world, grants, entry, call);
    public GrantOperation RestoreGrant(ScenarioGrantState saved)
    {
        ValidateGrantState(saved);
        var entry = world.Events.Collection.Find(saved.EventIdentity)
            ?? throw new ArgumentException("Scenario technology event is absent");
        return new(world, grants, entry, saved.Call, saved);
    }
    public static void ValidateGrantState(ScenarioGrantState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.EventIdentity == 0 || string.IsNullOrEmpty(saved.Call) || saved.Result is not (null or 0 or 1)
            || !saved.Started && (saved.Result is not null || saved.Grant is not null)
            || saved.Started && (saved.Result == 0 ? saved.Grant is not null : saved.Grant is null))
        { throw new ArgumentException("Invalid scenario technology continuation"); }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Civilization == 0 || grant.Source != 0 || grant.SkipPedia || grant.Call != saved.Call + "/grant"
                || grant.Phase == ResearchGrantPhase.Initial || (grant.Phase == ResearchGrantPhase.Completed) != (saved.Result == 1))
            { throw new ArgumentException("Invalid scenario technology child"); }
        }
    }
    public sealed class GrantOperation : IDisposable
    {
        private readonly GameState world;
        private readonly ResearchGrants grants;
        private readonly Event entry;
        private readonly string call;
        private ResearchGrants.Operation? child;
        private bool started, disposed, faulted, advancing;
        public int? Result { get; private set; }
        public ResearchGrantDecision? Pending => child?.Pending;
        public IReadOnlyList<Exception> PresentationFailures => child?.PresentationFailures ?? [];
        public bool CanCapture => !disposed && !faulted && !advancing && (child?.CanCapture ?? true)
            && world.Events.Collection.Contains(entry);
        public ScenarioGrantState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Scenario technology has no checkpoint boundary"); }
            return new(entry.Identity, call, started, Result, child?.Capture());
        }
        internal GrantOperation(GameState world, ResearchGrants grants, Event entry, string call, ScenarioGrantState? saved = null)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentException.ThrowIfNullOrEmpty(call);
            this.world = world;
            this.grants = grants;
            this.entry = entry;
            this.call = call;
            if (saved is not null)
            { started = saved.Started; Result = saved.Result; child = saved.Grant is null ? null : grants.Restore(saved.Grant); }
        }
        public ResearchGrantDecision? Resume(int? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed scenario technology grant cannot resume"); }
            if (Result is not null)
            { return null; }
            try
            {
                advancing = true;
                MapKnowledge.RequireLocal(world);
                if (!started)
                {
                    started = true;
                    int recipient = ScenarioActions.ResolveCivilization(entry, entry.Values.GiveTechCiv);
                    int advance = entry.Values.GiveTech;
                    child = BeginResolvedGrant(world, grants, recipient, advance, call + "/grant");
                    if (child is null)
                    {
                        Result = 0;
                        return null;
                    }
                    answer = null;
                }
                var pending = child!.Resume(answer);
                if (child.Completed)
                { Result = 1; }
                return pending;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { disposed = true; child?.Dispose(); }
    }
}
