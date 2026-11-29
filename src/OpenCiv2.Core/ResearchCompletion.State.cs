using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum ResearchCompletionPhase { Begin, InitialChoice, BeginGrant, Grant, FinalChoice, Government, Done }

/// <summary>V03 §9 retained completion, including its real selection, grant and government children.
/// Restore against matching world/process/RNG; this record grants no session authority.</summary>
public sealed record ResearchCompletionState(int Civilization, int Source, string Call,
    ResearchCompletionPhase Phase, int CompletedAdvance, bool Finished, int? Result,
    ResearchSelectionState? Selection, ResearchGrantState? Grant, ResearchGovernmentState? Government,
    OwnedList<string> PresentationFailures);

public sealed partial class ResearchFlow
{
    private ResearchSelection RestoreSelection(ResearchSelectionState saved) =>
        ResearchSelection.Restore(world, ruleState, random, choiceEffects, saved);
    public Completion RestoreCompletion(ResearchCompletionState saved)
    {
        ValidateCompletionState(saved);
        return new(this, saved.Civilization, saved.Source, saved.Call, saved);
    }
    public static void ValidateCompletionState(ResearchCompletionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        var phase = saved.Phase;
        bool choosing = phase is ResearchCompletionPhase.InitialChoice or ResearchCompletionPhase.FinalChoice;
        if (saved.Civilization is < 0 or >= EntityLimits.Civilizations || string.IsNullOrWhiteSpace(saved.Call)
            || !Enum.IsDefined(phase) || phase == ResearchCompletionPhase.BeginGrant
            || saved.CompletedAdvance >= RuleLimits.Advances
            || saved.Finished != (phase == ResearchCompletionPhase.Done)
            || saved.Result != (saved.Finished ? saved.CompletedAdvance : (int?)null)
            || choosing != (saved.Selection is not null)
            || (phase == ResearchCompletionPhase.Grant) != (saved.Grant is not null)
            || (phase == ResearchCompletionPhase.Government) != (saved.Government is not null)
            || phase == ResearchCompletionPhase.Begin && saved.CompletedAdvance != 0
            || phase == ResearchCompletionPhase.InitialChoice && saved.CompletedAdvance >= 0
            || phase is ResearchCompletionPhase.Grant or ResearchCompletionPhase.FinalChoice or ResearchCompletionPhase.Government && saved.CompletedAdvance < 0
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(value => value is null)
            || phase is ResearchCompletionPhase.Begin or ResearchCompletionPhase.InitialChoice or ResearchCompletionPhase.Grant && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid research completion state"); }
        if (saved.Selection is { } selection)
        {
            ResearchSelection.ValidateState(selection);
            string suffix = phase == ResearchCompletionPhase.InitialChoice ? "/initial" : "/next";
            if (selection.Civilization != saved.Civilization || selection.Forced != 0 || !selection.Started || selection.Finished
                || selection.Call != saved.Call + suffix)
            { throw new ArgumentException("Invalid research completion selection"); }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Civilization != saved.Civilization || grant.Advance != saved.CompletedAdvance || grant.Source != saved.Source
                || grant.SkipPedia || grant.Call != saved.Call + "/grant"
                || grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed)
            { throw new ArgumentException("Invalid research completion grant"); }
        }
        if (saved.Government is { } government)
        {
            ResearchGovernmentPrompts.ValidateState(government);
            if (government.Civilization != saved.Civilization || government.Advance != saved.CompletedAdvance
                || government.Completed || government.Pending is null)
            { throw new ArgumentException("Invalid research completion government"); }
        }
    }
    public sealed partial class Completion
    {
        internal Completion(ResearchFlow flow, int civilization, int source, string call, ResearchCompletionState? saved = null)
        {
            this.flow = flow;
            c = civilization;
            this.source = source;
            this.call = call;
            if (saved is null)
            { return; }
            phase = saved.Phase;
            completed = saved.CompletedAdvance;
            Finished = saved.Finished;
            Result = saved.Result;
            Report(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            if (saved.Selection is { } choice)
            { selection = flow.RestoreSelection(choice); }
            if (saved.Grant is { } acquisition)
            { grant = flow.Grants.Restore(acquisition); }
            if (saved.Government is { } change)
            { government = flow.GovernmentPrompts.Restore(change); }
        }
        public bool CanCapture => AtBoundary && c is >= 0 and < EntityLimits.Civilizations && !string.IsNullOrWhiteSpace(call)
            && (selection?.CanCapture ?? true) && (grant?.CanCapture ?? true) && (government?.CanCapture ?? true);
        public ResearchDecision? Decision => selection?.Decision
            ?? (grant?.Pending is { } acquisition ? new ResearchDecision.Grant(acquisition)
                : government?.Pending is { } change ? new ResearchDecision.Grant(new ResearchGrantDecision.Government(change)) : null);
        public ResearchCompletionState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Research completion has no checkpoint boundary"); }
            var saved = new ResearchCompletionState(c, source, call, phase, completed, Finished, Result,
                selection?.Capture(), grant?.Capture(), government?.Capture(), new(PresentationFailures.Select(error => error.Message)));
            ValidateCompletionState(saved);
            return saved;
        }
    }
}
