using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>Validates retained mechanic presentation without replaying its preparation.</summary>
internal static class ScenarioCheckpointInteraction
{
    internal static int Observer(ScenarioDispatchState dispatch) => dispatch.Phase == ScenarioDispatchPhase.Creation
        ? (ContactCheckpointInteraction.Describe(dispatch.Creation!)
            ?? throw new ArgumentException("Scenario creation has no retained choice")).Observer
        : ScenarioGrantCheckpointInteraction.Observer(dispatch);

    internal static void Validate(ScenarioDispatchState? dispatch, InteractionSpec? prepared)
    {
        if (prepared is null)
        { return; } // A core child can be captured before its first presentation.
        if (dispatch?.Phase == ScenarioDispatchPhase.Creation)
        { ContactCheckpointInteraction.Validate(dispatch.Creation!, prepared); }
        else
        { ScenarioGrantCheckpointInteraction.Validate(dispatch, prepared); }
    }
}
