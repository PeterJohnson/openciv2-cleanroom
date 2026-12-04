namespace OpenCiv2.Session;

public sealed partial class HotseatGame
{
    /// <summary>P10 pure preparation from retained selected-locale documents.</summary>
    public CreditsContext? PrepareCredits()
    {
        CheckAlive();
        if (closed || !session.Initialized || session.Stopped || Player is null || temporaryAccess
            || PendingAccess is not null || PendingHandoff is not null || passwordChange is not null || runtime.ContentEditing)
        { return null; }
        return new(Player!.Identity, nativeScenario is null ? null : new(nativeScenario.Profile.Pack));
    }
}
