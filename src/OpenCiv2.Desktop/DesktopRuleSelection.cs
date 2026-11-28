using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;

/// <summary>Explicit desktop data selection. Sources are frozen before setup; neither a
/// classic import nor a bundle selects adjacent behavior/scripts by filename convention.</summary>
internal static class DesktopRuleSelection
{
    internal static GameplayBundle? Load(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string full = Path.GetFullPath(path);
        var mount = new ContentDirectory(Path.GetDirectoryName(full)!);
        var manifest = mount.Read(Path.GetFileName(full));
        return GameplayContent.Load(manifest.Bytes.ToArray(), relative =>
        {
            var resource = mount.Read(relative);
            return new(resource.Identity, resource.Bytes);
        });
    }

    internal static bool IsContinuation(string path) => Path.GetExtension(path).Equals(".oc2save", StringComparison.OrdinalIgnoreCase);
    internal static byte[] ReadContinuation(string path, int maximumBytes = ScenarioContinuationCodec.MaximumBytes)
    {
        string full = Path.GetFullPath(path);
        return new ContentDirectory(Path.GetDirectoryName(full)!).Read(Path.GetFileName(full), maximumBytes).Bytes.ToArray();
    }

    internal static GameplayBundle SelectContinuation(byte[] capsule, GameplayBundle? requested)
    {
        var saved = IsScenarioContinuation(capsule) ? ScenarioContinuationCodec.Decode(capsule).Pack.Gameplay.Bundle
            : RuleContinuationCodec.Decode(capsule).Bundle;
        return Match(saved, requested);
    }

    internal static bool IsScenarioContinuation(ReadOnlySpan<byte> capsule) => capsule.StartsWith("OC2SCN01"u8) || capsule.StartsWith("OC2SCN02"u8);
    internal static GameplayBundle Match(GameplayBundle saved, GameplayBundle? requested)
    {
        if (requested is not null && (saved.Id != requested.Id || saved.Revision != requested.Revision
            || saved.CustomMode != requested.CustomMode || saved.SemanticSha256 != requested.SemanticSha256
            || saved.BehaviorSha256 != requested.BehaviorSha256))
        {
            throw new InvalidDataException("The selected rules differ from this saved game's captured rules.");
        }

        return saved;
    }
}
