using OpenCiv2.Base;

namespace OpenCiv2.Formats.Content;

public sealed record ArchivedContentFile(string Directory, string Path, ContentSource Source);
public sealed record ArchivedContentPack(ContentSource Manifest, OwnedList<ArchivedContentFile> Files);

/// <summary>Exact resolved pack inputs, in base-to-selected order. Resolver keys are data,
/// never permission to open a filesystem path. Loading neither executes scripts nor grants authority.</summary>
public sealed record ContentArchive(string Locale, OwnedList<ArchivedContentPack> Packs)
{
    public const int MaximumPacks = 64, MaximumFiles = 4096, MaximumSourceBytes = 256 * 1024 * 1024;

    public static ContentArchive Capture(MountedPack selected, IReadOnlyCollection<MountedPack>? parents = null,
        string requestedLocale = "", bool requireClassic = false)
    {
        var captured = new List<(MountedPack Mount, List<ArchivedContentFile> Files)>();
        MountedPack Wrap(MountedPack source)
        {
            var files = new List<ArchivedContentFile>();
            var mount = new MountedPack(source.Manifest, (directory, path) =>
            {
                var content = source.Files(directory, path);
                files.Add(new(directory, path, content));
                return content;
            });
            captured.Add((mount, files));
            return mount;
        }
        var leaf = Wrap(selected);
        var ancestors = (parents ?? []).Select(Wrap).ToArray();
        var resolved = ContentPacks.Resolve(leaf, ancestors, requestedLocale, requireClassic);
        return new(resolved.SelectedLocale, new(resolved.Manifests.Select(receipt =>
        {
            var source = captured.First(c => c.Mount.Manifest.Identity == receipt.SourceIdentity
                && ContentIdentity.Sha256(c.Mount.Manifest.Bytes.ToArray()) == receipt.Pack.Sha256);
            return new ArchivedContentPack(source.Mount.Manifest, new(source.Files
                .OrderBy(f => f.Directory, StringComparer.Ordinal).ThenBy(f => f.Path, StringComparer.Ordinal)));
        })));
    }

    public ResolvedPack Load(bool requireClassic = false)
    {
        if (Packs.Count is < 1 or > MaximumPacks)
        { throw new ContentException("resource-limit", "content archive", "invalid pack count"); }
        long bytes = 0;
        int count = 0;
        var used = new HashSet<(int Pack, string Directory, string Path)>();
        var mounts = new List<MountedPack>();
        var hashes = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < Packs.Count; ++index)
        {
            var pack = Packs[index];
            bytes += pack.Manifest.Bytes.Count;
            if (bytes > MaximumSourceBytes)
            { throw new ContentException("resource-limit", "content archive", "selected inputs exceed the archive budget"); }
            if (!hashes.Add(ContentIdentity.Sha256(pack.Manifest.Bytes.ToArray())))
            { throw new ContentException("duplicate-source", "content archive", "duplicate manifest"); }
            var files = new Dictionary<(string Directory, string Path), ContentSource>();
            foreach (var file in pack.Files)
            {
                if (file.Directory.Length != 0)
                { ContentPaths.ValidateRelative(file.Directory); }
                ContentPaths.ValidateRelative(file.Path);
                bytes += file.Source.Bytes.Count;
                if (++count > MaximumFiles || bytes > MaximumSourceBytes)
                { throw new ContentException("resource-limit", "content archive", "selected inputs exceed the archive budget"); }
                if (!files.TryAdd((file.Directory, file.Path), file.Source))
                { throw new ContentException("duplicate-source", file.Path, "duplicate resolver key"); }
            }
            if (bytes > MaximumSourceBytes)
            { throw new ContentException("resource-limit", "content archive", "selected inputs exceed the archive budget"); }
            int owner = index;
            mounts.Add(new(pack.Manifest, (directory, path) =>
            {
                if (!files.TryGetValue((directory, path), out var source))
                { throw new ContentException("missing-source", path, "required input is absent from the archive"); }
                used.Add((owner, directory, path));
                return source;
            }));
        }
        var result = ContentPacks.Resolve(mounts[^1], mounts.Take(mounts.Count - 1).ToArray(), Locale, requireClassic);
        if (result.Manifests.Count != Packs.Count || used.Count != count
            || !result.Manifests.Select(m => m.Pack.Sha256).SequenceEqual(Packs.Select(p => ContentIdentity.Sha256(p.Manifest.Bytes.ToArray())))
            || result.SelectedLocale != Locale)
        { throw new ContentException("unused-source", "content archive", "archive must contain exactly the resolved chain, files and locale"); }
        return result;
    }
}
