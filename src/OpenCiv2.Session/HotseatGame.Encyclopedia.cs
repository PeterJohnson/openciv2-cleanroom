namespace OpenCiv2.Session;

public sealed partial class HotseatGame
{
    /// <summary>N04/P08 host preparation for the normal authenticated seat only. Private
    /// interjections never grant a broader browser, and handoff snapshots must be discarded.</summary>
    public EncyclopediaContext? PrepareEncyclopedia()
    {
        CheckAlive();
        if (closed || !session.Initialized || session.Stopped || Player is null || temporaryAccess
            || PendingAccess is not null || PendingHandoff is not null || passwordChange is not null || runtime.ContentEditing)
        { return null; }
        return EncyclopediaPreparation.Capture(runtime, Player, nativeScenario);
    }
}
