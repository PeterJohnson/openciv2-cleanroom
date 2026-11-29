using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public sealed record TechnologyEditorOption(int Advance, string Name, bool Known, bool MissingPrerequisites);
public interface ITechnologyEditorEffects
{
    void AllKnowledge(int civilization, bool granted);
    void RefreshCities();
}
public enum TechnologyEditPhase { Initial, GrantOne, GrantAll, Complete }
/// <summary>S03 §3 retained technology edit, restored with its matching world/process/RNG.
/// Authority and UI drafts belong to the caller; this is not a native owner envelope.</summary>
public sealed record TechnologyEditState(int Civilization, int Advance, bool All, string Call,
    TechnologyEditPhase Phase, int NextAdvance, ObjectEditResult? Result, ResearchGrantState? Grant,
    OwnedList<string> PresentationFailures);

/// <summary>S03 §3 technology editor. Additions use V03; removals deliberately do not undo
/// grant effects. All-grant processing yields between advances and retains actual child decisions.</summary>
public sealed class TechnologyEditor(GameState world, RuleState rules, ResearchGrants grants, ITechnologyEditorEffects effects)
{
    private GameState World => world;
    private RuleState Rules => rules;
    private ResearchGrants Grants => grants;
    private ITechnologyEditorEffects Effects => effects;
    private bool Offered(int civilization) => civilization is > 0 and < EntityLimits.Civilizations && world.Globals.CivsAlive.Contains(civilization);
    private bool Knows(int civilization, int advance) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, civilization, advance);
    public OwnedList<TechnologyEditorOption> Options(CivilizationSlot civilization)
    {
        if (!Offered(civilization.Value))
        { return new([]); }
        List<TechnologyEditorOption> options = [];
        for (int advance = 0; advance < RuleLimits.Advances; ++advance)
        {
            var rule = rules.Definitions.Advances[advance];
            if (!rule.Enabled)
            { continue; }
            bool known = Knows(civilization.Value, advance);
            options.Add(new(advance, RuleText.Display(rule.Identity.Name), known,
                !known && (!Knows(civilization.Value, (int)rule.Prerequisites[0]) || !Knows(civilization.Value, (int)rule.Prerequisites[1]))));
        }
        return new(options);
    }
    public Operation? Begin(CivilizationSlot civilization, int advance, bool all, string call)
    {
        ArgumentException.ThrowIfNullOrEmpty(call);
        MapKnowledge.RequireLocal(world);
        if (!Offered(civilization.Value) || advance is < 0 or >= RuleLimits.Advances || !rules.Definitions.Advances[advance].Enabled)
        { return null; }
        return new(this, civilization.Value, advance, all, call);
    }
    public Operation Restore(TechnologyEditState saved)
    {
        ValidateState(saved);
        return new(this, saved.Civilization, saved.Advance, saved.All, saved.Call, saved);
    }
    public static void ValidateState(TechnologyEditState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Civilization is < 1 or >= EntityLimits.Civilizations || saved.Advance is < 0 or >= RuleLimits.Advances
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase) || saved.NextAdvance is < 0 or > RuleLimits.Advances
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(s => s is null)
            || (saved.Phase == TechnologyEditPhase.Complete) != (saved.Result is not null)
            || saved.Result is not (null or ObjectEditResult.Applied or ObjectEditResult.Unavailable or ObjectEditResult.InvalidChoice)
            || saved.Phase == TechnologyEditPhase.Initial && (saved.NextAdvance != 0 || saved.Grant is not null || saved.PresentationFailures.Count != 0)
            || saved.Phase == TechnologyEditPhase.GrantOne && (saved.All || saved.NextAdvance != saved.Advance || saved.Grant is null)
            || saved.Phase == TechnologyEditPhase.GrantAll && (!saved.All || saved.NextAdvance >= RuleLimits.Advances)
            || saved.Phase == TechnologyEditPhase.Complete && (saved.Grant is not null
                || saved.Result != ObjectEditResult.Applied && (saved.NextAdvance != 0 || saved.PresentationFailures.Count != 0)
                || saved.Result == ObjectEditResult.Applied && (saved.All ? saved.NextAdvance is not (0 or RuleLimits.Advances) : saved.NextAdvance != 0 && saved.NextAdvance != saved.Advance)))
        { throw new ArgumentException("Invalid technology editor continuation"); }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (saved.Phase is not (TechnologyEditPhase.GrantOne or TechnologyEditPhase.GrantAll)
                || grant.Civilization != saved.Civilization || grant.Advance != saved.NextAdvance || grant.Source != 0 || grant.SkipPedia
                || grant.Call != saved.Call + "/grant/" + saved.NextAdvance
                || grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Invalid technology editor grant child"); }
        }
    }

    public sealed class Operation : IDisposable
    {
        private readonly TechnologyEditor parent;
        private readonly int civilization, advance;
        private readonly bool all;
        private readonly string call;
        private readonly List<Exception> failures = [];
        private TechnologyEditPhase phase;
        private int next;
        private ResearchGrants.Operation? child;
        private bool advancing, disposed, faulted;
        public ObjectEditResult? Result { get; private set; }
        public ResearchGrantDecision? Pending => child?.Pending;
        public IReadOnlyList<Exception> PresentationFailures => failures.AsReadOnly();
        public bool CanCapture => !advancing && !disposed && !faulted && (child?.CanCapture ?? true);
        internal Operation(TechnologyEditor parent, int civilization, int advance, bool all, string call, TechnologyEditState? saved = null)
        {
            this.parent = parent;
            this.civilization = civilization;
            this.advance = advance;
            this.all = all;
            this.call = call;
            if (saved is not null)
            {
                phase = saved.Phase;
                next = saved.NextAdvance;
                Result = saved.Result;
                failures.AddRange(saved.PresentationFailures.Select(s => new InvalidOperationException(s)));
                child = saved.Grant is null ? null : parent.Grants.Restore(saved.Grant);
            }
        }
        public TechnologyEditState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Technology editor has no checkpoint boundary"); }
            var saved = new TechnologyEditState(civilization, advance, all, call, phase, next, Result,
                child?.Capture(), new(failures.Select(e => e.Message)));
            ValidateState(saved);
            return saved;
        }
        public ResearchGrantDecision? Resume(int? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing technology edit cannot resume"); }
            if (Result is not null)
            { return null; }
            try
            {
                advancing = true;
                MapKnowledge.RequireLocal(parent.World);
                if (phase == TechnologyEditPhase.Initial)
                {
                    if (!parent.Offered(civilization))
                    { Finish(ObjectEditResult.Unavailable); return null; }
                    if (!parent.Rules.Definitions.Advances[advance].Enabled)
                    { Finish(ObjectEditResult.InvalidChoice); return null; }
                    if (all)
                    {
                        if (parent.World.Civilizations[civilization].FutureTechs != 0)
                        {
                            parent.World.Civilizations[civilization].Advances = default;
                            for (int a = 0; a < RuleLimits.Advances; ++a)
                            { parent.World.Globals.AdvanceKnownBy[a] = parent.World.Globals.AdvanceKnownBy[a].With(civilization, false); }
                            parent.World.Civilizations[civilization].FutureTechs = 0;
                            parent.World.Civilizations[civilization].NumAdvances = 1;
                            Finish(ObjectEditResult.Applied, false);
                            return null;
                        }
                        phase = TechnologyEditPhase.GrantAll;
                    }
                    else if (parent.Knows(civilization, advance))
                    {
                        parent.World.Civilizations[civilization].Advances = parent.World.Civilizations[civilization].Advances.With(advance, false);
                        parent.World.Globals.AdvanceKnownBy[advance] = parent.World.Globals.AdvanceKnownBy[advance].With(civilization, false);
                        Recount();
                        Finish(ObjectEditResult.Applied);
                        return null;
                    }
                    else
                    { phase = TechnologyEditPhase.GrantOne; next = advance; }
                    answer = null;
                }
                child ??= parent.Grants.Begin(civilization, next, 0, false, call + "/grant/" + next);
                var pending = child.Resume(answer);
                if (!child.Completed)
                { return pending; }
                failures.AddRange(child.PresentationFailures);
                child.Dispose();
                child = null;
                if (phase == TechnologyEditPhase.GrantOne)
                { Recount(); Finish(ObjectEditResult.Applied); }
                else if (++next == RuleLimits.Advances)
                {
                    parent.World.Civilizations[civilization].FutureTechs = 1;
                    Finish(ObjectEditResult.Applied, true);
                }
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private void Recount()
        {
            parent.World.Civilizations[civilization].NumAdvances = 0;
            for (int a = 0; a < RuleLimits.Advances; ++a)
            {
                if (parent.Knows(civilization, a))
                { ++parent.World.Civilizations[civilization].NumAdvances; }
            }
        }
        private void Finish(ObjectEditResult result, bool? allKnowledge = null)
        {
            Result = result;
            phase = TechnologyEditPhase.Complete;
            if (result != ObjectEditResult.Applied)
            { return; }
            if (allKnowledge is { } granted)
            { Present(() => parent.Effects.AllKnowledge(civilization, granted)); }
            Present(parent.Effects.RefreshCities);
        }
        private void Present(Action effect)
        {
            try
            { effect(); }
            catch (Exception error) { failures.Add(error); }
        }
        public void Dispose() { disposed = true; child?.Dispose(); }
    }
}
