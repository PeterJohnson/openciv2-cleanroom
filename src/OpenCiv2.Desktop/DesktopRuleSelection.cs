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

    internal static bool IsClassicSave(string path) => Path.GetExtension(path).ToUpperInvariant() is ".SAV" or ".HOT";

    // Without an explicit data folder the save's parent is the only physical layer.
    // Never infer rules from the process directory or a remembered media installation.
    internal static (string Directory, ContentArchive? Base) SaveSources(string directory, string path) =>
        string.IsNullOrWhiteSpace(directory) && IsClassicSave(path)
            ? (Path.GetDirectoryName(Path.GetFullPath(path))!, ClassicContent.Builtin)
            : (directory, null);

    internal static bool IsContinuation(string path) => Path.GetExtension(path).Equals(".oc2save", StringComparison.OrdinalIgnoreCase);
    // Identify desktop envelopes before attempting classic or rule-only
    // import. The actual reader still validates the whole image.
    internal static void CheckDesktopFormat(ReadOnlySpan<byte> bytes, bool hotseat)
    {
        bool local = DesktopSinglePlayerSaveCodec.Recognizes(bytes) || DesktopNativeContentSaveCodec.Recognizes(bytes) || DesktopScenarioResourcesCodec.Recognizes(bytes);
        bool seats = DesktopHotseatSaveCodec.Recognizes(bytes);
        if (hotseat && local)
        {
            throw new InvalidDataException("This is a single-player save. Choose Load a Saved Game from the title screen.");
        }

        if (!hotseat && seats)
        {
            throw new InvalidDataException("This is a hotseat save. Choose Hotseat and then Load a Saved Game.");
        }

        if (!local && !seats && (bytes.StartsWith("OC2DSP"u8) || bytes.StartsWith("OC2DHT"u8) || bytes.StartsWith("OC2DNC"u8) || bytes.StartsWith("OC2DSK"u8)))
        {
            throw new InvalidDataException(bytes.Length < 8 ? "Incomplete save header. Choose another copy." : "Unsupported desktop save version. Use a compatible build or choose another save.");
        }
    }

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

    internal static bool IsScenarioContinuation(ReadOnlySpan<byte> capsule) => ScenarioContinuationCodec.Recognizes(capsule);
    internal static bool HasPackageRules(DesktopNativeScenario? native, byte[]? capsule)
    {
        if (native is not null)
        { return native.Pack.Scenarios.Single(s => s.Id == native.Id).RuleSource == ScenarioRuleSource.Package; }
        if (capsule is null || !IsScenarioContinuation(capsule))
        { return false; }
        var saved = ScenarioContinuationCodec.Decode(capsule);
        return saved.Pack.Scenarios.Single(s => s.Id == saved.ScenarioId).RuleSource == ScenarioRuleSource.Package;
    }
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
