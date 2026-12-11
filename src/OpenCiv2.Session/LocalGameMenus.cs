using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    /// <summary>P05 immutable selected menu content; no gameplay preparation or catalog fallback.</summary>
    public NativeMenuContent? ReadMenuContent()
    {
        CheckAlive();
        return nativeScenario is null ? null : new(nativeScenario.Profile.Pack);
    }
}

public sealed partial class HotseatGame
{
    public NativeMenuContent? ReadMenuContent()
    {
        CheckAlive();
        return nativeScenario is null ? null : new(nativeScenario.Profile.Pack);
    }
}
