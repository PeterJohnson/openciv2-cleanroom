using System.Text;
using OpenCiv2.App;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;

/// <summary>Explicit mounts and immutable validated exports for the package editor.
/// References resolve inside their selected mount; archives never reopen source identities.</summary>
internal sealed class DesktopPackageWorkspace : IScenarioPackageWorkspace
{
    internal static void AttachWorldExport(SinglePlayerDesktopGame owner, DesktopClassicGameplayContent content)
        => owner.ConfigureScenarioPackageExport(() => DesktopPackageMedia.Capture(owner.Game.ExportScenarioPackage(), content.Resources));

    private static readonly UTF8Encoding Utf8 = new(false, true);
    internal static bool IsArchive(string path) => Path.GetExtension(path).Equals(".oc2pack", StringComparison.OrdinalIgnoreCase);
    internal static ContentArchive ReadArchive(string path)
    {
        string full = Path.GetFullPath(path);
        var file = new ContentDirectory(Path.GetDirectoryName(full)!).Read(Path.GetFileName(full), ContentArchiveCodec.MaximumBytes);
        return ContentArchiveCodec.Decode(file.Bytes.ToArray());
    }
    internal static MountedPack Mount(string path, byte[]? manifest = null)
    {
        string full = Path.GetFullPath(path);
        var directory = new ContentDirectory(Path.GetDirectoryName(full)!);
        var file = directory.Read(Path.GetFileName(full));
        return new(new(file.Identity, new(manifest ?? file.Bytes.ToArray())), (scope, relative) =>
        {
            var source = directory.Read(scope.Length == 0 ? relative : scope + "/" + relative,
                ContentArchive.MaximumSourceBytes, scope);
            return new(source.Identity, source.Bytes);
        });
    }
    private static MountedPack Mount(ArchivedContentPack pack, byte[]? manifest = null)
    {
        var files = pack.Files.ToDictionary(file => (file.Directory, file.Path));
        return new(manifest is null ? pack.Manifest : new(pack.Manifest.Identity, new(manifest)), (directory, path) =>
            files.TryGetValue((directory, path), out var file) ? file.Source
                : throw new ContentException("missing-source", path, "The archive does not contain this reference. Select a source manifest to add resources."));
    }
    public Task<string> ReadManifestAsync(string path, CancellationToken cancellation) => Task.Run(() =>
    {
        cancellation.ThrowIfCancellationRequested();
        var source = IsArchive(path) ? ReadArchive(path).Packs[^1].Manifest : Mount(path).Manifest;
        return Utf8.GetString(source.Bytes.ToArray());
    }, cancellation);
    public Task<ScenarioPackageCandidate> ValidateAsync(ScenarioPackageDraft draft, CancellationToken cancellation) => Task.Run(() =>
    {
        cancellation.ThrowIfCancellationRequested();
        if (draft.Manifest.Length > 16 * 1024 * 1024 || draft.Parents.Count >= ContentArchive.MaximumPacks)
        { throw new InvalidDataException("Package draft exceeds the authoring limit."); }
        byte[] text = Utf8.GetBytes(draft.Manifest);
        if (text.Length > 16 * 1024 * 1024)
        { throw new InvalidDataException("Package manifest exceeds 16 MiB."); }
        ContentArchive content;
        if (IsArchive(draft.Path))
        {
            if (draft.Parents.Count != 0)
            { throw new InvalidDataException("An archive already contains its base packages."); }
            var source = ReadArchive(draft.Path);
            content = ContentArchive.Capture(Mount(source.Packs[^1], text), source.Packs.Take(source.Packs.Count - 1).Select(pack => Mount(pack)).ToArray(),
                draft.Locale.Length == 0 ? source.Locale : draft.Locale);
        }
        else
        {
            var parents = draft.Parents.Select(path => Mount(path)).ToArray();
            content = ContentArchive.Capture(Mount(draft.Path, text), parents, draft.Locale);
        }
        cancellation.ThrowIfCancellationRequested();
        if (!string.IsNullOrWhiteSpace(draft.Variables))
        {
            if (ContentJson.Parse(Utf8.GetBytes(draft.Variables), "Starting variables") is not System.Text.Json.Nodes.JsonObject values)
            { throw new InvalidDataException("Enter starting variables as a JSON object keyed by variable ID."); }
            content = ScenarioPackageDefaults.Apply(content, values);
        }
        if (!string.IsNullOrWhiteSpace(draft.GlobalRules))
        {
            if (ContentJson.Parse(Utf8.GetBytes(draft.GlobalRules), "Global rules") is not System.Text.Json.Nodes.JsonObject changes)
            { throw new InvalidDataException("Enter global rules as a JSON object keyed by rule name."); }
            content = ScenarioGlobalRules.Apply(content, changes);
        }
        var pack = content.Load();
        if (!pack.Scenarios.Any(s => s.World is not null || s.RuleSource == ScenarioRuleSource.Package))
        { throw new InvalidDataException("This package has no stored scenario or package-rule generated-world profile."); }
        return new ScenarioPackageCandidate(content, pack);
    }, cancellation);
    public Task ExportAsync(ScenarioPackageCandidate candidate, string path, CancellationToken cancellation) => Task.Run(() =>
    {
        cancellation.ThrowIfCancellationRequested();
        if (!IsArchive(path))
        { throw new InvalidDataException("Use the .oc2pack extension for a captured package."); }
        byte[] bytes = ContentArchiveCodec.Encode(candidate.Content);
        string full = Path.GetFullPath(path), temporary = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
            if (!OperatingSystem.IsWindows())
            { options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite; }
            using (var output = new FileStream(temporary, options))
            { output.Write(bytes); output.Flush(true); }
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, full, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }, cancellation);
}
