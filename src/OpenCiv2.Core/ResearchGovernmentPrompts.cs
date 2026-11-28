using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum ResearchTutorial { Republic, Railroad, Refrigeration, Trade, Seafaring, Writing }
public sealed record ResearchGovernmentChoice(int Civilization, int Advance, Government Current, Government Proposed, bool Monarchy);
/// <summary>Owned choice or terminal state, restored against the matching retained world.</summary>
public sealed record ResearchGovernmentState(int Civilization, int Advance, bool Completed, ResearchGovernmentChoice? Pending);
public interface IResearchGovernmentEffects
{
    int ConfirmGovernment(ResearchGovernmentChoice choice);
    void RevolutionStarting(int civilization);
    void Tutorial(int civilization, ResearchTutorial tutorial);
}

/// <summary>V03 §11 local government/tutorial prompts. The caller owns human/local/autoplay gates;
/// accepting reply1 invokes the actual V02 direct Anarchy setter, not its announced-change wrapper.</summary>
public sealed class ResearchGovernmentPrompts(GameState world, GovernmentChanges governments, IResearchGovernmentEffects effects)
{
    private IResearchGovernmentEffects Effects => effects;
    private GovernmentChanges Governments => governments;
    private Government Current(int c) => (Government)unchecked((byte)world.Civilizations[c].Government);

    public void Run(int c, int advance)
    {
        using var operation = Begin(c, advance);
        int? reply = null;
        while (!operation.Completed)
        {
            var question = operation.Resume(reply);
            reply = question is null ? null : effects.ConfirmGovernment(question);
        }
    }

    public Operation Begin(int civilization, int advance) => new(this, civilization, advance);
    public Operation Restore(ResearchGovernmentState saved)
    {
        ValidateState(saved);
        return new(this, saved.Civilization, saved.Advance, saved);
    }
    public static void ValidateState(ResearchGovernmentState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Civilization is < 0 or >= EntityLimits.Civilizations || saved.Completed && saved.Pending is not null)
        { throw new ArgumentException("Invalid research government continuation"); }
        if (saved.Pending is { } choice && (choice.Civilization != saved.Civilization || choice.Advance != saved.Advance
            || choice.Monarchy != (saved.Advance == AdvanceIds.Monarchy)
            || choice.Proposed != Proposed(saved.Advance)
            || choice.Monarchy && choice.Current != Government.Despotism
            || !choice.Monarchy && choice.Current is Government.Democracy or Government.Anarchy
            || !choice.Monarchy && choice.Current == choice.Proposed))
        { throw new ArgumentException("Invalid retained government choice"); }
    }
    private static Government Proposed(int advance) => advance switch
    {
        AdvanceIds.Monarchy => Government.Monarchy,
        AdvanceIds.Republic => Government.Republic,
        AdvanceIds.Democracy => Government.Democracy,
        AdvanceIds.Communism => Government.Communism,
        AdvanceIds.Fundamentalism => Government.Fundamentalism,
        _ => throw new ArgumentException("Advance has no government choice")
    };
    public sealed class Operation : IDisposable
    {
        private readonly ResearchGovernmentPrompts parent;
        private readonly int civilization, advance;
        private bool faulted, disposed, advancing;
        public bool Completed { get; private set; }
        public ResearchGovernmentChoice? Pending { get; private set; }
        public bool CanCapture => !faulted && !disposed && !advancing;
        internal Operation(ResearchGovernmentPrompts parent, int civilization, int advance, ResearchGovernmentState? saved = null)
        { this.parent = parent; this.civilization = civilization; this.advance = advance; Completed = saved?.Completed ?? false; Pending = saved?.Pending; }
        public ResearchGovernmentState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Government continuation is not at a checkpoint boundary"); }
            var saved = new ResearchGovernmentState(civilization, advance, Completed, Pending);
            ValidateState(saved);
            return saved;
        }
        public ResearchGovernmentChoice? Resume(int? answer = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("A failed or executing research government prompt cannot resume"); }
            if (Completed)
            { return null; }
            try
            {
                advancing = true;
                MapKnowledge.RequireLocal(parent.World);
                if (Pending is not null)
                {
                    if (answer is null)
                    { return Pending; }
                    Pending = null;
                    if (answer == 1)
                    {
                        parent.Effects.RevolutionStarting(civilization);
                        parent.Governments.Set(civilization, (int)Government.Anarchy);
                    }
                }
                else
                {
                    var selected = parent.Select(civilization, advance);
                    if (selected.Early)
                    { Completed = true; return null; }
                    if (selected.Choice is not null)
                    { return Pending = selected.Choice; }
                }
                parent.TutorialTail(civilization, advance);
                Completed = true;
                return null;
            }
            catch { faulted = true; throw; }
            finally { advancing = false; }
        }
        public void Dispose() => disposed = true;
    }
    private GameState World => world;
    private (ResearchGovernmentChoice? Choice, bool Early) Select(int c, int advance)
    {
        if (advance == AdvanceIds.Monarchy)
        {
            if (Current(c) == Government.Despotism)
            { return (new(c, advance, Current(c), Government.Monarchy, true), false); }
        }
        else if (advance is AdvanceIds.Republic or AdvanceIds.Democracy or AdvanceIds.Communism or AdvanceIds.Fundamentalism)
        {
            if (world.Globals.GameOptions.Tutorial && advance == AdvanceIds.Republic
                && unchecked((byte)world.Civilizations[c].Government) < (byte)Government.Communism)
            { effects.Tutorial(c, ResearchTutorial.Republic); return (null, true); }
            var proposed = Proposed(advance);
            if (advance != AdvanceIds.Democracy && Current(c) == proposed)
            { return (null, true); }
            if (Current(c) is not (Government.Democracy or Government.Anarchy))
            { return (new(c, advance, Current(c), proposed, false), false); }
        }
        return (null, false);
    }
    private void TutorialTail(int c, int advance)
    {
        if (world.Globals.GameOptions.Tutorial)
        {
            ResearchTutorial? tutorial = advance switch
            {
                AdvanceIds.Railroad => ResearchTutorial.Railroad,
                AdvanceIds.Refrigeration => ResearchTutorial.Refrigeration,
                AdvanceIds.Trade => ResearchTutorial.Trade,
                AdvanceIds.Seafaring => ResearchTutorial.Seafaring,
                AdvanceIds.Writing => ResearchTutorial.Writing,
                _ => null
            };
            if (tutorial is { } value)
            { effects.Tutorial(c, value); }
        }
    }
}
