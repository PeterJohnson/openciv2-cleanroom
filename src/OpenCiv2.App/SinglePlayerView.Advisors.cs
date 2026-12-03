using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class SinglePlayerView
{
    private readonly AdvisorView advisors;
    private CommandId? advisorCommand;
    private ClientIdentity? advisorObserver;
    private ulong? advisorRevision;
    private ulong? CurrentAdvisorRevision => panel.View.Map?.Revision ?? panel.View.Units?.Observation.Revision;

    private bool HoldAdvisorPump()
    {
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
        advisors.Conceal();
        advisorCommand = null;
        advisorObserver = null;
        advisorRevision = null;
    }
    private void CloseAdvisors()
    { ConcealAdvisors(); Refresh(); controls["advisors"].Focus(); }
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
        advisors.Pending(kind);
        advisorObserver = panel.View.Identity;
        advisorRevision = null;
        if (panel.Submit(new(SinglePlayerSession.PrepareAdvisor, new([new("kind", new CommandValue.Integer((int)kind))]))))
        { advisorCommand = panel.View.Command!.Correlation.Command; cityDirty = true; CompleteAdvisor(); }
        else
        { advisors.Unavailable("Unable to prepare report: " + panel.View.Command?.Code); }
        Refresh();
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
            // Names are current owned rule data. No authored text or calculation is read while drawing.
            var rules = prepared.Report is TopCitiesReport ? owner.PrepareEncyclopedia()?.Rules : null;
            var wonderNames = rules is null ? Array.Empty<string>()
                : Enumerable.Range(39, 28).Select(i => RuleText.Display(rules.Improvements[i].Identity.Name)).ToArray();
            advisors.Show(prepared.Report, wonderNames);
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
        presentation.SelectedCity = target;
        OpenCity();
    }
}
