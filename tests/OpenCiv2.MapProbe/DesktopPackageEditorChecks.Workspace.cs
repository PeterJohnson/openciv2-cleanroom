using System.Text;
using System.Text.Json.Nodes;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

internal static partial class DesktopPackageEditorChecks
{
    private static void CheckWorkspace(DesktopPackageWorkspace workspace, string sources, string output,
        JsonNode original, string archivePath, Action<bool, string> require)
    {
        // Authored translations and a pinned inherited package exercise the same mount path as startup.
        var parent = original.DeepClone();
        foreach (string component in ContentPacks.LocalizedComponents)
        {
            var catalog = parent["files"]![component]!.AsObject();
            string file = catalog.First().Value!["path"]!.GetValue<string>();
            var translated = JsonNode.Parse(File.ReadAllBytes(Path.Combine(sources, file)))!;
            translated["locale"] = "fr";
            byte[] bytes = Encoding.UTF8.GetBytes(translated.ToJsonString());
            string relative = "fr-" + component + ".json";
            File.WriteAllBytes(Path.Combine(sources, relative), bytes);
            catalog["fr"] = Descriptor(relative, bytes);
        }
        string parentPath = Path.Combine(sources, "base.json"), childPath = Path.Combine(sources, "child.json");
        byte[] parentBytes = Encoding.UTF8.GetBytes(parent.ToJsonString()); File.WriteAllBytes(parentPath, parentBytes);
        var child = original.DeepClone();
        child["id"] = "editor.inherited"; child["files"] = new JsonObject();
        foreach (string field in new[] { "compatibility", "scenarios", "resources", "gameplay" }) child.AsObject().Remove(field);
        child["base"] = new JsonObject
        {
            ["id"] = parent["id"]!.DeepClone(),
            ["revision"] = parent["revision"]!.DeepClone(),
            ["sha256"] = ContentIdentity.Sha256(parentBytes)
        };
        string childText = child.ToJsonString(); File.WriteAllText(childPath, childText);
        var draft = new ScenarioPackageDraft(childPath, childText, new([]), "fr");
        bool missing = false;
        try { workspace.ValidateAsync(draft, CancellationToken.None).GetAwaiter().GetResult(); }
        catch (ContentException error) when (error.Code == "missing-parent") { missing = true; }
        require(missing, "adjacent base is never discovered without explicit selection");
        var candidate = workspace.ValidateAsync(draft with { Parents = new([parentPath]) }, CancellationToken.None).GetAwaiter().GetResult();
        require(candidate.Content.Packs.Count == 2 && candidate.Pack.SelectedLocale == "fr", "explicit pinned base and chosen language validate together");
        string inheritedPath = Path.Combine(output, "Inherited.oc2pack");
        workspace.ExportAsync(candidate, inheritedPath, CancellationToken.None).GetAwaiter().GetResult();
        bool askedParent = false;
        var selection = DesktopNativeScenario.Select(childPath, prompt =>
        {
            if (prompt.Id == "native-parent") { askedParent = true; return Task.FromResult(new SetupReply(0, new() { ["parent-path"] = parentPath }, [])); }
            int choice = prompt.Id == "native-locale" ? prompt.Options.Single(o => o.Label == "fr").Id : prompt.Options[0].Id;
            return Task.FromResult(new SetupReply(choice, [], []));
        }, CancellationToken.None);
        require(askedParent && selection?.Pack.SelectedLocale == "fr", "manifest startup still asks for its pinned base and changes language");
        // Removing both manifest paths ensures editing and loading the archive use captured owners only.
        File.Delete(parentPath); File.Delete(childPath);
        var reopened = DesktopNativeScenario.Select(inheritedPath, prompt => Task.FromResult(new SetupReply(
            prompt.Id == "native-locale" ? prompt.Options.Single(o => o.Label == "en").Id : prompt.Options[0].Id, [], [])), CancellationToken.None);
        require(reopened?.Pack.SelectedLocale == "en" && reopened.Content.Load().SelectedLocale == "en",
            "archive startup can change language without reopening either source manifest");
        string capturedText = workspace.ReadManifestAsync(inheritedPath, CancellationToken.None).GetAwaiter().GetResult();
        var edited = JsonNode.Parse(capturedText)!; edited["revision"] = 92;
        var archiveDraft = new ScenarioPackageDraft(inheritedPath, edited.ToJsonString(), new([]), "en");
        var recaptured = workspace.ValidateAsync(archiveDraft, CancellationToken.None).GetAwaiter().GetResult();
        string revisedPath = Path.Combine(output, "Revised.oc2pack");
        workspace.ExportAsync(recaptured, revisedPath, CancellationToken.None).GetAwaiter().GetResult();
        require(DesktopPackageWorkspace.ReadArchive(revisedPath).Load().Manifests[^1].Pack.Revision == "92",
            "an inherited archive supports editing and re-export without its source manifests");
        edited["files"]!["rules"] = Descriptor("uncaptured.json", []);
        bool uncaptured = false;
        try { workspace.ValidateAsync(archiveDraft with { Manifest = edited.ToJsonString() }, CancellationToken.None).GetAwaiter().GetResult(); }
        catch (ContentException error) when (error.Code == "source-error") { uncaptured = true; }
        require(uncaptured, "archive edits cannot open an uncaptured filesystem resource");
        byte[] prior = File.ReadAllBytes(revisedPath);
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        bool cancelled = false;
        try { workspace.ExportAsync(recaptured, revisedPath, cancel.Token).GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { cancelled = true; }
        require(cancelled && prior.SequenceEqual(File.ReadAllBytes(revisedPath)), "cancelled export preserves the prior output");
        byte[] corrupt = File.ReadAllBytes(archivePath); corrupt[^1] ^= 1;
        string corruptPath = Path.Combine(output, "Damaged.oc2pack"); File.WriteAllBytes(corruptPath, corrupt);
        bool rejected = false;
        try { DesktopNativeScenario.Select(corruptPath, _ => throw new InvalidOperationException("Damaged archive prompted"), CancellationToken.None); }
        catch (InvalidDataException) { rejected = true; }
        require(rejected, "damaged archive rejects before selection or script consent");
    }
}
