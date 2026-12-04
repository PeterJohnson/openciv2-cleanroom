namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    /// <summary>P10 pure preparation from retained selected-locale documents.</summary>
    public CreditsContext? PrepareCredits()
    {
        CheckAlive();
        if (!session.Initialized || session.Stopped || runtime.ContentEditing)
        { return null; }
        return new(Player!.Identity, nativeScenario is null ? null : new(nativeScenario.Profile.Pack));
    }
}
