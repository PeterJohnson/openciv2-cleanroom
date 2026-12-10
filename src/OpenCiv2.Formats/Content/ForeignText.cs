namespace OpenCiv2.Formats.Content;

public enum ForeignTextKind
{
    Heading, IntelligenceOption, AttitudeOption, ContactOption, RefreshForeign, Close,
    Power, Reputation, NoContacts, ContactRow, Treasury, NoEmbassy,
    Military, Unavailable, NoIntelligence, BackForeign, RefreshIntelligence, BrowseAdvances,
    Current, AttitudePrompt, BackIntelligence, KnownAdvances, BackAdvances, NegotiationDenied,
    IntelligenceHeading, AttitudeTreaty, GovernmentCapitalGold, None, Traits, Aggressive,
    Peaceful, Civilized, Militaristic, Expansionist, Perfectionist, Research,
    Relation, Cities, CapitalCity, BuildingWonder, Advances, AdvanceKnown,
    AdvanceUnknown, TreatyNone, TreatyWar, TreatyAlliance, TreatyPeace, TreatyCeasefire,
    CategoryMilitary, CategoryEconomic, CategorySocial, CategoryAcademic, CategoryApplied, EpochAncient,
    EpochRenaissance, EpochIndustrial, EpochModern
}
public sealed record ForeignTextValues(string? Name = null, string? Number = null, string? Title = null,
    string? Leader = null, string? Attitude = null, string? Treaty = null, string? Government = null,
    string? Capital = null, string? Items = null, string? Wonder = null, string? Category = null, string? Epoch = null);

