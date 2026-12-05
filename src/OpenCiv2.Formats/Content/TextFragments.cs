using System.Text;
using OpenCiv2.Base;

namespace OpenCiv2.Formats.Content;

internal sealed record NativeTextFragment(string? Title, string Body);

/// <summary>Selected noninteractive message fragments. Each consumer supplies its
/// registered message IDs and admitted text parameters; unused payloads stay opaque.</summary>
internal sealed class NativeTextFragments
{
    private sealed record Run(string Value, bool Parameter);
    private sealed record Message(OwnedList<Run>? Title, OwnedList<Run> Body);
    private readonly Dictionary<string, Message> messages = new(StringComparer.Ordinal);

    public static ContentReader Catalog(ResolvedPack pack)
    {
        var document = pack.Localized["text"][pack.SelectedLocale];
        var root = new ContentReader(document.Read(), document.File.Receipt.Path);
        root.Members(["format", "locale", "labels", "messages", "helpTopics", "facts", "productionAdvice"], ["barbarianRansom"], extensions: true);
        root.At("format").Constant("openciv2-text/1");
        root.At("locale").Constant(pack.SelectedLocale);
        return root;
    }

    public NativeTextFragments(ContentReader root, IEnumerable<string> requiredIds, params string[] textParameters)
    {
        var required = requiredIds.ToHashSet(StringComparer.Ordinal);
        HashSet<string> ids = new(StringComparer.Ordinal);
        var rows = root.At("messages");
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
                if (!textParameters.Contains(name, StringComparer.Ordinal))
                {
                    parameters.Error("unknown fragment parameter");
                }

                parameters.At(name).Constant("text");
            }
            if (row.At("choices").ArraySize() != 0 || row.Has("inputs") && row.At("inputs").ArraySize() != 0)
            {
                row.Error("informational fragments cannot introduce choices or inputs");
            }

            if (row.Has("defaults"))
            {
                var defaults = row.At("defaults");
                defaults.Fields(["choice"]);
                if (defaults.At("choice").Value is not null)
                {
                    defaults.Error("informational fragments have no default choice");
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
                        string name = run.At("parameter").Text();
                        if (!parameters.Has(name))
                        {
                            run.Error("undeclared fragment parameter");
                        }

                        runs.Add(new(name, true));
                    }
                }
                return new(runs);
            }
            messages.Add(id, new(row.Has("title") ? ReadRuns(row.At("title")) : null, ReadRuns(row.At("body"))));
        }
        if (required.Any(id => !messages.ContainsKey(id)))
        {
            rows.Error("unresolved required message fragment");
        }
    }

    public NativeTextFragment Read(string id, Func<string, string> parameter)
    {
        string Render(OwnedList<Run> runs)
        {
            var result = new StringBuilder();
            foreach (var run in runs)
            {
                result.Append(run.Parameter ? parameter(run.Value) : run.Value);
            }

            return result.ToString();
        }
        var message = messages[id];
        return new(message.Title is null ? null : Render(message.Title), Render(message.Body));
    }
}
