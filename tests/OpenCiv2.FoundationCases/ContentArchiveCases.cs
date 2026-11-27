using System.Security.Cryptography;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // M5 content persistence: independently authored mounted inputs; no executable authority.
    private static void PackArchiveSelection()
    {
        var root = new PackInput();
        foreach (string component in ContentPacks.LocalizedComponents)
        { root.Document(component, "fr", component + ".fr.json", "French"); }
        var leaf = new PackInput("authored.leaf", false);
        leaf.Document("events", "", "events.json", "selected events");
        leaf.Parent(root);
        var ignored = new PackInput("authored.unused");
        var archive = ContentArchive.Capture(leaf.Mount(), [root.Mount(), ignored.Mount()], "fr");
        Equal(2, archive.Packs.Count); Equal("fr", archive.Locale);
        Equal(0, ignored.Reads.Count); Equal(false, root.Reads.Contains("events.json"));
        Equal(1, leaf.Reads.Count);
        var before = archive.Load();
        root.Files.Clear(); leaf.Files.Clear(); ignored.Files.Clear();
        var bytes = ContentArchiveCodec.Encode(archive);
        var restored = ContentArchiveCodec.Decode(bytes);
        Equal(archive, restored); BytesEqual(bytes, ContentArchiveCodec.Encode(restored));
        var after = restored.Load();
        Equal(before.Manifests, after.Manifests); Equal("fr", after.SelectedLocale);
        Equal("selected events", Marker(after.Components["events"]));
        foreach (string component in ContentPacks.LocalizedComponents)
        { Equal("French", Marker(after.Localized[component][after.SelectedLocale])); }
        Equal(before.Gameplay.Bundle, after.Gameplay.Bundle);
        var fallback = ContentArchive.Capture(new PackInput().Mount(), requestedLocale: "absent");
        Equal("en", fallback.Locale); Equal("en", fallback.Load().SelectedLocale);
    }

    private static void PackArchiveGameplayAndEvents()
    {
        var root = new PackInput(); var bundle = new BundleInput();
        bundle.Custom(); bundle.Edit("combat", d => d["antiAirMultipliers"]!["ordinaryAircraft"] = 7);
        foreach (var (path, bytes) in bundle.Files) { root.Files["variant/" + path] = bytes; }
        root.Manifest["gameplay"] = root.Source("variant/gameplay.json", bundle.Manifest.ToJsonString());
        var events = new JsonObject
        {
            ["format"] = "openciv2-events/1",
            ["events"] = new JsonArray(
            NativeEventRow("""{"type":"scenarioLoaded"}""", """{"playSound":{"sound":"sound.authored"},"showText":{"lines":["Restored event"]}}""", true))
        };
        root.Manifest["files"]!["events"] = root.Source("events.json", events.ToJsonString());
        var sound = root.Source("voice.wav", [0, 1, 2, 255]); sound["id"] = "sound.authored"; sound["kind"] = "audio";
        root.Manifest["resources"] = new JsonArray(sound);
        root.Manifest["scenarios"] = new JsonArray(new JsonObject { ["id"] = "scenario.authored", ["world"] = root.Source("world.scn", [4, 5, 6]) });
        var archive = ContentArchive.Capture(root.Mount());
        Equal(6, archive.Packs[0].Files.Count(f => f.Directory == "variant"));
        root.Files.Clear();
        var loaded = ContentArchiveCodec.Decode(ContentArchiveCodec.Encode(archive)).Load();
        Equal(7, loaded.Gameplay.Bundle.Values.Combat.OrdinaryAircraftMultiplier);
        ContentError("classic-values-required", () => archive.Load(requireClassic: true));
        Equal(loaded.Gameplay.Bundle, loaded.Gameplay.Bundle.Archive!.Load());
        var catalog = NativeEventContent.Load(loaded, NativeEventRules(), new(Enumerable.Range(0, 8).Select(i => "Civ" + i)));
        Equal("Restored event", catalog.Inputs[0].Strings[4]); Equal(true, catalog.Inputs[0].Values.Actions.JustOnce);
        Equal(loaded.Manifests[0].Pack, catalog.Events[0].Sound!.File.Owner);
        BytesEqual([0, 1, 2, 255], catalog.Events[0].Sound!.File.Bytes);
        BytesEqual([4, 5, 6], loaded.Scenarios[0].World!.Bytes);
    }

    private static void PackArchiveAdmission()
    {
        var archive = ContentArchive.Capture(new PackInput().Mount()); var pack = archive.Packs[0];
        ContentArchive WithFiles(IEnumerable<ArchivedContentFile> files) => archive with { Packs = new([pack with { Files = new(files) }]) };
        ContentError("duplicate-source", () => WithFiles(pack.Files.Append(pack.Files[0])).Load());
        ContentError("unused-source", () => WithFiles(pack.Files.Append(new("", "extra.bin", new("extra", new([1]))))).Load());
        ContentError("source-error", () => WithFiles(pack.Files.Skip(1)).Load());
        ContentError("invalid-path", () => WithFiles(pack.Files.Select((f, i) => i == 0 ? f with { Directory = "../outside" } : f)).Load());
        ContentError("hash-mismatch", () => WithFiles(pack.Files.Select((f, i) => i == 0
            ? f with { Source = f.Source with { Bytes = new([1, 2]) } } : f)).Load());
        ContentError("unused-source", () => (archive with { Locale = "missing" }).Load());
        ContentError("duplicate-source", () => (archive with { Packs = new([pack, pack]) }).Load());
        var other = ContentArchive.Capture(new PackInput("unselected.root").Mount());
        ContentError("unused-source", () => (archive with { Packs = new([other.Packs[0], pack]) }).Load());
        ContentError("resource-limit", () => (archive with { Packs = new([]) }).Load());
        ContentError("resource-limit", () => WithFiles(Enumerable.Range(0, ContentArchive.MaximumFiles + 1)
            .Select(i => new ArchivedContentFile("", "input" + i, new("input" + i, new([]))))).Load());
    }

    private static void PackArchiveDeclaredScripts()
    {
        var root = new PackInput(); var hooks = HookBundle("error('must not execute while loading content')");
        foreach (var (path, data) in hooks.Files) { root.Files["behavior/" + path] = data; }
        root.Manifest["gameplay"] = root.Source("behavior/gameplay.json", hooks.Manifest.ToJsonString());
        root.Files["adjacent.lua"] = "error('undeclared')"u8.ToArray();
        var archive = ContentArchive.Capture(root.Mount());
        Equal(false, root.Reads.Contains("adjacent.lua"));
        var expected = archive.Load().Gameplay.Bundle;
        Equal(2, expected.Hooks.Count);
        var source = archive.Packs[0].Files.Single(f => f.Directory == "behavior" && f.Path == "rules.lua");
        Equal("authored.root/behavior/rules.lua", source.Source.Identity);
        root.Files.Clear();
        var restored = ContentArchiveCodec.Decode(ContentArchiveCodec.Encode(archive)).Load().Gameplay.Bundle;
        Equal(expected.Hooks, restored.Hooks); Equal(expected.Archive, restored.Archive);
        // Admission preserves declared source and bindings without any compiler/provider or execution grant.
        BytesEqual(hooks.Files["rules.lua"], restored.Archive!.Resources.Single(f => f.Path == "rules.lua").Bytes);
    }

    private static byte[] ContentArchiveEnvelope(ContentArchive archive, bool reverseFiles = false, bool trailing = false)
    {
        var output = new ByteWriter(); output.Append("OC2PACK1"u8);
        void Block(byte[] bytes) { output.I32(bytes.Length); output.Append(bytes); }
        void Text(string value) => Block(System.Text.Encoding.UTF8.GetBytes(value));
        void Source(ContentSource value) { Text(value.Identity); Block(value.Bytes.ToArray()); }
        Text(archive.Locale); output.I32(archive.Packs.Count);
        foreach (var pack in archive.Packs)
        {
            Source(pack.Manifest); output.I32(pack.Files.Count);
            foreach (var file in reverseFiles ? pack.Files.Reverse() : pack.Files)
            { Text(file.Directory); Text(file.Path); Source(file.Source); }
        }
        if (trailing) { output.I32(42); }
        output.Append(SHA256.HashData(output.ToArray())); return output.ToArray();
    }

    private static void PackArchiveCodecAdmission()
    {
        var archive = ContentArchive.Capture(new PackInput().Mount());
        byte[] bytes = ContentArchiveEnvelope(archive);
        BytesEqual(bytes, ContentArchiveCodec.Encode(archive));
        var damaged = bytes.ToArray(); damaged[20] ^= 1;
        Throws<InvalidDataException>(() => ContentArchiveCodec.Decode(damaged));
        Throws<InvalidDataException>(() => ContentArchiveCodec.Decode(bytes.AsSpan(0, 47)));
        Throws<InvalidDataException>(() => ContentArchiveCodec.Decode(ContentArchiveEnvelope(archive, reverseFiles: true)));
        Throws<InvalidDataException>(() => ContentArchiveCodec.Decode(ContentArchiveEnvelope(archive, trailing: true)));
        var truncated = bytes[..^100];
        Throws<InvalidDataException>(() => ContentArchiveCodec.Decode([.. truncated, .. SHA256.HashData(truncated)]));
        foreach (int length in new[] { -1, 4097, int.MaxValue })
        {
            var malformed = new ByteWriter(); malformed.Append("OC2PACK1"u8); malformed.I32(length);
            malformed.I32(0); malformed.Append(SHA256.HashData(malformed.ToArray()));
            Throws<InvalidDataException>(() => ContentArchiveCodec.Decode(malformed.ToArray()));
        }
        var invalidUtf8 = bytes.ToArray(); invalidUtf8[12] = 0xff;
        SHA256.HashData(invalidUtf8.AsSpan(0, invalidUtf8.Length - 32)).CopyTo(invalidUtf8, invalidUtf8.Length - 32);
        Throws<InvalidDataException>(() => ContentArchiveCodec.Decode(invalidUtf8));
        var changed = archive with
        {
            Packs = new([archive.Packs[0] with
        {
            Files = new(archive.Packs[0].Files.Select((file, i) => i == 0
                ? file with { Source = file.Source with { Bytes = new([1]) } } : file))
        }])
        };
        ContentError("hash-mismatch", () => ContentArchiveCodec.Decode(ContentArchiveEnvelope(changed)));
        var emptyMedia = new PackInput(); var resource = emptyMedia.Source("empty.wav", []);
        resource["id"] = "sound.empty"; resource["kind"] = "audio"; emptyMedia.Manifest["resources"] = new JsonArray(resource);
        var empty = ContentArchive.Capture(emptyMedia.Mount());
        Equal(0, ContentArchiveCodec.Decode(ContentArchiveCodec.Encode(empty)).Load().Resources[0].File.Bytes.Count);
    }
}
