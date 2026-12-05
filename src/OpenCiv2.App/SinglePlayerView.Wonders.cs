using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private readonly WonderMovieView wonderMovie;
    private ClientIdentity? wonderObserver;
    private bool wonderHelp;
    private void ConcealWonderMovies()
    { wonderMovie.Conceal(); wonderObserver = null; wonderHelp = false; presentation.ClearWonderMovies(); }
    private void CompleteWonderMovie(WonderMovieNotice notice)
    {
        if (wonderObserver != boundPlayer?.Identity)
        {
            return;
        }

        wonderObserver = null;
        if (notice.ShowHelp)
        { wonderHelp = true; OpenEncyclopedia(null, new(EncyclopediaSubjectKind.Improvement, notice.Wonder + 39)); }
        else
        {
            Refresh();
        }
    }
    private void RefreshWonderMovies()
    {
        if (boundPlayer is null || !owner.Ready || owner.Stopped || presentation.SuppressWonders || pauseForControl
            || wonderObserver is not null && wonderObserver != boundPlayer.Identity)
        { ConcealWonderMovies(); return; }
        // A real choice or editor always takes priority. Preserve queued completion notices
        // until the real choice has finished; a seat boundary discards them explicitly.
        if (editor?.IsVisible == true || panel.View.Command?.Interaction is not null)
        { wonderMovie.Conceal(); wonderObserver = null; return; }
        if (wonderMovie.IsVisible || encyclopedia.IsVisible || advisors.IsVisible || throne.IsVisible || credits.IsVisible)
        {
            return;
        }

        while (presentation.TakeWonderMovie() is { } notice)
        {
            if (notice.Observer != boundPlayer.Identity.Observer.Value)
            {
                continue;
            }

            cityOpen = false;
            cityManagement.Close();
            wonderObserver = boundPlayer.Identity;
            wonderMovie.Open(notice, owner.ReadWonderMovie(notice.Wonder));
            break;
        }
    }
}
