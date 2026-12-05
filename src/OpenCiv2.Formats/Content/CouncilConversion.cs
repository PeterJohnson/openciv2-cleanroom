using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Formats.Classic;
using ClassicReader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Formats.Content;

public static partial class ContentConversions
{
    /// <summary>Explicit P09 source files in early/middle/late order and declared video
    /// identities. Produces a fully admitted native component and provenance receipt;
    /// does not read nearby files, draw choices, decode video or publish outputs.</summary>
    public static ContentConversion Council(IReadOnlyList<ContentSource> sources, ResolvedPack selected,
        IReadOnlyList<string> videos, TextCase comparison)
    {
        if (sources.Count != 3 || videos.Count != 3)
        {
            throw new ArgumentException("Council conversion requires three sources and three video identities");
        }

        foreach (var source in sources)
        {
            Admit(source);
        }

        var resources = videos.Select(id => selected.Resources.FirstOrDefault(r => r.Id == id && r.Kind == ResourceKind.Video)
            ?? throw new ContentException("invalid-content", "council/video", "council conversion requires declared video identity " + id)).ToArray();
        using var reader = new ClassicReader(new(), new("", "", ""), new((_, file) =>
        {
            int index = file switch { "COUNCIL0.TXT" => 0, "COUNCIL1.TXT" => 1, "COUNCIL2.TXT" => 2, _ => -1 };
            return index < 0 ? new OpenedText() : new(sources[index].Identity, new MemoryTextStream(sources[index].Bytes.ToArray()));
        }), comparison);
        ClassicCouncilCatalog catalog;
        try
        { catalog = ClassicCouncilContent.ReadCatalog(reader, selected.SelectedLocale, videos); }
        catch (TextException error) { throw TextError(error, reader.SourcePath); }
        byte[] output = Serialize(JsonNode.Parse(catalog.Document.GetRawText())!);
        var converted = selected with
        {
            Localized = selected.Localized.SetItem("council", selected.Localized["council"].SetItem(selected.SelectedLocale, Document("council.converted.json", output)))
        };
        var admitted = NativeCouncilContent.Load(converted);
        var dependencies = new JsonArray();
        for (int i = 0; i < resources.Length; ++i)
        {
            var resource = resources[i];
            dependencies.Add((JsonNode)new JsonObject
            {
                ["era"] = CouncilContentNames.Era((Core.CouncilEra)i),
                ["resource"] = resource.Id,
                ["identity"] = resource.File.Receipt.Identity,
                ["path"] = resource.File.Receipt.Path,
                ["sha256"] = resource.File.Receipt.Sha256,
                ["owner"] = new JsonObject { ["id"] = resource.File.Owner.Id, ["revision"] = resource.File.Owner.Revision, ["sha256"] = resource.File.Owner.Sha256 }
            });
        }
        var receipt = new JsonObject
        {
            ["format"] = "openciv2-content-conversion/1",
            ["conversion"] = "classic-council-to-native",
            ["profile"] = selected.Profile,
            ["locale"] = selected.SelectedLocale,
            ["sources"] = new JsonArray(sources.Select(s => (JsonNode)SourceReceipt(s)).ToArray()),
            ["output"] = new JsonObject { ["format"] = "openciv2-council/1", ["sha256"] = ContentIdentity.Sha256(output) },
            ["dependencies"] = dependencies,
            ["opinionCount"] = admitted.Dialogues.Count,
            ["gameplaySemanticSha256"] = selected.Gameplay.Bundle.SemanticSha256,
            ["unsupportedFields"] = new JsonArray(),
            ["lossyFields"] = new JsonArray(),
            ["limitations"] = Strings([
                "Only the explicitly supplied early/middle/late files are converted; scenario/base fallback must be resolved by the caller.",
                "Unknown retained-category syntax, unsuccessful reachable continuations and excessive conversion resources reject before publication.",
                "Anarchy has no required classic text lookup; its native caption is null and optional anarchy media is not inferred.",
                "Video references and frame ranges are retained, but media decoding/playback, council session/UI composition and original-peer admission are not validated."])
        };
        return new(new(output), Freeze(receipt));
    }
}
