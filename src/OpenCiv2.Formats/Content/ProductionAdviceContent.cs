using OpenCiv2.Core.City;

namespace OpenCiv2.Formats.Content;

/// <summary>P06 native advice profile. Only referenced fragments are executable content;
/// recommendations are keyed by live display names with ordinal case-insensitive comparison.</summary>
public sealed class NativeProductionAdviceText : IProductionAdviceText
{
    private readonly NativeTextFragments messages;
    private readonly Dictionary<string, string> recommendations = new(StringComparer.OrdinalIgnoreCase);
    private readonly string military, domestic, wonder, fallback;
    public ResolvedFile Source { get; }
    public string Locale { get; }

    public NativeProductionAdviceText(ResolvedPack pack)
    {
        Locale = pack.SelectedLocale;
        var document = pack.Localized["text"][Locale];
        Source = document.File;
        var root = NativeTextFragments.Catalog(pack);
        var advice = root.At("productionAdvice");
        advice.Fields(["headings", "recommendations", "wonderMessage", "defaultMessage"]);
        var headings = advice.At("headings");
        headings.Fields(["military", "domestic"]);
        military = headings.At("military").Id();
        domestic = headings.At("domestic").Id();
        wonder = advice.At("wonderMessage").Id();
        fallback = advice.At("defaultMessage").Id();
        var rows = advice.At("recommendations");
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            row.Fields(["productionName", "message"]);
            if (!recommendations.TryAdd(row.At("productionName").Text(), row.At("message").Id()))
            {
                row.Error("ambiguous production advice name");
            }
        }
        messages = new(root, recommendations.Values.Concat([military, domestic, wonder, fallback]), "name");
    }

    public ProductionAdviceText Read(bool isMilitary, string productionName, bool isWonder)
    {
        ArgumentNullException.ThrowIfNull(productionName);
        var heading = messages.Read(isMilitary ? military : domestic, _ => productionName);
        var body = messages.Read(!isMilitary && isWonder ? wonder : recommendations.GetValueOrDefault(productionName, fallback), _ => productionName);
        string first = heading.Body, second = body.Body;
        return new(body.Title ?? heading.Title, first.Length == 0 ? second : second.Length == 0 ? first : first + "\n" + second);
    }
}
