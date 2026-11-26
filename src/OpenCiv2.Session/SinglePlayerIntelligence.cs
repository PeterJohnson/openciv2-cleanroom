using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>P07 embassy preparation for actual retained V05/V06 intelligence visits.
/// The owning interaction caches the returned window until the decision is completed.</summary>
public sealed class SinglePlayerIntelligence(DiplomaticReports reports, Func<int, ParticipantId> recipient, Func<string> call, Action publish)
{
    public InteractionSpec Emissary(EmissaryIntelligence visit) => Open(visit.Observer, visit.Counterpart);
    public InteractionSpec Embassy(CityEspionageVisit visit)
    {
        if (visit.Kind != CityEspionageVisitKind.Intelligence)
        { throw new ArgumentException("City investigation requires its own city view", nameof(visit)); }
        return Open(visit.Actor, visit.Victim);
    }
    private InteractionSpec Open(int actor, int target)
    {
        var owner = recipient(actor);
        var report = reports.PrepareEmbassy(actor, target, call());
        publish();
        return new(Text(report), owner, null, new([0])) { Options = new([new(0, "Close")]) };
    }

    /// <summary>Rendering accepts only an immutable prepared model, never live simulation.</summary>
    public static string Text(EmbassyReport report)
    {
        var contact = report.Contact;
        List<string> lines = [$"Intelligence: {contact.Title} {contact.Leader} of the {contact.Name}",
            $"Attitude: {contact.Attitude}. Treaty: {contact.Treaty}.",
            $"Government: {report.GovernmentName}. Capital: {report.Capital ?? "None"}. Treasury: {report.Gold}."];
        List<string> traits = [];
        if (report.Aggression is 1 or -1)
        { traits.Add(report.Aggression == 1 ? "Aggressive" : "Peaceful"); }
        if (report.CivilizationTrait is 1 or -1)
        { traits.Add(report.CivilizationTrait == 1 ? "Civilized" : "Militaristic"); }
        if (report.Expansion is 1 or -1)
        { traits.Add(report.Expansion == 1 ? "Expansionist" : "Perfectionist"); }
        if (traits.Count != 0)
        { lines.Add("Traits: " + string.Join(", ", traits) + "."); }
        if (report.MilitaryCount is { } military)
        { lines.Add($"Military units: {military}."); }
        lines.Add($"Research: {report.ResearchName ?? "None"}.");
        foreach (var relation in report.Relations)
        { lines.Add($"{relation.Treaty} with {relation.Title} {relation.Leader} of the {relation.Name}."); }
        lines.Add("Cities: " + string.Join(", ", report.Cities.Select(city => city.Name + (city.Capital ? " (capital)" : "")
            + (city.WonderProduction is { } wonder ? $" (building {wonder})" : ""))) + ".");
        lines.Add("Advances: " + string.Join(", ", report.Advances.Select(advance => advance.Name
            + $" ({advance.Category}, {advance.Epoch}" + (advance.UnknownToLocal ? "; unknown to you)" : ")"))) + ".");
        return string.Join('\n', lines);
    }
}
