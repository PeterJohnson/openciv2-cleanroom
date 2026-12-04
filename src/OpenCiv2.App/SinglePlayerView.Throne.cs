namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private readonly ThroneView throne;
    private ulong? throneRevision;
    private void ConcealThrone() { throne.Conceal(); throneRevision = null; }
    private void CloseThrone() { ConcealThrone(); Refresh(); controls["throne"].Focus(); }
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
    private void RefreshThrone()
    {
        if (throne.IsVisible && (!owner.Ready || owner.Stopped || pauseForControl
            || editor?.IsVisible == true || panel.View.Command?.Interaction is not null
            || throne.Presentation?.Observer != panel.View.Identity || throneRevision != CurrentAdvisorRevision))
        { ConcealThrone(); }
    }
}
