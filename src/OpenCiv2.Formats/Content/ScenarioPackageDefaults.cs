using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Core.State;

namespace OpenCiv2.Formats.Content;

/// <summary>Change only declared starting values. Rebind the edited gameplay
/// from owned bytes so the existing resolver verifies hashes, types and hooks.</summary>
public static class ScenarioPackageDefaults
{
    public static JsonObject Values(ScenarioVariableSchema schema, OwnedList<ScenarioValue>? values = null)
    {
        var result = new JsonObject();
        for (int i = 0; i < schema.Definitions.Count; ++i)
        {
            var entry = schema.Definitions[i];
            var value = values?[i] ?? entry.Initial;
            result[entry.Id] = value.Boolean is { } flag ? JsonValue.Create(flag)
                : value.Integer is { } number ? JsonValue.Create(number) : JsonValue.Create(value.Text);
        }
        return result;
    }

    public static ContentArchive Apply(ContentArchive source, JsonObject changes)
    {
        if (changes.Count == 0)
        {
            return source;
        }

        var pack = source.Load();
        var bundle = pack.Gameplay.Bundle;
        if (bundle.Behaviors.Scenario is not { } schema || bundle.Archive is not { } archive)
        { throw new InvalidDataException("This package declares no scenario variables."); }
        var gameplay = JsonNode.Parse(archive.Manifest.ToArray())!.AsObject();
        var descriptor = gameplay["behaviors"]!.AsObject();
        string path = descriptor["path"]!.GetValue<string>();
        var files = archive.Resources.ToDictionary(r => r.Path, r => new ContentSource(r.Identity, r.Bytes));
        var behavior = JsonNode.Parse(files[path].Bytes.ToArray())!.AsObject();
        var declarations = behavior["scenario"]!["variables"]!.AsArray().ToDictionary(v => v!["id"]!.GetValue<string>());
        foreach (var (id, value) in changes)
        {
            if (!declarations.TryGetValue(id, out var declaration))
            { throw new InvalidDataException($"Unknown scenario variable '{id}'. Use an ID listed in the validated package."); }
            if (value is null)
            {
                throw new InvalidDataException($"Provide a value for '{id}'.");
            }

            declaration!["initial"] = value.DeepClone();
        }
        byte[] bytes = ContentJson.CanonicalBytes(behavior);
        string hash = ContentIdentity.Sha256(bytes);
        descriptor["sha256"] = hash;
        files[path] = new("export:behaviors/" + hash, new(bytes));
        byte[] manifest = ContentJson.CanonicalBytes(gameplay);
        string digest = ContentIdentity.Sha256(manifest);
        var leaf = source.Packs[^1];
        var document = JsonNode.Parse(leaf.Manifest.Bytes.ToArray())!.AsObject();
        string directory = "defaults-" + digest;
        while (leaf.Files.Any(f => f.Directory == directory || f.Path.StartsWith(directory + "/", StringComparison.Ordinal)))
        { directory = "new-" + directory; }
        string selected = directory + "/gameplay.json";
        document["gameplay"] = new JsonObject { ["path"] = selected, ["sha256"] = digest };
        MountedPack Mount(ArchivedContentPack input) => new(input.Manifest, (scope, name) =>
            input.Files.Single(f => f.Directory == scope && f.Path == name).Source);
        var old = Mount(leaf);
        var result = ContentArchive.Capture(new(new("export:defaults/" + digest, new(ContentJson.CanonicalBytes(document))),
            (scope, name) => scope == directory ? files[name] : scope.Length == 0 && name == selected
                ? new("export:gameplay/" + digest, new(manifest)) : old.Files(scope, name)),
            source.Packs.SkipLast(1).Select(Mount).ToArray(), source.Locale);
        var revised = result.Load().Gameplay.Bundle.Behaviors.Scenario!;
        foreach (var entry in revised.Definitions)
        {
            if (!schema.Definitions.Single(d => d.Id == entry.Id).Initial.SameType(entry.Initial))
            { throw new InvalidDataException($"Keep the declared type for '{entry.Id}'."); }
        }
        return result;
    }
}
