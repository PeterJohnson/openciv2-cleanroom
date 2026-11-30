using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public static partial class NativeScenarioOwnerStateCodec
{
    // Control envelopes retain an existing layout discriminator after their new magic.
    // No historical actor or retained round selector is rewritten to match the new seat.
    internal static bool HasControlState(SinglePlayerOwnerState owner, SinglePlayerInputState? input)
        => owner.Frontend.Observer.Value == 0
        || input is { Round: var round } && ((!round.Fallback && round.Civilization != owner.Frontend.Observer.Value)
            || round.Human.Observer != owner.Frontend.Observer.Value)
        || owner.PlayerCommands.Any(c => c.Actor.Civilization != owner.Frontend.Observer)
        || owner.Notices.Any(n => n.Key != owner.Frontend.Observer);
}
