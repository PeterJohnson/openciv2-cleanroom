using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats.Content;

/// <summary>A new starting-world overlay over exact captured content. No source paths are opened,
/// and script declarations are retained as data, never as consent or running task state.</summary>
public static class ScenarioPackageExport
{
    public static ContentArchive Create(ContentArchive source, string scenarioId, ReadOnlySpan<byte> world, NativeRuleEdits? edits = null, OwnedList<byte>? events = null)
    {
        var pack = source.Load();
        var selected = pack.Scenarios.SingleOrDefault(s => s.Id == scenarioId)
            ?? throw new InvalidDataException("Scenario is absent from the selected package");
        if (selected.RuleSource != ScenarioRuleSource.Package)
        { throw new NotSupportedException("Package export requires package-owned rules"); }
        _ = new ScenarioBriefingContent(pack, scenarioId);
        var stored = ClassicFiles.DecodeStoredSave(world);
        if (!StateConversion.ToLive(stored.Globals).Status.HasScenario || stored.Globals.Multiplayer != (short)GameMode.SinglePlayer || stored.Events is not null)
        { throw new InvalidDataException("Package export requires a single-player starting scenario without saved events"); }
        if (source.Packs.Count >= ContentArchive.MaximumPacks)
        { throw new InvalidDataException("The exported overlay exceeds the package chain limit"); }

        // The last explicit scenario list owns the effective rows. Copy its script descriptor
        // with the same resolver scope, including nested task sources; do not rediscover files.
        var owner = source.Packs.Last(p => JsonNode.Parse(p.Manifest.Bytes.ToArray())!.AsObject().ContainsKey("scenarios"));
        var declarations = JsonNode.Parse(owner.Manifest.Bytes.ToArray())!["scenarios"]!.DeepClone().AsArray();
        var declaration = declarations.Single(s => (string?)s!["id"] == scenarioId)!;
        string path = "current-world.SCN";
        var keys = owner.Files.Select(f => f.Path).ToHashSet(StringComparer.Ordinal);
        while (keys.Contains(path))
        { path = "export-" + path; }
        var bytes = new OwnedList<byte>(world.ToArray());
        string hash = ContentIdentity.Sha256(bytes.ToArray());
        declaration["world"] = new JsonObject { ["path"] = path, ["sha256"] = hash };
        var parent = pack.Manifests[^1].Pack;
        var manifest = new JsonObject
        {
            ["format"] = "openciv2-content-pack/1",
            ["id"] = "export.world." + ContentIdentity.Sha256(System.Text.Encoding.UTF8.GetBytes(parent.Sha256 + hash)),
            ["revision"] = 1,
            ["profile"] = pack.Profile,
            ["defaultLocale"] = pack.DefaultLocale,
            ["base"] = new JsonObject { ["id"] = parent.Id, ["revision"] = JsonNode.Parse(parent.Revision), ["sha256"] = parent.Sha256 },
            ["files"] = new JsonObject(),
            ["scenarios"] = declarations,
            ["provenance"] = new JsonObject
            {
                ["authors"] = new JsonArray("OpenCiv2 world export"),
                ["license"] = "Unspecified for the authored world; inherited content retains its recorded provenance.",
                ["notes"] = new JsonArray("New scenario start. Event consumption, task cursors, grants and random state are not continuation data.")
            }
        };
        var additions = new Dictionary<string, ContentSource> { [path] = new("export:world/" + hash, bytes) };
        JsonObject Add(string name, OwnedList<byte> data)
        {
            while (keys.Contains(name) || additions.ContainsKey(name))
            { name = "export-" + name; }
            string digest = ContentIdentity.Sha256(data.ToArray());
            additions.Add(name, new("export:" + name + "/" + digest, data));
            return new JsonObject { ["path"] = name, ["sha256"] = digest };
        }
        if (edits?.Rules is { } rules)
        { manifest["files"]!["rules"] = Add("current-rules.json", rules); }
        if (edits?.Compatibility is { } compatibility)
        { manifest["compatibility"] = Add("current-compatibility.json", compatibility); }
        if (events is not null)
        { manifest["files"]!["events"] = Add("current-events.json", events); }
        if (additions.Count > 1)
        { manifest["id"] = "export.world." + ContentIdentity.Sha256(ContentJson.CanonicalBytes(manifest)); }
        MountedPack Mount(ArchivedContentPack archived) => new(archived.Manifest, (directory, file) =>
            archived.Files.SingleOrDefault(f => f.Directory == directory && f.Path == file)?.Source
                ?? throw new ContentException("missing-source", file, "Required captured input is absent"));
        var scripts = Mount(owner);
        var overlay = new MountedPack(new("export:current-world/" + hash, new(ContentJson.CanonicalBytes(manifest))),
            (directory, file) => directory.Length == 0 && additions.TryGetValue(file, out var addition)
                ? addition : scripts.Files(directory, file));
        return ContentArchive.Capture(overlay, source.Packs.Select(Mount).ToArray(), source.Locale);
    }
}
