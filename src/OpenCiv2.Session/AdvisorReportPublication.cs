using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal void PublishAdvisorReport(AdvisorReport report)
    {
        state.RequireActive();
        if (!state.Advancing)
        { throw new InvalidOperationException("Advisor preparation requires the command lane"); }
        var actor = report.Heading.Actor;
        state.AdvisorReports[(actor, report.Kind)] = new(new(state.Identity, state.Session, state.Revision, actor), report);
    }
    private sealed partial class PlayerClient
    {
        public PreparedAdvisorReport? ObserveAdvisor(AdvisorKind kind)
        {
            var (current, grant) = Checked();
            return current.AdvisorReports.GetValueOrDefault((grant.Identity.Observer, kind));
        }
    }
}
