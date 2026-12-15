using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Platform.Native;

/// <summary>Explicit native resource roles for standalone desktop packages.
/// Only fixed S04 effect names become logical lookup keys. A package path
/// never selects a filesystem location or authorizes a classic file read.</summary>
internal static class DesktopPackageMedia
{
    private const string Graphics = "openciv2.desktop.graphics.v1";
    private static readonly string[] Effects = Enum.GetValues<UnitSoundEffect>().Select(ClassicUnitSoundFile.FileName).ToArray();
    private static string Sound(string leaf) => "openciv2.desktop.sound." + leaf.ToLowerInvariant();
    private static string Lookup(string directory, string leaf) => directory.TrimEnd('/', '\\') + "\\SOUND\\" + leaf;

    internal static ClassicGameplayResources Install(ClassicGameplayResources initial, ResolvedPack? pack, ClassicArtwork? artwork = null)
    {
        if (artwork is not null)
        { initial = initial.WithArtwork(artwork); }
        if (pack is null)
        {
            return initial;
        }

        var resources = pack.Resources.ToDictionary(resource => resource.Id);
        var graphics = initial.Graphics;
        if (resources.TryGetValue(Graphics, out var image))
        {
            if (image.Kind != ResourceKind.Image)
            {
                throw new InvalidDataException("Expected an image archive for desktop graphics.");
            }

            graphics = ClassicAssetArchiveCodec.Decode(image.File.Bytes.ToArray());
        }
        var waves = initial.Waves.ToDictionary(wave => wave.Path);
        foreach (string leaf in Effects)
        {
            if (!resources.TryGetValue(Sound(leaf), out var sound))
            {
                continue;
            }

            if (sound.Kind != ResourceKind.Audio)
            {
                throw new InvalidDataException("Expected an audio resource for " + leaf);
            }

            // Keep even an invalid declaration authoritative. The player sees
            // the diagnostic in Game content and hears no substitute.
            if (sound.File.Bytes.Count > ClassicGameplayResourcesCodec.MaximumWaveBytes)
            { throw new InvalidDataException("Package sound is too large: " + leaf); }
            string path = Lookup(initial.ScenarioDirectory, leaf);
            waves[path] = new(path, sound.File.Bytes);
        }
        return new(initial.Working, initial.Context, initial.ScenarioDirectory, initial.MediaHome, initial.Text, new(waves.Values),
            graphics, initial.CouncilVideos, initial.WonderVideos, initial.HeraldVideos, initial.EndingVideos, initial.LaunchVideos, initial.Artwork, initial.Bases?.Prefer(Effects.Where(leaf => resources.ContainsKey(Sound(leaf)))));
    }

    internal static ContentArchive Capture(ContentArchive world, ClassicGameplayResources media)
    {
        var replacements = new Dictionary<string, (string Kind, string Leaf, OwnedList<byte> Bytes)>();
        if (media.Graphics.Families.Count != 0)
        { replacements.Add(Graphics, ("image", "graphics.oc2assets", new(ClassicAssetArchiveCodec.Encode(media.Graphics)))); }
        foreach (string leaf in Effects)
        {
            string path = Lookup(media.ScenarioDirectory, leaf);
            if (media.Waves.FirstOrDefault(w => w.Path == path)?.Bytes is not { } bytes)
            {
                continue;
            }

            _ = WaveAudio.Decode(bytes.ToArray());
            replacements.Add(Sound(leaf), ("audio", leaf, bytes));
        }
        if (replacements.Count == 0)
        {
            return world;
        }

        var pack = world.Load();
        var overlay = world.Packs[^1];
        var manifest = JsonNode.Parse(overlay.Manifest.Bytes.ToArray())!.AsObject();
        var files = overlay.Files.ToDictionary(file => (file.Directory, file.Path), file => file.Source);
        var rows = new JsonArray();
        void Add(string id, string kind, string path, ContentSource source)
        {
            if (files.TryGetValue(("", path), out var previous) && !previous.Bytes.Equals(source.Bytes))
            { throw new InvalidDataException("Package media path conflicts with another source: " + path); }
            files[("", path)] = source;
            rows.Add((JsonNode)new JsonObject { ["id"] = id, ["kind"] = kind, ["path"] = path, ["sha256"] = ContentIdentity.Sha256(source.Bytes.ToArray()) });
        }
        foreach (var resource in pack.Resources)
        {
            if (replacements.ContainsKey(resource.Id))
            {
                continue;
            }

            var file = resource.File;
            Add(resource.Id, resource.Kind.ToString().ToLowerInvariant(), file.Receipt.Path, new(file.Receipt.Identity, file.Bytes));
        }
        foreach (var (id, item) in replacements)
        {
            string path = "desktop/" + item.Leaf;
            while (files.ContainsKey(("", path)))
            {
                path = "export-" + path;
            }

            Add(id, item.Kind, path, new("export:" + id + "/" + ContentIdentity.Sha256(item.Bytes.ToArray()), item.Bytes));
        }
        manifest["resources"] = rows;
        string hash = ContentIdentity.Sha256(System.Text.Encoding.UTF8.GetBytes(manifest.ToJsonString()));
        manifest["id"] = "export.world." + hash;
        var selected = new MountedPack(new("export:media/" + hash, new(System.Text.Encoding.UTF8.GetBytes(manifest.ToJsonString()))),
            (scope, path) => files[(scope, path)]);
        return ContentArchive.Capture(selected, world.Packs.SkipLast(1).Select(parent => new MountedPack(parent.Manifest,
            (scope, path) => parent.Files.Single(file => file.Directory == scope && file.Path == path).Source)).ToArray(), world.Locale);
    }
}
