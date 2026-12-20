using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private readonly AdvisorView advisors;
    private int networkAdvisorUpdates;
    private (ClientIdentity? Observer, AdvisorView.Bookmark Position)? returnToAdvisor;
    private AdvisorView.Bookmark? restoreReportRow;
    private (ClientIdentity? Observer, CommandId Id, AdvisorReport Report, AdvisorView.Bookmark Bookmark)? actionReturn;
    private bool searched;
    private CommandId? advisorCommand;
    private (CommandCorrelation Closing, Action Open)? pendingAdvisor;
    private static bool IsAdvisorCommand(string id) =>
        id is "advisors" or SinglePlayerSession.Council or SinglePlayerSession.Foreign;

    private bool CanSwitchAdvisor => pendingAdvisor is null && !encyclopedia.IsVisible &&
        (advisors.IsVisible && AdvisorAccess && advisorCommand is null && panel.View.SinglePlayer?.CanAct == true ||
         // A council invited during turn processing belongs to that turn.
         panel.View.SinglePlayer?.InputRequired == true && dialog.IsVisible && dialog.AdvisorCloseChoice is not null &&
         dialog.Model?.Identity.Interaction == panel.View.Command?.Interaction?.Id);

    private void ResumeAdvisorSwitch()
    {
        if (pendingAdvisor is not { } next)
        { return; }
        var command = panel.View.Command;
        if (command?.Correlation == next.Closing && command.Status == CommandStatus.Pending)
        { return; }
        pendingAdvisor = null;
        if (command?.Correlation == next.Closing && command.Status == CommandStatus.Completed)
        { next.Open(); }
    }
    private ClientIdentity? advisorObserver;
    private ulong? advisorRevision;
    private ulong? CurrentAdvisorRevision => panel.View.Map?.Revision ?? panel.View.Units?.Observation.Revision;

    private bool HoldInformationPump()
    {
        if ((wonderMovie.IsVisible || presentation.HasWonderMovie || wonderHelp && encyclopedia.IsVisible)
            && owner.Ready && !owner.Stopped && boundPlayer is not null
            && panel.View.Command?.Interaction is null && editor?.IsVisible != true && !pauseForControl)
        { return true; }
        if (credits.IsVisible && creditsRevision == CurrentAdvisorRevision && owner.Ready && !owner.Stopped)
        { return !owner.Busy; }
        if (throne.IsVisible && throne.Presentation?.Observer == panel.View.Identity
            && throneRevision == CurrentAdvisorRevision && owner.Ready && !owner.Stopped)
        { return !owner.Busy; }
        // Ordinary Civilopedia navigation also retains the input boundary. A
        // pending command or native timer can still dismiss the private book.
        if (encyclopedia.IsVisible && encyclopediaInteraction is null && owner.Ready && !owner.Stopped && boundPlayer is not null
            && encyclopediaObserver == panel.View.Identity && encyclopediaRevision == CurrentAdvisorRevision)
        { return !owner.Busy; }
        if (pendingAdvisor is { } next)
        {
            try
            { return boundPlayer?.Result(next.Closing.Command)?.Status.Terminal() == true; }
            catch (AccessException) { pendingAdvisor = null; return false; }
        }
        if (actionReturn is { } search && search.Observer == panel.View.Identity)
        {
            try
            { return boundPlayer?.Result(search.Id)?.Status.Terminal() == true; }
            catch (AccessException) { ConcealAdvisors(); return false; }
        }
        if (!advisors.IsVisible)
        { return false; }
        // Keep the report at its command boundary instead of immediately advancing
        // hotseat's input tail. Pending commands still run; the native deadline
        // independently conceals the panel and releases this presentation hold.
        try
        { return advisorCommand is { } id ? boundPlayer?.Result(id)?.Status.Terminal() == true : !owner.Busy; }
        catch (AccessException) { ConcealAdvisors(); return false; }
    }

    private void ConcealAdvisors()
    {
        networkAdvisorUpdates = 0;
        returnToAdvisor = null;
        restoreReportRow = null;
        actionReturn = null;
        pendingAdvisor = null;
        advisors.Conceal();
        advisorCommand = null;
        advisorObserver = null;
        advisorRevision = null;
    }
    private void CloseAdvisors()
    { ConcealAdvisors(); Refresh(); map.Focus(); }
    private bool AdvisorAccess => boundPlayer is not null && owner.Ready && !owner.Stopped && !pauseForControl
        && editor?.IsVisible != true && panel.View.Identity == advisorObserver && panel.View.Command?.Interaction is null;
    private void OpenAdvisor(AdvisorKind kind)
    {
        panel.Refresh();
        if (boundPlayer is null || !owner.Ready || owner.Stopped || pauseForControl || editor?.IsVisible == true
            || panel.View.Command?.Interaction is not null || panel.View.SinglePlayer?.CanAct != true || advisorCommand is not null)
        { RefreshAdvisors(); return; }
        cityOpen = false;
        cityManagement.Close();
        ConcealEncyclopedia();
        ConcealThrone();
        ConcealCredits();
        if (advisors.Report is MilitaryReport or MilitaryLossReport && kind is AdvisorKind.Military or AdvisorKind.MilitaryLosses)
        {
            restoreReportRow = advisors.SavePosition() with { Kind = kind };
        }
        if (kind != advisors.Kind)
        { networkAdvisorUpdates = 0; }
        advisors.Pending(kind);
        advisorObserver = panel.View.Identity;
        advisorRevision = null;
        if (panel.Submit(new(SinglePlayerSession.PrepareAdvisor, new([new("kind", new CommandValue.Integer((int)kind))]))))
        { advisorCommand = panel.View.Command!.Correlation.Command; cityDirty = true; CompleteAdvisor(); }
        else
        { advisors.Unavailable("Unable to prepare report: " + panel.View.Command?.Code); }
        Refresh();
    }
    private void ResumeAdvisorAction()
    {
        if (actionReturn is not { } saved)
        {
            return;
        }

        if (boundPlayer is null || !ReferenceEquals(boundPlayer, owner.Player) || panel.View.Identity != saved.Observer
            || pauseForControl || editor?.IsVisible == true || owner.Stopped || panel.View.Command is not { } command || command.Correlation.Command != saved.Id)
        { actionReturn = null; return; }
        searched |= command.Interaction is not null;
        if (!command.Status.Terminal())
        {
            return;
        }

        actionReturn = null;
        if (command.Status != CommandStatus.Completed || panel.View.SinglePlayer?.CanAct != true)
        {
            return;
        }
        // C07 and V03 goal browsing are informational. Reuse the originating snapshot without issuing
        // another city calculation or running custom maintenance hooks twice.
        advisorObserver = saved.Observer;
        advisorRevision = CurrentAdvisorRevision;
        advisors.Show(saved.Report);
        advisors.RestorePosition(saved.Bookmark);
        if (!searched && saved.Report is TradeAdvisorReport)
        {
            advisors.Explain("Supply search requires knowledge of Trade.");
        }
    }
    private void CompleteAdvisor()
    {
        if (advisorCommand is not { } id)
        { return; }
        if (!AdvisorAccess)
        { ConcealAdvisors(); return; }
        if (panel.View.Command is not { } result || result.Correlation.Command != id || !result.Status.Terminal())
        { return; }
        advisorCommand = null;
        if (result.Status != CommandStatus.Completed)
        { advisors.Unavailable("Unable to prepare report: " + result.Code); return; }
        try
        {
            var prepared = boundPlayer!.ObserveAdvisor(advisors.Kind);
            if (prepared is null)
            { advisors.Unavailable("The game has changed. Refresh to prepare a current report."); return; }
            advisors.Show(prepared.Report);
            if (restoreReportRow is { } bookmark)
            {
                restoreReportRow = null;
                advisors.RestorePosition(bookmark);
            }
            advisorRevision = CurrentAdvisorRevision;
        }
        catch (Exception error)
        { advisors.Unavailable("Unable to display report: " + error.Message); }
    }
    private void RefreshAdvisors()
    {
        if (!advisors.IsVisible)
        { return; }
        if (!AdvisorAccess)
        { ConcealAdvisors(); return; }
        if (advisors.Report is not null && advisorRevision != CurrentAdvisorRevision)
        { advisors.Unavailable("The game has changed. Refresh to prepare a current report."); }
        advisors.PreparationAvailable(advisorCommand is null && panel.View.SinglePlayer?.CanAct == true);
    }
    private void OpenAdvisorCity(CityTarget target)
    {
        panel.Refresh();
        RefreshAdvisors();
        if (advisors.Report is null || panel.View.SinglePlayer?.CanAct != true
            || panel.View.Cities?.Records.Any(c => c.Slot == target.Slot && c.Token == target.Token) != true)
        { return; }
        var origin = advisors.SavePosition(target);
        var observer = panel.View.Identity;
        presentation.SelectedCity = target;
        OpenCity();
        if (cityOpen && observer == panel.View.Identity)
        {
            returnToAdvisor = (observer, origin);
        }
    }
    private void LocateAdvisorCasualty(MapPoint position)
    {
        panel.Refresh();
        RefreshAdvisors();
        if (panel.View.SinglePlayer?.CanAct != true || advisors.Report is not CasualtyReport report
            || !report.Records.Any(row => row.Position == position))
        { return; }
        ConcealAdvisors();
        presentation.Cursor = position;
        map.Recenter(position);
        Refresh();
    }
    private void OpenAdvisorReference(EncyclopediaSubject subject)
    {
        panel.Refresh();
        RefreshAdvisors();
        if (panel.View.SinglePlayer?.CanAct != true || subject.Kind != EncyclopediaSubjectKind.Advance
            || advisors.Report is not ScienceAdvisorReport science || !science.Advances.Any(a => a.Advance == subject.Slot))
        { return; }
        OpenEncyclopedia(null, subject);
    }
    private void RunAdvisorAction(AdvisorView.ReportAction action)
    {
        panel.Refresh();
        RefreshAdvisors();
        if (panel.View.SinglePlayer?.CanAct != true)
        {
            return;
        }

        string? command = (action, advisors.Report) switch
        {
            (AdvisorView.ReportAction.ResearchGoals, ScienceAdvisorReport) => LocalGameplaySession.ResearchGoal,
            (AdvisorView.ReportAction.CommoditySearch, TradeAdvisorReport) => LocalGameplaySession.Commodities,
            _ => null
        };
        if (command is null)
        {
            return;
        }

        var report = advisors.Report;
        var position = advisors.SavePosition();
        ConcealAdvisors();
        if (report is null)
        { Submit(command); return; }
        if (panel.Submit(new(command, new([]))) && panel.View.Command is { } request)
        {
            actionReturn = (panel.View.Identity, request.Correlation.Command, report, position);
            searched = false;
        }
        Refresh();
    }
}
