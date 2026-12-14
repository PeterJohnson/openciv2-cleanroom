using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>P09 owned private room snapshot. Hosts discard it when the observer binding expires.</summary>
public sealed record ThronePresentation(ClientIdentity Observer, ThroneRoomReport Room);

public sealed partial class SinglePlayerGame
{
    public IReadOnlyList<int> ThroneEditorChoices()
    {
        CheckAlive();
        int actor = Player.Identity.Observer.Value;
        if (Editor.Status is not { Enabled: true, Available: true } || runtime.World.Multiplayer.LocalHuman != actor)
        { return []; }
        using var upgrade = ThroneProgress.BeginUpgrade(runtime.World, actor);
        return upgrade?.Choices().Select(ThroneInteraction.Id).ToArray() ?? [];
    }

    public ThronePresentation? ReadThrone()
    {
        CheckAlive();
        if (!session.Initialized || session.Stopped || runtime.ContentEditing)
        { return null; }
        var observer = Player.Identity;
        return new(observer, ThroneProgress.ReadRoom(runtime.World, observer.Observer.Value));
    }
}

public sealed partial class HotseatGame
{
    public ThronePresentation? ReadThrone()
    {
        CheckAlive();
        if (closed || !session.Initialized || session.Stopped || Player is null || temporaryAccess
            || PendingAccess is not null || PendingHandoff is not null || passwordChange is not null || runtime.ContentEditing)
        { return null; }
        var observer = Player.Identity;
        return new(observer, ThroneProgress.ReadRoom(runtime.World, observer.Observer.Value));
    }
}
