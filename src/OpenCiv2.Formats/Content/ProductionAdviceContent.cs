using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Core.City;

namespace OpenCiv2.Formats.Content;

/// <summary>P06 native advice profile. Only referenced fragments are executable content;
/// recommendations are keyed by live display names with ordinal case-insensitive comparison.</summary>
public sealed class NativeProductionAdviceText : IProductionAdviceText
{
    private sealed record Run(string Value, bool Parameter);
    private sealed record Message(OwnedList<Run>? Title, OwnedList<Run> Body);
    private readonly Dictionary<string, Message> messages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> recommendations = new(StringComparer.OrdinalIgnoreCase);
    private readonly string military, domestic, wonder, fallback;
    public ResolvedFile Source { get; }
    public string Locale { get; }

    public NativeProductionAdviceText(ResolvedPack pack)
    {
        Locale = pack.SelectedLocale;
        var document = pack.Localized["text"][Locale];
        Source = document.File;
        var root = new ContentReader(document.Read(), Source.Receipt.Path);
        root.Fields(["format", "locale", "labels", "messages", "helpTopics", "facts", "productionAdvice"], extensions: true);
        root.At("format").Constant("openciv2-text/1");
        root.At("locale").Constant(Locale);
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
        var required = recommendations.Values.Concat([military, domestic, wonder, fallback]).ToHashSet(StringComparer.Ordinal);
        HashSet<string> ids = new(StringComparer.Ordinal);
        rows = root.At("messages");
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            string id = row.At("id").Id();
            if (!ids.Add(id))
            {
                row.Error("duplicate message identity");
            }

            if (!required.Contains(id))
            {
                continue;
            }

            row.Members(["id", "parameters", "body", "choices"], ["title", "inputs", "defaults"]);
            var parameters = row.At("parameters");
            foreach (string name in parameters.Object().Select(p => p.Key))
            {
                if (name != "name")
                {
                    parameters.Error("unknown production advice parameter");
                }

                parameters.At(name).Constant("text");
            }
            if (row.At("choices").ArraySize() != 0 || row.Has("inputs") && row.At("inputs").ArraySize() != 0)
            {
                row.Error("production advice fragments cannot introduce choices or inputs");
            }

            if (row.Has("defaults"))
            {
                var defaults = row.At("defaults");
                defaults.Fields(["choice"]);
                if (defaults.At("choice").Value is not null)
                {
                    defaults.Error("production advice has no default choice");
                }
            }
            OwnedList<Run> ReadRuns(ContentReader source)
            {
                List<Run> runs = [];
                for (int n = 0; n < source.ArraySize(); ++n)
                {
                    var run = source.Element(n);
                    if (run.Has("text"))
                    { run.Fields(["text"]); runs.Add(new(run.At("text").Text(false), false)); }
                    else
                    {
                        run.Fields(["parameter"]);
                        run.At("parameter").Constant("name");
                        if (!parameters.Has("name"))
                        {
                            run.Error("undeclared production advice parameter");
                        }

                        runs.Add(new("name", true));
                    }
                }
                return new(runs);
            }
            messages.Add(id, new(row.Has("title") ? ReadRuns(row.At("title")) : null, ReadRuns(row.At("body"))));
        }
        if (required.Any(id => !messages.ContainsKey(id)))
        {
            advice.Error("unresolved production advice message");
        }
    }

    public ProductionAdviceText Read(bool isMilitary, string productionName, bool isWonder)
    {
        ArgumentNullException.ThrowIfNull(productionName);
        var heading = messages[isMilitary ? military : domestic];
        var body = messages[!isMilitary && isWonder ? wonder : recommendations.GetValueOrDefault(productionName, fallback)];
        string Render(OwnedList<Run> runs)
        {
            var result = new StringBuilder();
            foreach (var run in runs)
            {
                result.Append(run.Parameter ? productionName : run.Value);
            }

            return result.ToString();
        }
        string first = Render(heading.Body), second = Render(body.Body);
        var title = body.Title ?? heading.Title;
        return new(title is null ? null : Render(title), first.Length == 0 ? second : second.Length == 0 ? first : first + "\n" + second);
    }
}
