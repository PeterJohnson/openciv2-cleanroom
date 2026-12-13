using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;

namespace OpenCiv2.Session;

public abstract partial class LocalGameplaySession
{
    public const string PrepareAdvisor = "advisor.prepare";
    private void RegisterAdvisorCommands(Func<int, bool, string>? formatCalendar, Func<OwnedList<string>>? wonderEras)
    {
        var reports = new AdvisorReports(runtime.World, runtime.Process.Rules, Gameplay.Economy,
            new CityWorking(runtime.World, runtime.Process.Rules.Definitions, Gameplay.Stacks), presentation.UnrestrictedReports, formatCalendar);
        string? Check(CommandActor actor, CommandRequest request) => PlayerAdmission(actor)
            ?? (!Enum.IsDefined((AdvisorKind)Number(request, "kind")) ? "advisor_not_available" : null);
        runtime.RegisterCommand(new(new(1, PrepareAdvisor,
            "Prepare advisor facts: 0 cities, 1 attitudes, 2 top cities, 3 military, 4 losses, 5 trade, 6 science, 7 wonders, 8 demographics, 9 casualty history.",
            AccessClass.Player, new([new("kind")]), new([new("kind")])),
            (actor, request, _) => new(Check(actor, request)), request => new Scoped(this,
                context => Check(context.Actor, request), context => Immediate(() =>
                {
                    var kind = (AdvisorKind)Number(request, "kind");
                    var report = reports.Prepare(context.Actor.Civilization.Value, kind);
                    if (report is WondersReport wonders && wonders.Wonders.Count != 0 && wonderEras is not null)
                    {
                        report = wonders with { EraTitles = wonderEras() };
                    }
                    var values = new OwnedList<NamedValue>([new("kind", new CommandValue.Integer((int)kind))]);
                    context.Effect("advisor.prepared", values);
                    runtime.PublishAdvisorReport(report);
                    return new(Result: values);
                }), true)));
    }
}
