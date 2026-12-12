using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Core;

namespace OpenCiv2.Formats.Content;

/// <summary>Offline S04 parameter drafts. Read subjects from the selected locale,
/// apply editor bounds, and publish a new rules resource without changing live play.</summary>
public static class ScenarioGlobalRules
{
    public sealed record Field(string Name, int Value, int Minimum, int Maximum, string? Help);

    public static OwnedList<Field> Read(ResolvedPack pack)
    {
        if (!pack.Scenarios.Any(s => s.RuleSource == ScenarioRuleSource.Package))
        { return new([]); }
        var cosmic = NativeRules.Load(pack).Input.Definitions.Cosmic;
        var editor = new CosmicRuleEditor(cosmic, cosmic);
        var text = pack.Localized["text"][pack.SelectedLocale];
        var topics = new ContentReader(text.Read(), text.File.Receipt.Path).At("helpTopics");
        var help = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < topics.ArraySize(); ++i)
        {
            var topic = topics.Element(i);
            var subject = topic.At("subject");
            if (!subject.Has("globalRule"))
            { continue; }
            string key = subject.At("globalRule").Text();
            if (!NativeRules.CosmicNames.Contains(key))
            { continue; }
            subject.Fields(["globalRule"]);
            topic.At("parameters").Fields([]);
            var body = topic.At("body");
            var value = new System.Text.StringBuilder();
            for (int n = 0; n < body.ArraySize(); ++n)
            {
                var run = body.Element(n);
                run.Fields(["text"]);
                value.Append(run.At("text").Text(false));
            }
            if (value.Length is 0 or > 65536 || !help.TryAdd(key, value.ToString()))
            { topic.Error("Expected one nonempty parameter description per global rule"); }
        }
        return new(CosmicConversion.Parameters.Select((parameter, i) =>
        {
            string name = NativeRules.CosmicNames[i];
            var row = editor.Read(parameter);
            return new Field(name, row.Value, row.Minimum, row.Maximum, help.GetValueOrDefault(name));
        }));
    }

    public static ContentArchive Apply(ContentArchive source, JsonObject changes)
    {
        if (changes.Count == 0)
        { return source; }
        var pack = source.Load();
        var fields = Read(pack);
        if (fields.Count == 0)
        { throw new InvalidDataException("Select package rules before editing global rules."); }
        var rules = pack.Components["rules"].Read().AsObject();
        foreach (var (key, node) in changes)
        {
            var field = fields.SingleOrDefault(row => row.Name == key)
                ?? throw new InvalidDataException($"Unknown global rule '{key}'. Use a key from the validated rules.");
            if (node is not JsonValue value || !value.TryGetValue<int>(out int number))
            { throw new InvalidDataException($"Enter a whole number for '{key}'."); }
            rules["globalRules"]![key] = Math.Clamp(number, field.Minimum, field.Maximum);
        }
        byte[] bytes = ContentJson.CanonicalBytes(rules);
        string digest = ContentIdentity.Sha256(bytes);
        var leaf = source.Packs[^1];
        var document = JsonNode.Parse(leaf.Manifest.Bytes.ToArray())!.AsObject();
        string path = "rules-" + digest + ".json";
        while (leaf.Files.Any(f => f.Path == path))
        { path = "new-" + path; }
        document["files"]!["rules"] = new JsonObject { ["path"] = path, ["sha256"] = digest };
        MountedPack Mount(ArchivedContentPack input) => new(input.Manifest, (scope, name) =>
            input.Files.Single(f => f.Directory == scope && f.Path == name).Source);
        var original = Mount(leaf);
        var result = ContentArchive.Capture(new(new("export:global-rules/" + digest, new(ContentJson.CanonicalBytes(document))),
            (scope, name) => scope.Length == 0 && name == path ? new("export:rules/" + digest, new(bytes)) : original.Files(scope, name)),
            source.Packs.SkipLast(1).Select(Mount).ToArray(), source.Locale);
        _ = NativeRules.Load(result.Load());
        return result;
    }
}
