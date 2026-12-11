using System.Text.Json.Nodes;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static JsonObject MenuFixture() => JsonNode.Parse("""
        {"format":"openciv2-menus/1","locale":"en","menus":[
          {"id":"game","label":"menu.game","items":[
            {"id":"save","kind":"action","action":"desktop.save","label":"menu.save"},
            {"id":"divider","kind":"separator"},
            {"id":"nested","kind":"submenu","label":"menu.game","items":[
              {"id":"found","kind":"action","action":"desktop.city.found","label":"menu.found"}]}]}]}
        """)!.AsObject();
    private static JsonArray MenuLabels() => JsonNode.Parse("""
        [{"id":"menu.game","text":"_Game café %STRING0 ^"},{"id":"menu.save","text":"Save it"},{"id":"menu.found","text":"Settle here"}]
        """)!.AsArray();
    private static NativeMenuContent MenuPack(Action<JsonObject, JsonArray>? edit = null, string locale = "en")
    {
        var menus = MenuFixture(); var labels = MenuLabels(); edit?.Invoke(menus, labels);
        var text = NativeEspionageDocument(); foreach (var label in labels) text["labels"]!.AsArray().Add(label!.DeepClone());
        var pack = new PackInput();
        foreach (string kind in ContentPacks.LocalizedComponents) pack.Document(kind, locale, kind + "." + locale + ".json", "unused");
        menus["locale"] = locale; text["locale"] = locale;
        pack.Manifest["files"]!["menus"]![locale] = pack.Source("menus.selected.json", menus.ToJsonString());
        pack.Manifest["files"]!["text"]![locale] = pack.Source("text.selected.json", text.ToJsonString());
        var archive = ContentArchive.Capture(pack.Mount(), requestedLocale: locale); pack.Files.Clear();
        return new(archive.Load());
    }
    private static void NativeMenuSelection()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var menu = MenuPack(locale: locale);
            menu.RequireActions(["desktop.save", "desktop.city.found", "desktop.unoffered"], ["desktop.save", "desktop.city.found"]);
            Equal("_Game café %STRING0 ^", menu.Groups[0].Label);
            Equal(MenuEntryKind.Separator, menu.Groups[0].Items[1].Kind);
            Equal("desktop.city.found", menu.Groups[0].Items[2].Items[0].Action);
            Equal("Settle here", menu.Groups[0].Items[2].Items[0].Label);
            Equal(2, menu.Actions.Count);
            ContentError("invalid-content", () => menu.RequireActions(["desktop.save"], []));
            ContentError("invalid-content", () => menu.RequireActions(menu.Actions, ["desktop.unoffered"]));
        }
    }
    private static void NativeMenuAdmission()
    {
        void Reject(Action<JsonObject, JsonArray> change) => ContentError("invalid-content", () => MenuPack(change));
        Reject((m, _) => m["menus"]!.AsArray().Add(m["menus"]![0]!.DeepClone()));
        Reject((m, _) => m["menus"]![0]!["items"]![2]!["items"]![0]!["id"] = "save");
        Reject((m, _) => m["menus"]![0]!["items"]![0]!["command"] = 123);
        Reject((m, _) => m["menus"]![0]!["items"]![1]!["action"] = "desktop.save");
        Reject((m, _) => m["menus"]![0]!["items"]![0]!["kind"] = "execute");
        Reject((m, _) => m["menus"]![0]!["label"] = "absent.label");
        Reject((_, labels) => labels.Add(labels[0]!.DeepClone()));
        Reject((_, labels) => labels[0]!["text"] = 1);
        Reject((m, _) => { var items = m["menus"]![0]!["items"]!.AsArray(); for (int i = 0; i < 4096; ++i) items.Add((JsonNode)new JsonObject { ["id"] = "divider." + i, ["kind"] = "separator" }); });
        // Same action may appear more than once; entry IDs are scoped to a menu.
        var repeated = MenuPack((m, _) => { var copy = m["menus"]![0]!.DeepClone(); copy["id"] = "other"; m["menus"]!.AsArray().Add(copy); });
        Equal(2, repeated.Groups.Count); Equal(2, repeated.Actions.Count);
    }
    private static void NativeMenuOwnerRestore() => WithStockNativeGeneratedOwner((game, runtime) =>
    {
        var state = OpenCiv2.Formats.NativeWorldCodec.Encode(runtime.World, runtime.Process);
        var gameplay = runtime.GameplayRandom.Capture(); var content = runtime.PresentationRandom.Capture();
        var menus = game.ReadMenuContent()!;
        Sequence(state, OpenCiv2.Formats.NativeWorldCodec.Encode(runtime.World, runtime.Process));
        Equal(gameplay, runtime.GameplayRandom.Capture()); Equal(content, runtime.PresentationRandom.Capture());
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
        {
            Equal(menus.Groups, restored.Game.ReadMenuContent()!.Groups);
            SameNativeReplayWorld(runtime, target);
        });
    }, MenuFixture(), MenuLabels());
}
