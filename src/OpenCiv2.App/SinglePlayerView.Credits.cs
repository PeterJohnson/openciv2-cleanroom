namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private readonly CreditsView credits;
    private ulong? creditsRevision;
    private void ConcealCredits() { credits.Conceal(); creditsRevision = null; }
    private void CloseCredits() { ConcealCredits(); Refresh(); controls["credits"].Focus(); }
    private void OpenCredits()
    {
        panel.Refresh();
        if (boundPlayer is null || !owner.Ready || owner.Stopped || pauseForControl || editor?.IsVisible == true
            || panel.View.Command?.Interaction is not null || panel.View.SinglePlayer?.CanAct != true)
        { return; }
        cityOpen = false;
        cityManagement.Close();
        ConcealAdvisors();
        ConcealEncyclopedia();
        ConcealThrone();
        creditsRevision = CurrentAdvisorRevision;
        try
        { credits.Open(owner.PrepareCreditsPages()); }
        catch (Exception error) { credits.Open(null); credits.Unavailable("Unable to load credits: " + error.Message); }
        Refresh();
    }
    private void RefreshCredits()
    {
        if (credits.IsVisible && (!owner.Ready || owner.Stopped || pauseForControl || editor?.IsVisible == true
            || panel.View.Command?.Interaction is not null || credits.Pages is { } pages && pages.Observer != panel.View.Identity
            || creditsRevision != CurrentAdvisorRevision))
        { ConcealCredits(); }
    }
}
