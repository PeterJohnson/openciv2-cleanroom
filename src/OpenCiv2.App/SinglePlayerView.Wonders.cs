using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private readonly WonderMovieView wonderMovie;
    private ClientIdentity? wonderObserver;
    private bool wonderHelp;
    private void ChooseWonderMovie(SinglePlayerDesktopGame local)
    {
        var names = local.Game.PreviewWonderNames();
        if (names.Count == 0 || boundPlayer is not { } player)
        {
            return;
        }

        CloseOptions();
        var list = new ComboBox { ItemsSource = names, SelectedIndex = 0, MinWidth = 220 };
        AutomationProperties.SetName(list, "Wonder");
        var play = new Button { Content = "Play movie" };
        var cancel = new Button { Content = "Cancel" };
        AutomationProperties.SetAutomationId(play, "wonder.play");
        var art = new ContentControl();
        void Update()
        {
            int index = list.SelectedIndex;
            art.Content = index >= 0 ? new RuleIllustrationView(icons, new(RuleIllustrationKind.Building, 39 + index), names[index]) : null;
        }
        list.SelectionChanged += (_, _) => Update();
        Update();
        optionPanel.Children.Add(art);
        optionPanel.Children.Add(list);
        optionPanel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { play, cancel } });
        cancel.Click += (_, _) => { if (optionPanel.Children.Contains(list)) { CloseOptions(); } };
        play.Click += (_, _) =>
        {
            if (!optionPanel.Children.Contains(list) || boundPlayer != player || list.SelectedIndex < 0 ||
                local.Editor.Status is not { Available: true, Enabled: true })
            {
                return;
            }

            int index = list.SelectedIndex;
            CloseOptions();
            wonderObserver = player.Identity;
            wonderMovie.Open(new(player.Identity.Observer.Value, index, names[index], false), owner.ReadWonderMovie(index), preview: true);
            Refresh();
        };
        deskHeading.Text = "Choose a wonder movie";
        optionPanel.IsVisible = true;
        UpdateDesk();
        list.Focus();
    }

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
        { wonderHelp = true; OpenEncyclopedia(null, new(EncyclopediaSubjectKind.Improvement, notice.Wonder + 39), fallbackFacts: notice.Description); }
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
