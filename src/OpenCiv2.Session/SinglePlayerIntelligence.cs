using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>P07 embassy preparation for actual retained V05/V06 intelligence visits.
/// The owning interaction caches the returned window until the decision is completed.</summary>
public sealed class SinglePlayerIntelligence(DiplomaticReports reports, Func<int, ParticipantId> recipient, Func<string> call, Action publish,
    Func<ForeignTextKind, ForeignTextValues, string>? text = null)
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
        InteractionSpec prompt = new(Text(report, text), owner, null, new([0])) { Options = new([new(0, ForeignText.Read(text, ForeignTextKind.Close, "Close"))]) };
        ForeignDisplay.Attach(prompt, null, report);
        return prompt;
    }

    /// <summary>Rendering accepts only an immutable prepared model, never live simulation.</summary>
    public static string Text(EmbassyReport report, Func<ForeignTextKind, ForeignTextValues, string>? reader = null)
    {
        string Read(ForeignTextKind kind, string stock, ForeignTextValues? values = null) => ForeignText.Read(reader, kind, stock, values);
        string None() => Read(ForeignTextKind.None, "None");
        var contact = report.Contact;
        string treaty = ForeignText.Treaty(reader, contact.Treaty), capital = report.Capital ?? None();
        List<string> lines = [Read(ForeignTextKind.IntelligenceHeading, $"Intelligence: {contact.Title} {contact.Leader} of the {contact.Name}",
                new(Title: contact.Title, Leader: contact.Leader, Name: contact.Name)),
            Read(ForeignTextKind.AttitudeTreaty, $"Attitude: {contact.Attitude}. Treaty: {treaty}.", new(Attitude: contact.Attitude, Treaty: treaty)),
            Read(ForeignTextKind.GovernmentCapitalGold, $"Government: {report.GovernmentName}. Capital: {capital}. Treasury: {report.Gold}.",
                new(Government: report.GovernmentName, Capital: capital, Number: ForeignText.Number(report.Gold)))];
        List<string> traits = [];
        if (report.Aggression is 1 or -1)
        { traits.Add(report.Aggression == 1 ? Read(ForeignTextKind.Aggressive, "Aggressive") : Read(ForeignTextKind.Peaceful, "Peaceful")); }
        if (report.CivilizationTrait is 1 or -1)
        { traits.Add(report.CivilizationTrait == 1 ? Read(ForeignTextKind.Civilized, "Civilized") : Read(ForeignTextKind.Militaristic, "Militaristic")); }
        if (report.Expansion is 1 or -1)
        { traits.Add(report.Expansion == 1 ? Read(ForeignTextKind.Expansionist, "Expansionist") : Read(ForeignTextKind.Perfectionist, "Perfectionist")); }
        if (traits.Count != 0)
        {
            string items = string.Join(", ", traits);
            lines.Add(Read(ForeignTextKind.Traits, "Traits: " + items + ".", new(Items: items)));
        }
        if (report.MilitaryCount is { } military)
        { lines.Add(Read(ForeignTextKind.Military, $"Military units: {military}.", new(Number: ForeignText.Number(military)))); }
        string research = report.ResearchName ?? None();
        lines.Add(Read(ForeignTextKind.Research, $"Research: {research}.", new(Name: research)));
        foreach (var relation in report.Relations)
        {
            string relationship = ForeignText.Treaty(reader, relation.Treaty);
            lines.Add(Read(ForeignTextKind.Relation, $"{relationship} with {relation.Title} {relation.Leader} of the {relation.Name}.",
                new(Treaty: relationship, Title: relation.Title, Leader: relation.Leader, Name: relation.Name)));
        }
        string cities = string.Join(", ", report.Cities.Select(city => CityName(city, reader)));
        lines.Add(Read(ForeignTextKind.Cities, "Cities: " + cities + ".", new(Items: cities)));
        string advances = string.Join(", ", report.Advances.Select(advance =>
        {
            string category = ForeignText.Category(reader, advance.Category), epoch = ForeignText.Epoch(reader, advance.Epoch);
            return Read(advance.UnknownToLocal ? ForeignTextKind.AdvanceUnknown : ForeignTextKind.AdvanceKnown,
                advance.Name + $" ({category}, {epoch}" + (advance.UnknownToLocal ? "; unknown to you)" : ")"),
                new(Name: advance.Name, Category: category, Epoch: epoch));
        }));
        lines.Add(Read(ForeignTextKind.Advances, "Advances: " + advances + ".", new(Items: advances)));
        string result = string.Join('\n', lines);
        return reader is null ? result : ForeignText.Bound(result);
    }

    internal static string CityName(IntelligenceCity city, Func<ForeignTextKind, ForeignTextValues, string>? reader)
    {
        string name = city.Capital ? ForeignText.Read(reader, ForeignTextKind.CapitalCity, city.Name + " (capital)", new(Name: city.Name)) : city.Name;
        return city.WonderProduction is { } wonder
            ? ForeignText.Read(reader, ForeignTextKind.BuildingWonder, $"{name} (building {wonder})", new(Name: name, Wonder: wonder)) : name;
    }
}
