using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerGame
{
    public string? ReadEventHelp(string word) => nativeScenario is null ? null :
        EventEditorHelp.Read(nativeScenario.Profile.Pack).GetValueOrDefault(word);

    /// <summary>P05 immutable selected menu content; no gameplay preparation or catalog fallback.</summary>
    public DesktopForm? GraphicsForm(OpenCiv2.Contracts.GraphicsOptionChoices choices) =>
        nativeScenario is null ? null : DesktopForm.Graphics(nativeScenario.Profile.Pack, choices);
    public NativeMenuContent? ReadMenuContent()
    {
        CheckAlive();
        return nativeScenario is null ? null : new(nativeScenario.Profile.Pack);
    }
}

public sealed partial class HotseatGame
{
    public DesktopForm? JoinNameForm(HotseatJoin join) =>
        nativeScenario is not null && ReferenceEquals(PendingJoin, join) && join.Phase == HotseatJoinPhase.Name
        ? DesktopForm.Leader(nativeScenario.Profile.Pack, join.Name ?? "") : null;

    public DesktopForm? GraphicsForm(OpenCiv2.Contracts.GraphicsOptionChoices choices) =>
        nativeScenario is null ? null : DesktopForm.Graphics(nativeScenario.Profile.Pack, choices);
    public NativeMenuContent? ReadMenuContent()
    {
        CheckAlive();
        return nativeScenario is null ? null : new(nativeScenario.Profile.Pack);
    }
}
