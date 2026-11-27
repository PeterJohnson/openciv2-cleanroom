using OpenCiv2.Base;

namespace OpenCiv2.Formats.Content;

/// <summary>Exact selected source bytes. Names are resolver keys, never permission to open paths.
/// Provenance/backing identities remain receipts, separate from effective rule identity.</summary>
public sealed record GameplayResource(string Path, string Identity, OwnedList<byte> Bytes);
public sealed record GameplayArchive(OwnedList<byte> Manifest, OwnedList<GameplayResource> Resources)
{
    public const int MaximumBytes = 16 * 1024 * 1024;
    public const int MaximumResources = 64;

    public GameplayBundle Load()
    {
        if (Resources.Count > MaximumResources || Manifest.Count + Resources.Sum(r => (long)r.Bytes.Count) > MaximumBytes)
        {
            throw new ContentException("resource-limit", "gameplay archive", "selected sources exceed the archive budget");
        }

        var sources = new Dictionary<string, GameplayResource>(StringComparer.Ordinal);
        foreach (var resource in Resources)
        {
            ContentPaths.ValidateRelative(resource.Path);
            if (!sources.TryAdd(resource.Path, resource))
            {
                throw new ContentException("duplicate-source", resource.Path, "duplicate archived resource");
            }
        }
        var used = new HashSet<string>(StringComparer.Ordinal);
        var bundle = GameplayContent.Load(Manifest.ToArray(), path =>
        {
            if (!sources.TryGetValue(path, out var resource))
            {
                throw new ContentException("missing-source", path, "required source is absent from the archive");
            }

            used.Add(path);
            return new(resource.Identity, resource.Bytes);
        });
        if (used.Count != sources.Count)
        {
            throw new ContentException("unused-source", "gameplay archive", "archive includes undeclared resources");
        }

        return bundle;
    }
}
