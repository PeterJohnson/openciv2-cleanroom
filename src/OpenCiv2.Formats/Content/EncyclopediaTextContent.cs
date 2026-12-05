using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats.Content;

public abstract record EncyclopediaTextValue
{
    public sealed record Text(string Value) : EncyclopediaTextValue;
    public sealed record Integer(int Value) : EncyclopediaTextValue;
}

/// <summary>Retained selected-locale sources. Construction does not validate or render
/// unrelated native operations. Load explicitly admits the complete P08 text profile.</summary>
public sealed class NativeEncyclopediaTextSource(ResolvedPack pack)
{
    private readonly ResolvedDocument text = pack.Localized["text"][pack.SelectedLocale];
    private readonly ResolvedDocument? compatibility = pack.Compatibility;
    private readonly string locale = pack.SelectedLocale, profile = pack.Profile;
    public ResolvedFile TextSource => text.File;
    public ResolvedFile? CompatibilitySource => compatibility?.File;

    public NativeEncyclopediaText Load(RuleDefinitions rules)
    {
        var root = new ContentReader(text.Read(), text.File.Receipt.Path);
        root.Members(["format", "locale", "labels", "messages", "helpTopics", "facts", "productionAdvice"], ["barbarianRansom"], extensions: true);
        root.At("format").Constant("openciv2-text/1");
        root.At("locale").Constant(locale);
        var collections = new Dictionary<string, Dictionary<string, ContentReader>>(StringComparer.Ordinal);
        foreach (var (kind, field) in new[] { ("label", "labels"), ("message", "messages"), ("help", "helpTopics"), ("fact", "facts") })
        {
            var rows = root.At(field);
            var entries = new Dictionary<string, ContentReader>(StringComparer.Ordinal);
            for (int i = 0; i < rows.ArraySize(); ++i)
            {
                var row = rows.Element(i);
                if (!entries.TryAdd(row.At("id").Id(), row))
                { row.Error("duplicate text identity"); }
            }
            collections.Add(kind, entries);
        }
        var mappings = new Dictionary<(string, string, int?), (string Kind, string Id)>();
        if (compatibility is not null)
        {
            var compat = new ContentReader(compatibility.Read(), compatibility.File.Receipt.Path);
            compat.Fields(["format", "profile", "encoding", "ruleSlots", "textLookups", "scenarioFiles", "scenarioResources", "retainedUnitFlags"], extensions: true);
            compat.At("format").Constant("openciv2-classic-compatibility/1");
            compat.At("profile").Constant(profile);
            compat.At("encoding").Constant("windows-1252");
            var locales = compat.At("textLookups");
            if (locales.Has(locale))
            {
                var rows = locales.At(locale);
                for (int i = 0; i < rows.ArraySize(); ++i)
                {
                    var row = rows.Element(i);
                    row.Fields(["source", "target"]);
                    var source = row.At("source");
                    source.Members(["resource", "section"], ["index"]);
                    string resource = source.At("resource").Text(), section = source.At("section").Text();
                    if (resource.Length == 0 || resource[0] is < 'A' or > 'Z'
                        || resource.Any(c => c is not (>= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-')))
                    { source.Error("invalid uppercase resource stem"); }
                    int? index = source.Has("index") ? source.At("index").Integer(0) : null;
                    var target = row.At("target");
                    target.Fields(["kind", "id"]);
                    string kind = target.At("kind").Text(), id = target.At("id").Id();
                    if (!collections.TryGetValue(kind, out var collection) || !collection.ContainsKey(id))
                    { target.Error("unresolved native text target"); }
                    if (!mappings.TryAdd((resource, Ascii(section), index), (kind, id)))
                    { source.Error("duplicate classic text address"); }
                }
            }
        }
        var facts = new Dictionary<string, NativeEncyclopediaText.Fact>(StringComparer.Ordinal);
        List<KeyValuePair<int, string>> labels = [];
        foreach (var binding in EncyclopediaTextProfile.Bindings(rules))
        {
            var target = mappings.GetValueOrDefault((binding.Resource, Ascii(binding.Section), binding.Index), (binding.Kind, binding.Id));
            if (target.Kind != binding.Kind)
            { throw new ContentException("invalid-content", binding.Id, "encyclopedia text mapping has the wrong target kind"); }
            if (!collections[target.Kind].TryGetValue(target.Id, out var row))
            { throw new ContentException("missing-encyclopedia-text", target.Id, "required P08 text is absent in the selected locale"); }
            if (binding.Label is { } slot)
            {
                row.Fields(["id", "text"]);
                labels.Add(new(slot, row.At("text").Text(false)));
            }
            else
            {
                row.Fields(["id", "parameters", "body"]);
                var parameters = row.At("parameters");
                var types = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var entry in parameters.Object())
                {
                    var signature = binding.Parameters.FirstOrDefault(p => p.Name == entry.Key);
                    if (signature is null)
                    { parameters.Error("unknown encyclopedia fact parameter"); }
                    parameters.At(entry.Key).Constant(signature!.Type);
                    types.Add(entry.Key, signature.Type);
                }
                var body = row.At("body");
                List<NativeEncyclopediaText.Run> runs = [];
                for (int i = 0; i < body.ArraySize(); ++i)
                {
                    var run = body.Element(i);
                    if (run.Has("text"))
                    { run.Fields(["text"]); runs.Add(new(run.At("text").Text(false), false)); }
                    else
                    {
                        run.Fields(["parameter"]);
                        string name = run.At("parameter").Text();
                        if (!types.ContainsKey(name))
                        { run.Error("undeclared encyclopedia fact parameter"); }
                        runs.Add(new(name, true));
                    }
                }
                if (!facts.TryAdd(binding.Id, new(new(runs), binding.Parameters)))
                { row.Error("duplicate semantic encyclopedia fact binding"); }
            }
        }
        return new(new(labels), facts, TextSource, CompatibilitySource);
    }
    private static string Ascii(string value) => new(value.Select(c => c is >= 'a' and <= 'z' ? (char)(c - 32) : c).ToArray());
}

public sealed class NativeEncyclopediaText
{
    internal sealed record Run(string Value, bool Parameter);
    internal sealed record Fact(OwnedList<Run> Runs, OwnedList<EncyclopediaTextParameter> Signature);
    private readonly FrozenDictionary<string, Fact> facts;
    public OwnedList<KeyValuePair<int, string>> Labels { get; }
    public ResolvedFile TextSource { get; }
    public ResolvedFile? CompatibilitySource { get; }
    internal NativeEncyclopediaText(OwnedList<KeyValuePair<int, string>> labels, Dictionary<string, Fact> facts,
        ResolvedFile text, ResolvedFile? compatibility)
    { Labels = labels; this.facts = facts.ToFrozenDictionary(StringComparer.Ordinal); TextSource = text; CompatibilitySource = compatibility; }
    private string Render(string id, OwnedList<EncyclopediaTextValue>? arguments = null)
    {
        var fact = facts[id];
        arguments ??= new([]);
        if (arguments.Count != fact.Signature.Count)
        { throw new ArgumentException("Incorrect encyclopedia fact argument count", nameof(arguments)); }
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < arguments.Count; ++i)
        {
            var field = fact.Signature[i];
            values.Add(field.Name, (field.Type, arguments[i]) switch
            {
                ("text", EncyclopediaTextValue.Text value) => value.Value,
                ("integer", EncyclopediaTextValue.Integer value) => value.Value.ToString(CultureInfo.InvariantCulture),
                _ => throw new ArgumentException("Incorrect encyclopedia fact argument type", nameof(arguments))
            });
        }
        var output = new StringBuilder();
        foreach (var run in fact.Runs)
        { output.Append(run.Parameter ? values[run.Value] : run.Value); }
        return output.ToString();
    }
    public string ImprovementFacts(RuleDefinitions rules, int item) => Render(EncyclopediaTextProfile.Improvement(rules, item));
    public OwnedList<string> UnitFacts(UnitAbilities abilities)
    {
        uint flags = StateConversion.EncodeUnitAbilities(abilities);
        return new(Enumerable.Range(0, 15).Where(i => (flags & (1U << i)) != 0).Select(i => Render(EncyclopediaTextProfile.Unit(i))));
    }
    public OwnedList<string> AdvanceFacts(RuleDefinitions rules, int advance, bool standard)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(advance);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(advance, RuleLimits.Advances);
        if (!standard)
        { return new([]); }
        List<string> result = [];
        if (advance is 54 or 15 or 31 or 71 or 21)
        { result.Add(Render(EncyclopediaTextProfile.Advance(rules, 0))); }
        for (int i = 0; i < EncyclopediaTextProfile.AdvanceSlots.Count; ++i)
        { if (EncyclopediaTextProfile.AdvanceSlots[i] == advance) { result.Add(Render(EncyclopediaTextProfile.Advance(rules, i + 1))); } }
        return new(result);
    }
    public string ExpirationPrefix => Render(EncyclopediaTextProfile.Expiration);
    public string ResourceComparison(int label, OwnedList<EncyclopediaTextValue> arguments) => Render(EncyclopediaTextProfile.Resource(label), arguments);
}
