using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>Validates prepared nested grant prompts without evaluating diplomacy or live rules.</summary>
internal static class ScenarioGrantCheckpointInteraction
{
    internal static ResearchGrantState Leaf(ScenarioDispatchState dispatch)
    {
        return Leaf(dispatch.Technology?.Grant ?? throw new ArgumentException("Missing scenario grant"));
    }
    internal static ResearchGrantState Leaf(ResearchGrantState grant)
    {
        for (int depth = 0; grant.Library is { } child; ++depth)
        {
            if (depth >= ResearchGrants.MaximumCheckpointDepth)
            { throw new ArgumentException("Grant nesting budget exceeded"); }
            grant = child;
        }
        return grant;
    }
    internal static int Observer(ScenarioDispatchState dispatch)
    {
        var leaf = Leaf(dispatch);
        return leaf.Government?.Civilization ?? leaf.Emissary?.Actor
            ?? throw new ArgumentException("Scenario grant has no retained decision");
    }
    internal static void Validate(ScenarioDispatchState? dispatch, InteractionSpec? prepared)
    {
        if (prepared is null)
        { return; } // A core child can be captured before its first presentation.
        if (dispatch?.Phase != ScenarioDispatchPhase.Technology)
        { throw new ArgumentException("Prepared grant prompt has no pending grant"); }
        Validate(dispatch.Technology!.Grant!, prepared);
    }
    internal static void Validate(ResearchGrantState grant, InteractionSpec prepared)
    {
        var leaf = Leaf(grant);
        int[] choices = leaf.Government is not null ? [0, 1]
            : leaf.Emissary?.Pending is EmissaryDecision.Receive receive ? receive.Offer.AllowIntelligence ? [0, 1, 2] : [0, 1]
            : leaf.Emissary?.Pending is EmissaryDecision.Intelligence ? [0]
            : throw new ArgumentException("Unsupported retained grant prompt");
        if (prepared.Prompt is null || prepared.Recipient is not { Value: > 0 } || prepared.Choices is null
            || !prepared.Choices.SequenceEqual(choices) || prepared.Options is null
            || prepared.Options.Any(option => option is null || option.Label is null)
            || prepared.Options.Count != 0 && !prepared.Options.Select(option => option.Value).SequenceEqual(choices))
        { throw new ArgumentException("Invalid prepared grant prompt"); }
    }
}
