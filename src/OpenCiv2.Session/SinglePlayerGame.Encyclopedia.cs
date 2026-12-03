namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    /// <summary>Trusted host preparation for a read-only Civilopedia. No editor authority,
    /// gameplay command, file read or RNG draw is needed. Native catalogs use retained bytes.</summary>
    public EncyclopediaContext? PrepareEncyclopedia()
    {
        CheckAlive();
        if (!session.Initialized || session.Stopped || runtime.ContentEditing)
        { return null; }
        return EncyclopediaPreparation.Capture(runtime, Player, nativeScenario);
    }
}
