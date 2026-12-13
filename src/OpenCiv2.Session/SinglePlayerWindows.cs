using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;

namespace OpenCiv2.Session;

/// <summary>P06/P07 preparation for retained founding, capture, hut and espionage windows.
/// The owning operation calls once per visit and retains the immutable interaction.
/// These trusted callbacks run only on the serialized operation lane, never while painting.
/// The graph provider resolves the owning session's completed gameplay graph.</summary>
public sealed class SinglePlayerWindows(Func<OperationContext> current, Func<SinglePlayerGameplay> gameplay,
    Func<int, ParticipantId> recipient)
{
    public InteractionSpec Capture(CaptureCityVisit visit) => City(visit.Owner, visit.Owner, visit.City);
    public InteractionSpec Hut(HutCityVisit visit) => City(visit.Actor, visit.Actor, visit.City);
    public InteractionSpec Emissary(EmissaryIntelligence visit) => Intelligence().Emissary(visit);
    public InteractionSpec Espionage(CityEspionageVisit visit) => visit.Kind switch
    {
        CityEspionageVisitKind.Intelligence => Intelligence().Embassy(visit),
        CityEspionageVisitKind.City => City(visit.Actor, visit.Victim, visit.City),
        _ => throw new ArgumentOutOfRangeException(nameof(visit))
    };

    private SinglePlayerIntelligence Intelligence() => new(gameplay().Research.Reports, recipient,
        () => FormattableString.Invariant($"window/{current().Correlation.Session.Value}/{current().Correlation.Command.Value}/intelligence"),
        () => current().Publish(), current().ForeignText);

    private InteractionSpec City(int actor, int owner, CityTarget target)
    {
        return Visit(current(), gameplay(), recipient(actor), actor, owner, target);
    }

    internal static InteractionSpec Visit(OperationContext context, SinglePlayerGameplay game, ParticipantId seat, int actor, int owner, CityTarget target)
    {
        var cities = context.World.Entities.Cities;
        if (!cities.Live(target.Slot) || cities.At(target.Slot).Token != target.Token || cities.At(target.Slot).Owner.Value != owner)
        { throw new InvalidOperationException("The requested city is no longer available"); }
        var report = CityInformation.Prepare(context.World, context.Process.Rules.Definitions, game, target.Slot, actor);
        context.Publish();
        // Explicit investigation authorizes this private report, not map revelation or
        // publication in the ordinary owned-city query cache. Command authority is unchanged.
        return new("City: " + report.Name, seat, new CommandValue.City(target), new([0]))
        { CityReport = report, Options = new([new(0, "Close city")]) };
    }
}
