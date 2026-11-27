using System.Text.Json.Nodes;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static (PackInput Pack, JsonObject Documents, JsonObject Text) BriefingPack()
    {
        var pack = new PackInput();
        pack.Manifest["scenarios"] = new JsonArray(new JsonObject { ["id"] = "scenario.test", ["world"] = null },
            new JsonObject { ["id"] = "scenario.other", ["world"] = null });
        var docs = JsonNode.Parse("""{"format":"openciv2-documents/1","locale":"en","briefings":[{"id":"brief.test","scenario":"scenario.test","message":"authored.briefing"}],"credits":[]}""")!.AsObject();
        var text = JsonNode.Parse("""
            {"format":"openciv2-text/1","locale":"en","labels":[],"helpTopics":[],"facts":[],"productionAdvice":{},"messages":[
             {"id":"authored.briefing","parameters":{"name":"text","technologyParadigm":"integer","start":"text","end":"text"},
              "title":[{"parameter":"name"},{"text":" — 世界"}],
              "body":[{"text":"%STRING0 "},{"parameter":"technologyParadigm"},{"text":"/10\n"},{"parameter":"start"},{"text":" to "},{"parameter":"end"}],
              "choices":[{"id":"reselect","label":[{"text":"Choose again"}]},{"id":"continue","label":[{"text":"Begin "},{"parameter":"name"}]}],"defaults":{"choice":"reselect"}},
             {"id":"scenario.loaded","parameters":{"name":"text"},"body":[{"text":"Generic "},{"parameter":"name"}],"choices":[{"id":"continue","label":[{"text":"Continue"}]}]}]}
            """)!.AsObject();
        return (pack, docs, text);
    }
    private static ResolvedPack ResolveBriefing(PackInput pack, JsonObject docs, JsonObject text)
    {
        pack.Manifest["files"]!["documents"]!["en"] = pack.Source("documents.en.json", docs.ToJsonString());
        pack.Manifest["files"]!["text"]!["en"] = pack.Source("text.en.json", text.ToJsonString());
        return ContentPacks.Resolve(pack.Mount());
    }
    private static void NativeBriefingSelection()
    {
        var (input, docs, text) = BriefingPack(); var pack = ResolveBriefing(input, docs, text);
        var authored = new ScenarioBriefingContent(pack, "scenario.test"); input.Files.Clear();
        var view = authored.Render("literal %NUMBER0", -17, "4000 BC", "2000 AD");
        Equal(true, authored.Authored); Equal("authored.briefing", authored.MessageId);
        Equal("literal %NUMBER0 — 世界", view.Title); Equal("%STRING0 -17/10\n4000 BC to 2000 AD", view.Body);
        Equal("reselect", view.Choices[0].Id); Equal("Begin literal %NUMBER0", view.Choices[1].Label); Equal("reselect", view.DefaultChoice);
        var generic = new ScenarioBriefingContent(pack, "scenario.other");
        Equal(false, generic.Authored); Equal("Generic another", generic.Render("another", 10, "", "").Body);
        Equal(pack.Localized["text"]["en"].File, authored.TextSource);
        Equal(pack.Localized["documents"]["en"].File, authored.DocumentsSource);
        ContentError("unknown-reference", () => new ScenarioBriefingContent(pack, "scenario.missing"));
    }
    private static void NativeBriefingAdmission()
    {
        void Reject(Action<JsonObject, JsonObject> change)
        {
            var (input, docs, text) = BriefingPack(); change(docs, text);
            Throws<ContentException>(() => new ScenarioBriefingContent(ResolveBriefing(input, docs, text), "scenario.test"));
        }
        Reject((d, _) => d["briefings"]!.AsArray().Add(d["briefings"]![0]!.DeepClone()));
        Reject((d, _) => d["briefings"]![0]!["scenario"] = "unknown");
        Reject((d, _) => d["briefings"]![0]!["message"] = "unknown");
        Reject((_, t) => t["messages"]!.AsArray().Add(t["messages"]![0]!.DeepClone()));
        Reject((_, t) => t["messages"]![0]!["parameters"]!["technologyParadigm"] = "text");
        Reject((_, t) => t["messages"]![0]!["parameters"]!["privateWorld"] = "text");
        Reject((_, t) => t["messages"]![0]!["body"]![0] = JsonNode.Parse("""{"parameter":"undeclared"}"""));
        Reject((_, t) => t["messages"]![0]!["body"]![0] = JsonNode.Parse("""{"parameter":"name","text":"both"}"""));
        Reject((_, t) => t["messages"]![0]!["choices"]![0]!["id"] = "continue");
        Reject((_, t) => t["messages"]![0]!["choices"]![1]!["id"] = "give-gold");
        Reject((_, t) => t["messages"]![0]!["defaults"]!["choice"] = "missing");
        Reject((_, t) => t["messages"]![0]!["inputs"] = JsonNode.Parse("""[{"id":"grant"}]"""));
        var (input, docs, text) = BriefingPack(); text["messages"]![0]!["defaults"]!["choice"] = null;
        Equal(null, new ScenarioBriefingContent(ResolveBriefing(input, docs, text), "scenario.test").Render("", 0, "", "").DefaultChoice);
    }
    private static void NativeBriefingLocale()
    {
        var (input, docs, text) = BriefingPack(); ResolveBriefing(input, docs, text);
        foreach (string key in ContentPacks.LocalizedComponents) { input.Document(key, "fr", key + ".fr.json", "unused"); }
        docs["locale"] = "fr"; text["locale"] = "fr";
        text["messages"]![0]!["body"] = JsonNode.Parse("""[{"text":"Texte français"}]""");
        input.Manifest["files"]!["documents"]!["fr"] = input.Source("documents.fr.json", docs.ToJsonString());
        input.Manifest["files"]!["text"]!["fr"] = input.Source("text.fr.json", text.ToJsonString());
        var archive = ContentArchive.Capture(input.Mount(), requestedLocale: "fr"); input.Files.Clear();
        var native = new ScenarioBriefingContent(archive.Load(), "scenario.test");
        Equal("Texte français", native.Render("", 10, "", "").Body);
    }
}
