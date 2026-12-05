using System.Globalization;
using System.Text;
using OpenCiv2.Base;

namespace OpenCiv2.Formats.Content;

public sealed record NativeBriefingChoice(string Id, string Label);
public sealed record NativeBriefing(string Title, string Body, OwnedList<NativeBriefingChoice> Choices, string? DefaultChoice);

/// <summary>Selected S01 documents/text consumer. It validates briefing associations and
/// the selected message against the registered briefing signature, not the entire text surface.</summary>
public sealed class ScenarioBriefingContent
{
    private sealed record Run(string Value, bool Parameter);
    private readonly OwnedList<Run> title, body;
    private readonly OwnedList<(string Id, OwnedList<Run> Label)> choices;
    private readonly string? defaultChoice;
    public bool Authored { get; }
    public ResolvedFile DocumentsSource { get; }
    public ResolvedFile TextSource { get; }
    public string ScenarioId { get; }
    public string MessageId { get; }
    private readonly ResolvedPack pack;
    public string FormatCalendar(int year, bool monthly) => NativeCalendarText.Format(pack, year, monthly);

    public ScenarioBriefingContent(ResolvedPack pack, string scenario)
    {
        this.pack = pack;
        if (!pack.Scenarios.Any(s => s.Id == scenario))
        { throw new ContentException("unknown-reference", scenario, "scenario is not declared"); }
        ScenarioId = scenario;
        var documents = pack.Localized["documents"][pack.SelectedLocale];
        var text = pack.Localized["text"][pack.SelectedLocale];
        DocumentsSource = documents.File;
        TextSource = text.File;
        var doc = new ContentReader(documents.Read(), documents.File.Receipt.Path);
        doc.Fields(["format", "locale", "briefings", "credits"], extensions: true);
        doc.At("format").Constant("openciv2-documents/1");
        doc.At("locale").Constant(pack.SelectedLocale);
        _ = doc.At("credits").ArraySize();
        var rows = doc.At("briefings");
        HashSet<string> ids = new(StringComparer.Ordinal), scenarios = new(StringComparer.Ordinal);
        string? selected = null;
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            row.Fields(["id", "scenario", "message"]);
            string id = row.At("id").Id(), owner = row.At("scenario").Id(), message = row.At("message").Id();
            if (!ids.Add(id) || !scenarios.Add(owner))
            { row.Error("duplicate briefing identity or scenario association"); }
            if (!pack.Scenarios.Any(s => s.Id == owner))
            { row.Error("undeclared briefing scenario"); }
            if (owner == scenario)
            { selected = message; }
        }
        Authored = selected is not null;
        MessageId = selected ?? "scenario.loaded";
        var catalog = new ContentReader(text.Read(), text.File.Receipt.Path);
        catalog.Members(["format", "locale", "labels", "messages", "helpTopics", "facts", "productionAdvice"], ["barbarianRansom"], extensions: true);
        catalog.At("format").Constant("openciv2-text/1");
        catalog.At("locale").Constant(pack.SelectedLocale);
        var messages = catalog.At("messages");
        ids.Clear();
        ContentReader? chosen = null;
        for (int i = 0; i < messages.ArraySize(); ++i)
        {
            var row = messages.Element(i);
            string id = row.At("id").Id();
            if (!ids.Add(id))
            { row.Error("duplicate message identity"); }
            if (id == MessageId)
            { chosen = row; }
        }
        for (int i = 0; i < rows.ArraySize(); ++i)
        { if (!ids.Contains(rows.Element(i).At("message").Id())) { rows.Element(i).Error("unresolved briefing message"); } }
        if (chosen is null)
        { throw new ContentException("missing-message", MessageId, "required scenario briefing message is absent"); }
        var input = chosen;
        input.Members(["id", "parameters", "body", "choices"], ["title", "inputs", "defaults"]);
        var parameters = input.At("parameters");
        foreach (string name in parameters.Object().Select(p => p.Key))
        {
            string? type = name switch { "name" or "start" or "end" => "text", "technologyParadigm" => "integer", _ => null };
            if (type is null)
            { parameters.Error("unknown S01 briefing parameter"); }
            parameters.At(name).Constant(type!);
        }
        OwnedList<Run> Runs(ContentReader source)
        {
            List<Run> result = [];
            for (int i = 0; i < source.ArraySize(); ++i)
            {
                var run = source.Element(i);
                if (run.Has("text"))
                { run.Fields(["text"]); result.Add(new(run.At("text").Text(false), false)); }
                else
                {
                    run.Fields(["parameter"]);
                    string name = run.At("parameter").Text();
                    if (!parameters.Has(name))
                    { run.Error("undeclared text parameter"); }
                    result.Add(new(name, true));
                }
            }
            return new(result);
        }
        title = input.Has("title") ? Runs(input.At("title")) : new([]);
        body = Runs(input.At("body"));
        if (input.Has("inputs") && input.At("inputs").ArraySize() != 0)
        { input.Error("S01 briefing does not accept authored input fields"); }
        var options = input.At("choices");
        List<(string, OwnedList<Run>)> values = [];
        ids.Clear();
        for (int i = 0; i < options.ArraySize(); ++i)
        {
            var option = options.Element(i);
            option.Fields(["id", "label"]);
            string id = option.At("id").Id();
            if (id is not ("continue" or "reselect") || !ids.Add(id))
            { option.Error("invalid or duplicate S01 briefing choice"); }
            values.Add((id, Runs(option.At("label"))));
        }
        if (!ids.Contains("continue"))
        { options.Error("S01 briefing requires the continue choice"); }
        choices = new(values);
        if (input.Has("defaults"))
        {
            var defaults = input.At("defaults");
            defaults.Fields(["choice"]);
            defaultChoice = defaults.At("choice").Value is null ? null : defaults.At("choice").Id();
            if (defaultChoice is not null && !ids.Contains(defaultChoice))
            { defaults.Error("default choice is not declared"); }
        }
    }

    public NativeBriefing Render(string name, int technologyParadigm, string start, string end)
    {
        string Format(OwnedList<Run> runs)
        {
            var result = new StringBuilder();
            foreach (var run in runs)
            {
                result.Append(!run.Parameter ? run.Value : run.Value switch
                { "name" => name, "technologyParadigm" => technologyParadigm.ToString(CultureInfo.InvariantCulture), "start" => start, "end" => end, _ => throw new InvalidOperationException() });
            }
            return result.ToString();
        }
        return new(Format(title), Format(body), new(choices.Select(c => new NativeBriefingChoice(c.Id, Format(c.Label)))), defaultChoice);
    }
}
