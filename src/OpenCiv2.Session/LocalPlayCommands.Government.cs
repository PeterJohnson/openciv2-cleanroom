using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public static partial class LocalPlayCommands
{
    public const string Revolution = "civilization.revolution";

    private static void RegisterGovernmentCommands(SessionRuntime runtime, IPreferenceWriter preferences, RateDecisionPreferences choices) =>
        runtime.RegisterCommand(new(
            new(1, Revolution, "Request a revolution or choose an already available new government.", AccessClass.Player,
                new([]), new([new("government")])),
            (actor, _, world) => new(ValidatePhase(actor, world)),
            _ => new PlayerRevolutionOperation(preferences, choices)));
}
