using OpenCiv2.App;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;

/// <summary>Explicit desktop mounts and selection. Missing pinned parents are requested;
/// the host never searches adjacent directories or executes scripts discovered there.</summary>
internal sealed record DesktopNativeScenario(ContentArchive Content, ResolvedPack Pack, string Id, ScenarioBriefingContent Briefing)
{
    public static DesktopNativeScenario? Select(string path, Func<SetupPrompt, Task<SetupReply>> ask, CancellationToken cancellation)
    {
        SetupReply Ask(SetupPrompt prompt) => ask(prompt).WaitAsync(cancellation).GetAwaiter().GetResult();
        MountedPack Mount(string filename)
        {
            cancellation.ThrowIfCancellationRequested();
            string full = Path.GetFullPath(filename);
            var directory = new ContentDirectory(Path.GetDirectoryName(full)!);
            var manifest = directory.Read(Path.GetFileName(full));
            return new(new(manifest.Identity, manifest.Bytes), (scope, relative) =>
            {
                var file = directory.Read(scope.Length == 0 ? relative : scope + "/" + relative,
                    ContentArchive.MaximumSourceBytes, scope);
                return new(file.Identity, file.Bytes);
            });
        }
        var selected = Mount(path);
        List<MountedPack> parents = [];
        ContentArchive content;
        for (; ; )
        {
            cancellation.ThrowIfCancellationRequested();
            try
            { content = ContentArchive.Capture(selected, parents); break; }
            catch (ContentException error) when (error.Code == "missing-parent" && parents.Count < ContentArchive.MaximumPacks - 1)
            {
                var reply = Ask(new("native-parent", "Base content package", "Select the manifest for required package " + error.Location + ".",
                    [], Fields: [new("parent-path", "Base package manifest", "")], CancelLabel: "Cancel scenario"));
                if (reply.Choice < 0)
                { return null; }
                parents.Add(Mount(reply.Fields["parent-path"]));
            }
        }
        var pack = content.Load();
        var locales = pack.Localized["text"].Keys.Where(locale => ContentPacks.LocalizedComponents.All(c => pack.Localized[c].ContainsKey(locale))).ToArray();
        if (locales.Length > 1)
        {
            var reply = Ask(new("native-locale", "Scenario language", "Choose the language for this package.",
                locales.Select((locale, i) => new SetupOption(i, locale)).ToArray(), Array.IndexOf(locales, pack.SelectedLocale), CancelLabel: "Cancel scenario"));
            if (reply.Choice < 0)
            { return null; }
            if (reply.Choice >= locales.Length)
            { throw new InvalidDataException("Unknown package locale"); }
            content = ContentArchive.Capture(selected, parents, locales[reply.Choice]);
            pack = content.Load();
        }
        var choices = pack.Scenarios.Where(s => s.World is not null).ToArray();
        if (choices.Length == 0)
        { throw new InvalidDataException("This package has no declared starting worlds."); }
        var response = Ask(new("native-scenario", "Choose a scenario", "Select a starting world from this package.",
            choices.Select((s, i) => new SetupOption(i, s.Id)).ToArray(), CancelLabel: "Cancel scenario"));
        if (response.Choice < 0)
        { return null; }
        if (response.Choice >= choices.Length)
        { throw new InvalidDataException("Unknown scenario selection"); }
        string id = choices[response.Choice].Id;
        return new(content, pack, id, new(pack, id));
    }
}