/// <summary>P07 selected private report fragments. The caller owns appraisal, disclosure and reply identities.</summary>
public sealed class NativeForeignText(ResolvedPack pack)
{
    public const int MaximumCharacters = 65_536;
    private readonly Dictionary<ForeignTextKind, NativeTextFragments> prepared = [];
    public string Read(ForeignTextKind kind, ForeignTextValues values)
    {
        (string suffix, string[] parameters) = kind switch
        {
            ForeignTextKind.Heading => ("heading", new string[] { }),
            ForeignTextKind.IntelligenceOption => ("intelligence-option", new string[] { "name" }),
            ForeignTextKind.AttitudeOption => ("attitude-option", new string[] { "name" }),
            ForeignTextKind.ContactOption => ("contact-option", new string[] { "name" }),
            ForeignTextKind.RefreshForeign => ("refresh-foreign", new string[] { }),
            ForeignTextKind.Close => ("close", new string[] { }),
            ForeignTextKind.Power => ("power", new string[] { "number" }),
            ForeignTextKind.Reputation => ("reputation", new string[] { "number" }),
            ForeignTextKind.NoContacts => ("no-contacts", new string[] { }),
            ForeignTextKind.ContactRow => ("contact-row", new string[] { "title", "leader", "name", "attitude", "treaty" }),
            ForeignTextKind.Treasury => ("treasury", new string[] { "number" }),
            ForeignTextKind.NoEmbassy => ("no-embassy", new string[] { }),
            ForeignTextKind.Military => ("military", new string[] { "number" }),
            ForeignTextKind.Unavailable => ("unavailable", new string[] { }),
            ForeignTextKind.NoIntelligence => ("no-intelligence", new string[] { }),
            ForeignTextKind.BackForeign => ("back-foreign", new string[] { }),
            ForeignTextKind.RefreshIntelligence => ("refresh-intelligence", new string[] { }),
            ForeignTextKind.BrowseAdvances => ("browse-advances", new string[] { }),
            ForeignTextKind.Current => ("current", new string[] { "name" }),
            ForeignTextKind.AttitudePrompt => ("attitude-prompt", new string[] { "title", "leader", "name" }),
            ForeignTextKind.BackIntelligence => ("back-intelligence", new string[] { }),
            ForeignTextKind.KnownAdvances => ("known-advances", new string[] { "name" }),
            ForeignTextKind.BackAdvances => ("back-advances", new string[] { }),
            ForeignTextKind.NegotiationDenied => ("negotiation-denied", new string[] { }),
            ForeignTextKind.IntelligenceHeading => ("intelligence-heading", new string[] { "title", "leader", "name" }),
            ForeignTextKind.AttitudeTreaty => ("attitude-treaty", new string[] { "attitude", "treaty" }),
            ForeignTextKind.GovernmentCapitalGold => ("government-capital-gold", new string[] { "government", "capital", "number" }),
            ForeignTextKind.None => ("none", new string[] { }),
            ForeignTextKind.Traits => ("traits", new string[] { "items" }),
            ForeignTextKind.Aggressive => ("aggressive", new string[] { }),
            ForeignTextKind.Peaceful => ("peaceful", new string[] { }),
            ForeignTextKind.Civilized => ("civilized", new string[] { }),
            ForeignTextKind.Militaristic => ("militaristic", new string[] { }),
            ForeignTextKind.Expansionist => ("expansionist", new string[] { }),
            ForeignTextKind.Perfectionist => ("perfectionist", new string[] { }),
            ForeignTextKind.Research => ("research", new string[] { "name" }),
            ForeignTextKind.Relation => ("relation", new string[] { "treaty", "title", "leader", "name" }),
            ForeignTextKind.Cities => ("cities", new string[] { "items" }),
            ForeignTextKind.CapitalCity => ("capital-city", new string[] { "name" }),
            ForeignTextKind.BuildingWonder => ("building-wonder", new string[] { "name", "wonder" }),
            ForeignTextKind.Advances => ("advances", new string[] { "items" }),
            ForeignTextKind.AdvanceKnown => ("advance-known", new string[] { "name", "category", "epoch" }),
            ForeignTextKind.AdvanceUnknown => ("advance-unknown", new string[] { "name", "category", "epoch" }),
            ForeignTextKind.TreatyNone => ("treaty-none", new string[] { }),
            ForeignTextKind.TreatyWar => ("treaty-war", new string[] { }),
            ForeignTextKind.TreatyAlliance => ("treaty-alliance", new string[] { }),
            ForeignTextKind.TreatyPeace => ("treaty-peace", new string[] { }),
            ForeignTextKind.TreatyCeasefire => ("treaty-ceasefire", new string[] { }),
            ForeignTextKind.CategoryMilitary => ("category-military", new string[] { }),
            ForeignTextKind.CategoryEconomic => ("category-economic", new string[] { }),
            ForeignTextKind.CategorySocial => ("category-social", new string[] { }),
            ForeignTextKind.CategoryAcademic => ("category-academic", new string[] { }),
            ForeignTextKind.CategoryApplied => ("category-applied", new string[] { }),
            ForeignTextKind.EpochAncient => ("epoch-ancient", new string[] { }),
            ForeignTextKind.EpochRenaissance => ("epoch-renaissance", new string[] { }),
            ForeignTextKind.EpochIndustrial => ("epoch-industrial", new string[] { }),
            ForeignTextKind.EpochModern => ("epoch-modern", new string[] { }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string id = "foreign-report." + suffix;
        if (!prepared.TryGetValue(kind, out var fragments))
        {
            fragments = new(NativeTextFragments.Catalog(pack), [id], parameters);
            prepared.Add(kind, fragments);
        }
        var message = fragments.Read(id, name => (name switch
        {
            "name" => values.Name,
            "number" => values.Number,
            "title" => values.Title,
            "leader" => values.Leader,
            "attitude" => values.Attitude,
            "treaty" => values.Treaty,
            "government" => values.Government,
            "capital" => values.Capital,
            "items" => values.Items,
            "wonder" => values.Wonder,
            "category" => values.Category,
            "epoch" => values.Epoch,
            _ => null
        }) ?? throw new InvalidDataException("Foreign report parameter is unavailable: " + name));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
        { NativeTextFragments.Catalog(pack).Error("foreign report text must be nonblank and within the supported message bound"); }
        return text;
    }
}
