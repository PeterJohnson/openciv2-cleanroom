using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private readonly ThroneView throne;
    private ulong? throneRevision;
    private void ConcealThrone() { throne.Conceal(); throneRevision = null; }
    private void CloseThrone() { ConcealThrone(); Refresh(); map.Focus(); }
    private void OpenThrone()
    {
        panel.Refresh();
        if (boundPlayer is null || !owner.Ready || owner.Stopped || pauseForControl
            || editor?.IsVisible == true || panel.View.Command?.Interaction is not null)
        { ConcealThrone(); return; }
        var room = owner.ReadThrone();
        if (room is null || room.Observer != panel.View.Identity)
        { ConcealThrone(); return; }
        cityOpen = false;
        cityManagement.Close();
        ConcealEncyclopedia();
        ConcealAdvisors();
        ConcealCredits();
        throneRevision = CurrentAdvisorRevision;
        throne.Open(room);
        Refresh();
    }
    private void UpgradeThrone(SinglePlayerDesktopGame game)
    {
        panel.Refresh();
        if (game.ReadThrone() is not { } room || room.Observer != panel.View.Identity
            || CurrentAdvisorRevision is not { } revision || game.Game.ThroneEditorChoices() is not { Count: > 0 } choices)
        { return; }
        throneRevision = revision;
        throne.Choose(room, choices, id =>
        {
            panel.Refresh();
            if (throne.Presentation != room || !ReferenceEquals(boundPlayer, game.Player)
                || room.Observer != panel.View.Identity || CurrentAdvisorRevision != revision
                || game.Editor.InspectControl()?.Revision != revision)
            { CloseThrone(); return; }
            ConcealThrone();
            var receipt = game.Editor.Apply(new(WorldEditKind.ThroneUpgrade, id, Owner: room.Observer.Observer));
            feedback = receipt.Accepted ? "Throne room improved" : "That upgrade is no longer available.";
            Refresh();
            map.Focus();
        });
        Refresh();
    }
    private void RefreshThrone()
    {
        if (throne.IsVisible && (!owner.Ready || owner.Stopped || pauseForControl
            || editor?.IsVisible == true || panel.View.Command?.Interaction is not null
            || throne.Presentation?.Observer != panel.View.Identity || throneRevision != CurrentAdvisorRevision))
        { ConcealThrone(); }
    }
}
